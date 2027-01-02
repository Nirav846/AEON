#!/usr/bin/env python3
"""Build build/app-bundle.json and build/bundle-meta.json for the coaching app.

Reads every active record from the five data sources and writes one JSON object
the app can fetch in a single request. Only `approved` records are included, plus
records that carry no `status` field at all (see the note on concepts below).

Outputs:
  build/app-bundle.json  - the full dataset
  build/bundle-meta.json - tiny manifest: version, generated_at, record_counts
  src/Aeon.App/Resources/Raw/app-bundle.json - same bytes, embedded in the APK

That third file is a second copy and it is the app's offline fallback: the
bundle inside the APK is what the app serves when there is no network and no
usable cache. It is written here on every build so it cannot drift from the
published bundle.

The app fetches bundle-meta.json first, compares `version` against what it has
cached, and only re-downloads the full bundle when the hash has changed. Both
files are served straight from the repo by GitHub, so the clients read a static
file and never talk to a live database.

Served at:
  https://raw.githubusercontent.com/Nirav846/AEON/main/build/app-bundle.json
  https://raw.githubusercontent.com/Nirav846/AEON/main/build/bundle-meta.json

Note on concepts: data/concepts.jsonl records carry no `status` field - they are
a different record type with no promote/reject lifecycle. A strict
`status == "approved"` filter would silently drop all 15 of them, so a missing
status is treated as active. Anything explicitly proposed, rejected or superseded
is still excluded wherever the field is present.

compute_version() is imported by validate.py (staleness check) and called by
promote.py, so there is exactly one definition of what the version hash means.
Two implementations of this would drift, and a drift here is invisible: the
staleness check would compare the live hash against a differently-computed one
and report a permanent false positive.
"""
import json, glob, hashlib
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BUILD = ROOT / "build"
# The arrays that go into the version hash.
#
# V1 is the legacy key set the released app already hashes. V2 adds the redirect
# table and programs so a change that touches only them also bumps the version.
# V3 adds day_workouts (single-day templates). V4 adds care: a single top-level
# object containing the body areas and their cards, whose array order is authored
# coaching order and must never be sorted. compute_version() takes the key set as
# a parameter; the build output uses V4. Keys that are not present in a bundle are
# ignored, so the same function works for legacy-shaped bundles too.
#
# Old installed apps only accept V1/V2/V3 hashes. A V4 bundle will therefore fail
# their integrity check and they will fall back to their cached/embedded bundle
# (keep working, but will not receive care updates until the app is updated). They
# do not crash and do not lose local data.
KEYS_V1 = ("complexes", "circuits", "conditioning", "concepts")
KEYS_V2 = KEYS_V1 + ("complex_redirects", "programs")
KEYS_V3 = KEYS_V2 + ("day_workouts",)
KEYS_V4 = KEYS_V3 + ("care",)
KINDS = ("complexes", "circuits", "conditioning", "concepts", "programs", "day_workouts")  # build output
VERSION_KEYS = KEYS_V4

# The copy of the bundle that ships inside the APK, as a MAUI raw asset.
#
# This is a second copy of build/app-bundle.json and it exists only because
# MauiAsset globs inside the project directory. build/ is git-tracked too, so
# the build could in principle reference it directly, but reaching outside the
# project root needs Link metadata that MAUI's raw-asset handling does not
# support reliably. So the copy stays, and is kept in sync HERE rather than by
# hand.
#
# It used to be refreshed manually, which meant every data commit silently
# shipped an APK carrying an older bundle. The device then served stale data
# and nothing complained: the records were valid, the published bundle was
# correct, and the drift was only visible by comparing two files nobody
# thought to compare. Same shape as the early-return blind spot in
# validate.py - a dependency nothing checked. sync_embedded() runs on every
# build, and check_embedded_freshness() in validate.py fails if they diverge.
EMBEDDED = ROOT / "src/Aeon.App/Resources/Raw/app-bundle.json"

ACTIVE_STATUSES = {"approved"}   # explicit opt-in to inclusion


def display_how_to(record):
    """Fill "How to perform" for records that have none. A record's own text always wins."""
    path = ROOT / "data/how_to_display.json"
    if record.get("how_to_perform") or not path.exists():
        return record
    text = json.loads(path.read_text(encoding="utf-8")).get(str(record.get("id")))
    return {**record, "how_to_perform": text} if text else record


def display_text(record):
    """Plainer cue or how-to wording for the app. The record keeps its own text."""
    path = ROOT / "data/text_display.json"
    if not path.exists():
        return record
    new = json.loads(path.read_text(encoding="utf-8")).get(str(record.get("id")))
    if not new:
        return record
    out = dict(record)
    if new.get("how_to"):
        out["how_to_perform"] = new["how_to"]
    if new.get("cue"):
        out["manual"] = {**(record.get("manual") or {}), "cue": new["cue"]}
    return out


def display_why(record):
    """The coaching reason shown in the app. Records keep their audit history;
    only the published copy drops it. Written replacements win; otherwise
    everything from the first "||" on is cut."""
    manual = record.get("manual")
    if not isinstance(manual, dict) or not manual.get("why"):
        return record
    path = ROOT / "data/why_display.json"
    written = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
    why = written.get(str(record.get("id"))) or manual["why"].split("||")[0].strip()
    return {**record, "manual": {**manual, "why": why}}


def source_paths():
    """Resolve the data sources. Globbed at call time, not import time, so
    a sandbox or test copy rooted elsewhere picks up its own files."""
    return [
        ("complexes", sorted(glob.glob(str(ROOT / "data/complexes/*.jsonl")))),
        ("circuits", [ROOT / "data/circuits.jsonl"]),
        ("conditioning", [ROOT / "data/conditioning.jsonl"]),
        ("concepts", [ROOT / "data/concepts.jsonl"]),
        ("programs", [ROOT / "data/programs.jsonl"]),
        ("day_workouts", [ROOT / "data/day_workouts.jsonl"]),
    ]


def load_care():
    """Load Care body areas and their cards, preserving authored array order.

    Areas are ordered by display_order; cards are grouped by area in that same
    area order and then by their own display_order. Arrays inside a card are
    copied untouched - their order is the coaching sequence.
    """
    areas_path = ROOT / "data/care/body_areas.jsonl"
    cards_dir = ROOT / "data/care/cards"
    if not areas_path.exists() or not cards_dir.is_dir():
        return {"body_areas": [], "cards": []}

    areas = []
    for line in open(areas_path, encoding="utf-8"):
        if line.strip():
            areas.append(json.loads(line))
    # Sorting here is only over the top-level lists; nested card arrays stay
    # exactly as authored.
    areas.sort(key=lambda a: a.get("display_order", 0))

    cards = []
    for area in areas:
        path = cards_dir / f"{area['area_id']}.json"
        if not path.exists():
            continue
        area_cards = json.loads(path.read_text(encoding="utf-8"))
        area_cards.sort(key=lambda c: c.get("display_order", 0))
        cards.extend(area_cards)
    care = {"body_areas": areas, "cards": cards}
    # Exercise how-to cues travel inside "care": older apps already hash that whole
    # object and ignore fields they do not know, so they keep accepting updates.
    # A new top-level key would make them reject the bundle.
    glossary_path = ROOT / "data/care/glossary.json"
    if glossary_path.exists():
        care["glossary"] = json.loads(glossary_path.read_text(encoding="utf-8"))
    # The exercise library travels inside "care" for the same reason.
    library_path = ROOT / "data/care/library.json"
    if library_path.exists():
        care["library"] = json.loads(library_path.read_text(encoding="utf-8"))
    return care


def is_active(rec):
    status = rec.get("status")
    return status is None or status in ACTIVE_STATUSES


def load_all_complex_records():
    """Load ALL complex records from data (including superseded/rejected/proposed) for redirect resolution."""
    rows = []
    paths = sorted(glob.glob(str(ROOT / "data/complexes/*.jsonl")))
    for path in paths:
        for line in open(path, encoding="utf-8"):
            if not line.strip():
                continue
            rec = json.loads(line)
            if "name" in rec and "execution" in rec:
                rows.append(rec)
    return rows


def compute_complex_redirects(all_complexes, active_complex_ids):
    """Build collapsed old_id->final_approved_id redirects from supersedes links.

    Only includes redirects whose final target is an approved complex present in the bundle.
    Fails loudly on cycles, self-redirects, or targets missing from the bundle.
    Returns (redirects_dict, no_redirect_ids).
    """
    by_id = {r.get("id"): r for r in all_complexes if isinstance(r.get("id"), int)}
    supersedes_of = {}
    for r in all_complexes:
        old = r.get("supersedes")
        new = r.get("id")
        if old is None:
            continue
        if not isinstance(old, int) or not isinstance(new, int):
            raise SystemExit(f"complex_redirects: invalid supersedes link new={new!r} old={old!r}")
        if old == new:
            raise SystemExit(f"complex_redirects: self-redirect id {new}")
        supersedes_of.setdefault(old, []).append(new)

    for old, news in supersedes_of.items():
        if len(news) != 1:
            raise SystemExit(f"complex_redirects: id {old} is superseded by multiple records {sorted(news)}")

    redirects = {}
    no_redirect = []
    for r in all_complexes:
        if r.get("status") != "superseded":
            continue
        old = r.get("id")
        if not isinstance(old, int):
            continue
        cur = old
        seen = set()
        final = None
        while True:
            nxts = supersedes_of.get(cur, [])
            if not nxts:
                # No successor. only accept if cur already approved and not the start.
                rec = by_id.get(cur)
                if rec is not None and rec.get("status") == "approved" and cur != old:
                    final = cur
                    break
                final = None
                break
            nxt = nxts[0]
            if nxt == old or nxt in seen:
                raise SystemExit(f"complex_redirects: cycle detected while resolving id {old} at {nxt}")
            seen.add(nxt)
            rec = by_id.get(nxt)
            if rec is None:
                raise SystemExit(f"complex_redirects: id {old} resolves through missing record {nxt}")
            if rec.get("status") == "approved":
                # follow further if chain continues
                if supersedes_of.get(nxt):
                    cur = nxt
                    continue
                final = nxt
                break
            cur = nxt

        if final is None:
            no_redirect.append(old)
            continue
        if final not in active_complex_ids:
            raise SystemExit(f"complex_redirects: id {old} resolves to {final} which is not in bundle complexes")
        redirects[str(old)] = final

    return dict(sorted(redirects.items(), key=lambda kv: int(kv[0]))), sorted(no_redirect)


OVERRIDE_MATCH_FIELDS = ["sport", "role", "category", "name", "focus"]


def load_redirect_overrides():
    path = ROOT / "data/redirect_overrides.json"
    if not path.exists():
        return []
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except Exception as e:
        raise SystemExit(f"redirect_overrides: malformed JSON in {path}: {e}")
    if not isinstance(raw, dict) or set(raw.keys()) != {"overrides"}:
        raise SystemExit("redirect_overrides: expected top-level object with only 'overrides' key")
    overrides = raw["overrides"]
    if not isinstance(overrides, list):
        raise SystemExit("redirect_overrides: 'overrides' must be a list")
    out = []
    for i, item in enumerate(overrides):
        if not isinstance(item, dict):
            raise SystemExit(f"redirect_overrides[{i}]: must be an object")
        expected = {"from", "to", "reason"}
        if set(item.keys()) != expected:
            raise SystemExit(f"redirect_overrides[{i}]: expected keys {sorted(expected)}, got {sorted(item.keys())}")
        frm, to, reason = item["from"], item["to"], item["reason"]
        if not isinstance(frm, int) or not isinstance(to, int):
            raise SystemExit(f"redirect_overrides[{i}]: 'from' and 'to' must be ints")
        if not isinstance(reason, str) or not reason.strip():
            raise SystemExit(f"redirect_overrides[{i}]: 'reason' must be a non-empty string")
        out.append({"from": frm, "to": to, "reason": reason})
    return out


def apply_redirect_overrides(redirects, no_redirect, all_complexes, active_complex_ids):
    overrides = load_redirect_overrides()
    by_id = {r.get("id"): r for r in all_complexes if isinstance(r.get("id"), int)}
    seen_from = set()
    applied = 0
    for item in overrides:
        frm, to = item["from"], item["to"]
        if frm in seen_from:
            raise SystemExit(f"redirect_overrides: duplicate 'from' id {frm}")
        seen_from.add(frm)
        if str(frm) in redirects:
            # override applies only when the "from" id has no computed redirect
            continue
        if frm == to:
            raise SystemExit(f"redirect_overrides: self-redirect from {frm} to {to}")
        src = by_id.get(frm)
        dst = by_id.get(to)
        if src is None or src.get("status") != "superseded":
            raise SystemExit(f"redirect_overrides: from id {frm} is not a superseded complex")
        if dst is None or dst.get("status") != "approved" or to not in active_complex_ids:
            raise SystemExit(f"redirect_overrides: to id {to} is not an approved complex in the bundle")
        diffs = []
        for f in OVERRIDE_MATCH_FIELDS:
            if src.get(f) != dst.get(f):
                diffs.append(f"{f}: {src.get(f)!r} != {dst.get(f)!r}")
        if diffs:
            raise SystemExit(f"redirect_overrides: {frm}->{to} record mismatch: {'; '.join(diffs)}")
        # cycle check (collapsed table, but be safe)
        cur = to
        seen = {frm}
        while str(cur) in redirects:
            if cur in seen:
                raise SystemExit(f"redirect_overrides: would create cycle at id {cur} for {frm}->{to}")
            seen.add(cur)
            cur = redirects[str(cur)]
        if cur == frm:
            raise SystemExit(f"redirect_overrides: would create cycle for {frm}->{to}")
        redirects[str(frm)] = to
        if frm in no_redirect:
            no_redirect.remove(frm)
        applied += 1
    return dict(sorted(redirects.items(), key=lambda kv: int(kv[0]))), sorted(no_redirect), len(overrides), applied


def build_redirect_table(all_complexes, active_complex_ids=None):
    """The collapsed old->current redirect table the bundle ships.

    One definition, used by build() and by validate.py's program reference check. The
    count of applied overrides comes back too, because build() prints it; the tuple is
    (redirects, no_redirect, override_total, override_applied).
    """
    if active_complex_ids is None:
        active_complex_ids = {r.get("id") for r in all_complexes
                              if r.get("status") == "approved"}
    redirects, no_redirect = compute_complex_redirects(all_complexes, active_complex_ids)
    return apply_redirect_overrides(redirects, no_redirect, all_complexes,
                                    active_complex_ids)


def load_active():
    """Return (bundle, counts, excluded, missing). Nothing is written."""
    bundle, counts, excluded, missing = {}, {}, [], []
    for kind, paths in source_paths():
        rows = []
        for path in paths:
            if not Path(path).exists():
                missing.append(str(path))
                continue
            for line in open(path, encoding="utf-8"):
                if not line.strip():
                    continue
                rec = json.loads(line)
                if not is_active(rec):
                    excluded.append((kind, rec.get("id"), rec.get("status")))
                    continue
                rows.append(display_text(display_how_to(display_why(rec))) if kind == "complexes" else rec)
        rows.sort(key=lambda r: r.get("id", 0))
        bundle[kind] = rows
        counts[kind] = len(rows)
    care = load_care()
    bundle["care"] = care
    counts["care_body_areas"] = len(care["body_areas"])
    counts["care_cards"] = len(care["cards"])
    return bundle, counts, excluded, missing


def compute_version(bundle, keys=KEYS_V4):
    """Content hash of the payload. Deliberately excludes generated_at, so the
    version tracks the DATA and not the clock - otherwise every rebuild would
    produce a new version and the app would re-download for no reason.

    `keys` selects which top-level values count as content. The build uses KEYS_V4
    (complexes, circuits, conditioning, concepts, complex_redirects, programs,
    day_workouts, care) so a content change bumps the version. KEYS_V1-V3 are kept
    for verification of bundles produced before those key sets.

    Only keys PRESENT in the bundle are hashed. The canonical form matches the C#
    verifier (BundleHasher): json.dumps with sort_keys=True at every level,
    ensure_ascii=False (non-ASCII stays as raw UTF-8, never \\uXXXX), and
    separators=(",", ":") with no whitespace. The digest is SHA-256 hex, lowercased,
    truncated to the first 16 characters.
    """
    payload = json.dumps(
        {k: bundle[k] for k in keys if k in bundle},
        sort_keys=True, ensure_ascii=False, separators=(",", ":"),
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()[:16]


def current_version(keys=KEYS_V4):
    """The version the committed data/ would produce right now."""
    bundle, _, _, _ = load_active()
    if "complex_redirects" not in bundle:
        bundle = dict(bundle)
        active_complex_ids = {r.get("id") for r in bundle.get("complexes", [])
                              if isinstance(r.get("id"), int)}
        redirects, _, _, _ = build_redirect_table(load_all_complex_records(),
                                                   active_complex_ids)
        bundle["complex_redirects"] = redirects
    return compute_version(bundle, keys)


def current_counts():
    """The record counts the committed data/ would produce right now.

    Used by validate.py's staleness check alongside the version hash.
    """
    _, counts, _, _ = load_active()
    return counts


def sync_embedded():
    """Copy build/app-bundle.json over the copy embedded in the APK.

    Called from build() so every route that regenerates the bundle also
    refreshes the embedded asset. promote.py and annotate.py both call
    build(), so a promotion cannot land without the APK copy following it.

    Returns True if the embedded copy was changed. Byte-identical files are
    left alone (same mtime), which keeps this out of git status on a rebuild
    that changed nothing relevant.
    """
    source = BUILD / "app-bundle.json"
    if not source.exists():
        return False
    payload = source.read_bytes()
    EMBEDDED.parent.mkdir(parents=True, exist_ok=True)
    if EMBEDDED.exists() and EMBEDDED.read_bytes() == payload:
        return False
    EMBEDDED.write_bytes(payload)
    print(f"synced embedded APK bundle -> {EMBEDDED.relative_to(ROOT)}")
    return True


def build():
    bundle, counts, excluded, missing = load_active()
    active_complex_ids = {r.get("id") for r in bundle.get("complexes", []) if isinstance(r.get("id"), int)}
    all_complexes = load_all_complex_records()
    complex_redirects, no_redirect, override_total, override_applied = build_redirect_table(
        all_complexes, active_complex_ids)
    # The version covers V2 keys (including programs and complex_redirects).
    version_bundle = dict(bundle)
    version_bundle["complex_redirects"] = complex_redirects
    version = compute_version(version_bundle, VERSION_KEYS)
    generated_at = datetime.now(timezone.utc).isoformat(timespec="seconds")

    for path in missing:
        print(f"  ! missing source, skipped: {path}")

    ordered = {k: bundle[k] for k in KINDS if k in bundle}
    ordered["care"] = bundle["care"]
    ordered["complex_redirects"] = complex_redirects
    ordered["version"] = version
    ordered["generated_at"] = generated_at

    BUILD.mkdir(exist_ok=True)
    bundle_path = BUILD / "app-bundle.json"
    # newline="\n" keeps the generated bundle LF on Windows; the app hashes these
    # bytes and the repo stores data as LF, so platform line endings must not leak
    # into generated output.
    with open(bundle_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(ordered, f, ensure_ascii=False, separators=(",", ":"))
        f.write("\n")

    meta_path = BUILD / "bundle-meta.json"
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"version": version, "generated_at": generated_at,
                   "record_counts": counts}, f, ensure_ascii=False, indent=2)
        f.write("\n")

    sync_embedded()

    size = bundle_path.stat().st_size
    print(f"wrote {bundle_path.relative_to(ROOT)}  ({size:,} bytes, {size/1024:.1f} KB)")
    print(f"wrote {meta_path.relative_to(ROOT)}  ({meta_path.stat().st_size:,} bytes)")
    print(f"  version      : {version}")
    print(f"  generated_at : {generated_at}")
    print(f"  records      : {counts}  total={sum(counts.values())}")
    print(f"  programs     : {counts.get('programs', 0)}")
    print(f"  complex_redirects: {len(complex_redirects)} (computed={len(complex_redirects)-override_applied}, overrides_applied={override_applied}/{override_total})")
    if no_redirect:
        print(f"  superseded with no redirect ({len(no_redirect)}): {no_redirect}")
    else:
        print("  superseded with no redirect: none")
    if excluded:
        by = Counter(f"{k}/{s}" for k, _, s in excluded)
        print(f"  excluded     : {len(excluded)} "
              f"({', '.join(f'{k}={v}' for k, v in sorted(by.items()))})")
    else:
        print("  excluded     : none")
    return version


if __name__ == "__main__":
    build()