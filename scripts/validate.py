#!/usr/bin/env python3
"""
AEON validator.
Checks every complex in data/complexes/*.jsonl and the sport-scoped inboxes
(data/inbox/proposed/*.jsonl, data/inbox/rejected/*.jsonl) against the schema
and the biomechanical/structural checklist in AGENTS.md.

Usage:
  python3 scripts/validate.py                 # validate everything
  python3 scripts/validate.py data/inbox/proposed/badminton.jsonl   # validate one file
"""
import json, os, re, sys, glob
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REQUIRED_FIELDS = ["id", "name", "sport", "role", "category", "focus", "execution", "swap", "equipment", "status"]
VALID_SPORTS = {"Cricket", "Tennis", "Badminton", "Pickleball", "Hyrox", "Universal", "Bodybuilding"}
VALID_ROLES = {"All", "Batsman", "Pacer", "Spinner", "WK"}
VALID_CATEGORIES = {"Multi", "Primer", "Core", "Knee Dom", "Hip Dom", "Push", "Pull"}
VALID_STATUSES = {"proposed", "approved", "rejected", "superseded"}
# Superseded records are kept for history/audit, and rejected records are kept in
# data/inbox/rejected/ with a reason. Both are deliberately retired, so neither may
# trip the data-quality checks:
#   - superseded would otherwise duplicate the record that replaced it;
#   - rejected is by definition a record of something already declined, so it will
#     duplicate a live record and will already have had its warnings adjudicated.
# Neither is a proposal any more, so warning about one is pure noise.
INACTIVE_STATUSES = {"superseded", "rejected"}
# Approved complexes (all sports) require a muscles field (filled in place via annotate.py --muscles).
MUSCLES_REQUIRED_STATUSES = {"approved"}

# Per-sport goals vocabulary (optional). If present, any complex whose sport has an
# entry must use only these goal terms. Missing file = no vocabulary enforcement.
GOALS_VOCAB_PATH = ROOT / "schema" / "goals.vocabulary.json"
GOALS_VOCAB = None


def load_goals_vocab():
    global GOALS_VOCAB
    if GOALS_VOCAB is not None:
        return GOALS_VOCAB
    try:
        with open(GOALS_VOCAB_PATH, "r", encoding="utf-8") as f:
            GOALS_VOCAB = json.load(f)
    except FileNotFoundError:
        GOALS_VOCAB = {}
    except Exception:
        GOALS_VOCAB = {}
    return GOALS_VOCAB

# Heavy-load keywords that must never be followed immediately by a loaded
# single-leg landing or a station requiring a rack exit.
HEAVY_PATTERN = re.compile(r"\bheavy\b.*\b(squat|deadlift|press|row)\b", re.I)
RACK_RISK_PATTERN = re.compile(r"\bbarbell\b", re.I)
SINGLE_LEG_LANDING = re.compile(r"single[- ]leg.*(landing|stick)", re.I)
IMMEDIATE_PATTERN = re.compile(r"\bimmediate(ly)?\b", re.I)

# Spellings that count as "this implement was named in the text". Keys are
# lowercased equipment tags; a tag is considered used if any alias appears.
EQUIPMENT_ALIASES = {
    "dumbbell": ["dumbbell", "db"],
    "med ball": ["med ball", "medicine ball", "medball", "med-ball"],
    "ghd": ["ghd", "glute ham raise"],
    "trap bar": ["trap bar", "trapbar", "trap"],
    "ab wheel": ["ab wheel", "abwheel", "ab-wheel"],
    "ski erg": ["skierg", "ski erg"],
    "assault bike": ["assault", "bike"],
    "stability ball": ["stability ball"],
    "heavy bag": ["heavy bag"],
    "sandbag": ["sandbag"],
    "kettlebell": ["kettlebell", "kb"],
    "jump rope": ["jump rope", "rope"],
    "pull-up bar": ["pull-up bar", "pull up bar", "pull-up", "chin"],
    "cones": ["cone"],
    "bodyweight": ["bodyweight", "body weight", "unweighted"],
    "partner": ["partner"],
    "box": ["box"],
    "bench": ["bench"],
    "machine": ["machine"],
    "barbell": ["barbell", "bb"],
    "cable": ["cable"],
    "trx": ["trx"],
}

# Implements an athlete can get without booking anything. Everything not listed
# here is treated as reserved/scarce by default — conservative on purpose, since
# this only ever produces a warning.
COMMON_TIER = {
    "Bodyweight", "Dumbbell", "Band", "Med Ball", "Tennis Ball",
    "Wall", "Partner", "Cones", "Jump Rope", "Mat", "Plate",
    "Pull-Up Bar",
}


def load_jsonl(path):
    records = []
    with open(path, encoding="utf-8") as f:
        for i, line in enumerate(f, 1):
            line = line.strip()
            if not line:
                continue
            try:
                records.append((i, json.loads(line)))
            except json.JSONDecodeError as e:
                yield_error(path, i, f"invalid JSON: {e}")
    return records


ERRORS = []
WARNINGS = []


def yield_error(path, line_no, msg):
    ERRORS.append(f"{path}:{line_no}  {msg}")


def yield_warning(path, line_no, msg):
    WARNINGS.append(f"{path}:{line_no}  {msg}")


def check_record(path, line_no, r, complex_schema=None):
    for field in REQUIRED_FIELDS:
        if field not in r or r[field] in (None, ""):
            yield_error(path, line_no, f"missing required field '{field}'")
    if r.get("sport") not in VALID_SPORTS:
        yield_error(path, line_no, f"sport '{r.get('sport')}' not in {sorted(VALID_SPORTS)}")
    if r.get("category") not in VALID_CATEGORIES:
        yield_error(path, line_no, f"category '{r.get('category')}' not in {sorted(VALID_CATEGORIES)}")
    if not isinstance(r.get("equipment"), list) or not r.get("equipment"):
        yield_error(path, line_no, "equipment must be a non-empty array")
    if r.get("status") not in VALID_STATUSES:
        yield_error(path, line_no, f"status '{r.get('status')}' not in {sorted(VALID_STATUSES)}")

    execution = r.get("execution", "")
    # Rule: a heavy barbell lift immediately followed by another movement
    # has no safe exit (can't drop a barbell like a dumbbell/sled/trap bar).
    if RACK_RISK_PATTERN.search(execution) and HEAVY_PATTERN.search(execution) and IMMEDIATE_PATTERN.search(execution):
        yield_error(path, line_no, f"[{r.get('name')}] heavy barbell lift + 'immediate' next movement - no safe exit, swap to trap bar/dumbbell/sled")

    # Rule: heavy load word near a single-leg landing phrase.
    if SINGLE_LEG_LANDING.search(execution) and re.search(r"\bheavy\b", execution, re.I):
        yield_error(path, line_no, f"[{r.get('name')}] heavy load paired with a single-leg landing - check unilateral landing safety")

    check_also_suits(path, line_no, r)
    check_equipment_tags(path, line_no, r)
    check_goals(path, line_no, r)
    check_muscles(path, line_no, r)
    check_inversion(path, line_no, r)
    check_schema_conformance(path, line_no, r, "complex", complex_schema)




def check_goals(path, line_no, r):
    """If a per-sport goals vocabulary exists, every goal term must be in it.

    Applies to any complex record (any status, including inbox/proposed/rejected),
    but only for sports that have an entry in schema/goals.vocabulary.json.
    Missing vocab file or missing sport entry => no enforcement.
    """
    goals = r.get("goals")
    if goals is None:
        return
    if not isinstance(goals, list):
        yield_error(path, line_no, f"[{r.get('name')}] goals must be an array")
        return
    sport = r.get("sport")
    vocab = load_goals_vocab()
    allowed = vocab.get(sport) if isinstance(vocab, dict) else None
    if not allowed:
        return
    allowed_set = set(allowed)
    for g in goals:
        if not isinstance(g, str):
            yield_error(path, line_no, f"[{r.get('name')}] goal must be a string")
            continue
        if g not in allowed_set:
            yield_error(path, line_no, f"[{r.get('name')}] goal {g!r} is not in {sport} goals vocabulary")


def check_muscles(path, line_no, r):
    """Require a short non-empty muscles string for every approved complex."""
    sport = r.get("sport")
    if r.get("status") not in MUSCLES_REQUIRED_STATUSES:
        return
    muscles = r.get("muscles")
    if not isinstance(muscles, str) or not muscles.strip():
        yield_error(path, line_no, f"[{r.get('name')}] muscles is required for {sport} (non-empty string)")
        return
    if len(muscles) > 300:
        yield_error(path, line_no, f"[{r.get('name')}] muscles is too long ({len(muscles)} chars, max 300)")
def check_inversion(path, line_no, r):
    """The inversion check from AGENTS.md filter 3, mechanised.

    A swap exists for when the primary implement is taken, so it must never need
    more than the primary, nor something harder to obtain. Two conditions:

      A. swap_equipment holds more distinct implements than equipment.
      B. every swap implement is reserved/scarce while the primary has at least
         one common-tier implement — i.e. cheap was traded for scarce.

    Condition B only judges the implements the swap ADDS. An implement the
    primary already carries is not a cost of the swap — the athlete needs it
    either way, so its tier says nothing about which option is easier to get.
    Without this exclusion a swap that reuses the primary's own implement (and
    needs strictly fewer things) was flagged for that implement being reserved,
    which is the opposite of an inversion. Condition A is deliberately untouched:
    a genuine implement-count inversion stays visible even when the swap shares
    equipment with the primary.

    Condition B fires on ANY scarce implement the swap adds, not only when every
    swapped implement is scarce. The old "all" test let a swap pair one
    common-tier tag with one scarce implement and slip through entirely, which is
    the same cheap-for-scarce trade the rule exists to catch.

    Skipped on superseded records: they are frozen audit history and can never
    be promoted, so flagging them is pure noise.
    """
    if r.get("status") in INACTIVE_STATUSES:
        return
    eq = [e for e in r.get("equipment", []) if isinstance(e, str)]
    sw = [e for e in (r.get("swap_equipment") or []) if isinstance(e, str)]
    if not sw:
        return

    if len(sw) > len(eq):
        yield_warning(
            path, line_no,
            f"[{r.get('name')}] INVERSION: swap needs {len(sw)} implements {sw} but the "
            f"primary needs {len(eq)} {eq} — the fallback is harder to get than the default")

    # Only implements the swap adds are judged: one the primary already carries is
    # needed either way, so it is not a cost of choosing the swap. And ANY scarce
    # implement the swap adds is enough - pairing one common-tier tag alongside a
    # scarce one is still trading cheap for scarce, which the old "all" test missed.
    added = [e for e in sw if e not in eq]
    if added and any(e not in COMMON_TIER for e in added) and any(e in COMMON_TIER for e in eq):
        yield_warning(
            path, line_no,
            f"[{r.get('name')}] INVERSION: swap needs reserved implements {added} while "
            f"the primary has common-tier {eq} — check the swap is really the easier option")


def check_also_suits(path, line_no, r):
    """also_suits is OTHER SPORTS; also_suits_roles is other ROLES in this sport.

    Reported as warnings, not errors: the coach sees them rather than having the
    validator block the run.

    Enum/shape checks run on all records (including superseded/rejected) so
    structurally invalid values are never silently accepted. The "repeats own
    role" semantic check is skipped for inactive records like other data-quality
    checks here.
    """
    inactive = r.get("status") in INACTIVE_STATUSES
    own_role = r.get("role")
    also_suits = r.get("also_suits", [])
    if also_suits is None:
        also_suits = []
    if not isinstance(also_suits, list):
        yield_error(path, line_no, f"[{r.get('name')}] also_suits must be an array")
        also_suits = []
    for v in also_suits:
        if not isinstance(v, str) or v not in VALID_SPORTS:
            yield_error(
                path, line_no,
                f"[{r.get('name')}] also_suits '{v}' is not a bare sport name - cross-role "
                f"fits belong in also_suits_roles")
    also_suits_roles = r.get("also_suits_roles", [])
    if also_suits_roles is None:
        also_suits_roles = []
    if not isinstance(also_suits_roles, list):
        yield_error(path, line_no, f"[{r.get('name')}] also_suits_roles must be an array")
        also_suits_roles = []
    for v in also_suits_roles:
        if not isinstance(v, str) or v not in VALID_ROLES:
            yield_error(path, line_no, f"[{r.get('name')}] also_suits_roles '{v}' not in {sorted(VALID_ROLES)}")
        elif not inactive and v == own_role:
            yield_warning(path, line_no, f"[{r.get('name')}] also_suits_roles repeats its own role '{v}'")


def check_equipment_tags(path, line_no, r):
    """Flag implements tagged in `equipment` that name neither movement.

    Alias-aware so abbreviations (DB, KB) are not false positives. `Bodyweight`
    is exempt: it is a modality, not a reservable implement, so a record can
    legitimately be bodyweight without the word appearing in either field.

    Skipped on superseded records, like every other data-quality check here.
    """
    if r.get("status") in INACTIVE_STATUSES:
        return
    blob = f" {r.get('execution', '').lower()} {r.get('swap', '').lower()} "
    for e in r.get("equipment", []):
        if not isinstance(e, str) or e.lower() == "bodyweight":
            continue
        if not any(a in blob for a in EQUIPMENT_ALIASES.get(e.lower(), [e.lower()])):
            yield_warning(path, line_no, f"[{r.get('name')}] equipment '{e}' appears in neither execution nor swap")


def check_duplicates(all_records):
    # name/execution -> (id, location) of the first active record seen
    seen_names = {}
    seen_exec = {}

    for path, line_no, r in all_records:
        # Superseded records stay on disk for audit but are retired, so they are
        # skipped here — a replacement is allowed to reuse the same name/execution.
        if r.get("status") in INACTIVE_STATUSES:
            continue

        # A record may declare "supersedes": <id> to say it is the deliberate
        # replacement for an existing approved record. That is the normal
        # transitional state between "proposal written" and "coach promotes it",
        # and it is exempt from the duplicate checks below — but ONLY for the
        # exact id it names, so genuine accidental duplicates still fail.
        sid = r.get("supersedes")
        replaces = sid if isinstance(sid, int) else None

        name_key = (r.get("sport"), r.get("name", "").strip().lower())
        if name_key in seen_names:
            prev_id, prev_loc = seen_names[name_key]
            if not (replaces is not None and replaces == prev_id):
                yield_error(path, line_no, f"duplicate name '{r.get('name')}' also at {prev_loc}")
        seen_names[name_key] = (r.get("id"), f"{path}:{line_no}")

        exec_key = re.sub(r"\s+", " ", r.get("execution", "").strip().lower())
        if exec_key and exec_key in seen_exec:
            prev_id, prev_loc = seen_exec[exec_key]
            if not (replaces is not None and replaces == prev_id):
                yield_error(path, line_no, f"near-duplicate execution text, also at {prev_loc} — consider sharing a pattern_id instead of a new complex")
        seen_exec[exec_key] = (r.get("id"), f"{path}:{line_no}")


def load_schema(name):
    """Read schema/<name>.schema.json, or None if it cannot be read.

    Schemas are documentation that nothing read until check_conditioning; this is
    the single accessor for them, so a future record type validates against the
    same file rather than a re-implementation of it."""
    path = ROOT / "schema" / f"{name}.schema.json"
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:            # noqa: BLE001
        yield_warning(f"schema/{name}.schema.json", 1,
                      f"could not be read ({exc}) - skipping schema conformance")
        return None


_JSONSCHEMA_IMPORT_FAILED_WARNED = False
_REQUIRE_JSONSCHEMA = False


def check_schema_conformance(path, line_no, r, schema_name, schema):
    """Validate one record against its JSON schema.

    Uses the real jsonschema library rather than hand-rolling draft-07 rules, so
    required/type/enum/minimum are enforced by one implementation instead of a
    conditioning-specific copy that could drift from the schema file.

    Default behavior: if jsonschema is unavailable or the schema cannot be read,
    warn once rather than failing the run. With --require-jsonschema, missing
    jsonschema or an unreadable schema is a hard error (used in CI).
    """
    global _JSONSCHEMA_IMPORT_FAILED_WARNED
    if schema is None:
        if _REQUIRE_JSONSCHEMA:
            yield_error(path, line_no, f"schema {schema_name}: schema not loaded but --require-jsonschema is set")
        return
    try:
        import jsonschema
    except ImportError:
        if _REQUIRE_JSONSCHEMA:
            yield_error(path, line_no,
                        "jsonschema not installed but --require-jsonschema is set "
                        "(pip install jsonschema)")
        elif not _JSONSCHEMA_IMPORT_FAILED_WARNED:
            _JSONSCHEMA_IMPORT_FAILED_WARNED = True
            yield_warning(path, line_no,
                          "jsonschema not installed - skipping schema conformance "
                          "(pip install jsonschema to enable)")
        return
    validator = jsonschema.Draft7Validator(schema)
    for err in sorted(validator.iter_errors(r), key=lambda e: list(e.path)):
        where = "/".join(str(p) for p in err.path) or "(root)"
        yield_error(path, line_no, f"schema {schema_name}: {where}: {err.message}")


# Conditioning targets are free-form by design: the unit is context-dependent on
# modality (pace km/h, watts, seconds, grade, load, belt instruction). The schema
# types them as bare strings for that reason. So this recognises STRUCTURE - a
# comparator, a number, or an explicit no-target marker - and flags text with no
# recognisable quantity. It deliberately does not parse units or ranges, because
# no single range format would fit all four shapes present in the data.
TARGET_NO_NUMBER_OK = {"flat", "belt off", "level", "n/a", "na", "none", "-"}
TARGET_STRUCTURED = re.compile(
    r"(^-\s*$)"            # explicit no-target marker
    r"|(<\s*\d)"           # under N   ("<11.2s", "< 1:50/500m pace")
    r"|(>\s*\d)"           # over N    (">420W")
    r"|(\d+\s*[-\u2013]\s*\d+)"   # range ("18.5-21.5 kmh")
    r"|(\d)",              # bare number/grade ("10% grade", "Level 12")
    re.I)


def check_targets(path, line_no, r):
    """male_target / female_target, when present, are well-formed.

    Optional in the schema, so absence is never flagged. Warnings rather than
    errors: these are hand-entered coaching strings and the coach judges them."""
    for field in ("male_target", "female_target"):
        val = r.get(field)
        if val is None:
            continue
        if not isinstance(val, str):
            yield_error(path, line_no, f"{field} must be a string, got {type(val).__name__}")
            continue
        if not val.strip():
            yield_warning(path, line_no,
                          f"{field} is empty - use '-' if there is deliberately no target")
            continue
        if not TARGET_STRUCTURED.search(val) and val.strip().lower() not in TARGET_NO_NUMBER_OK:
            yield_warning(path, line_no,
                          f"{field} '{val}' has no recognisable quantity or placeholder "
                          f"- check it is not malformed")


HOW_TO_MAX = 700


def check_how_to(path, line_no, r):
    """how_to is optional; when present it must be a non-empty string, max 700 chars."""
    if "how_to" not in r:
        return
    val = r.get("how_to")
    if not isinstance(val, str):
        yield_error(path, line_no, f"how_to must be a string, got {type(val).__name__}")
        return
    if not val.strip():
        yield_error(path, line_no, "how_to must not be empty when present")
        return
    if len(val) > HOW_TO_MAX:
        yield_error(path, line_no,
                    f"how_to is {len(val)} characters (max {HOW_TO_MAX})")


def check_conditioning_also_suits(path, line_no, r):
    """also_suits is optional; when present must be valid sports, unique, and not own sport."""
    if "also_suits" not in r:
        return
    val = r.get("also_suits")
    if not isinstance(val, list):
        yield_error(path, line_no, f"also_suits must be an array, got {type(val).__name__}")
        return
    seen = set()
    for item in val:
        if not isinstance(item, str):
            yield_error(path, line_no, f"also_suits item must be a string, got {type(item).__name__}")
            continue
        if item not in VALID_SPORTS:
            yield_error(path, line_no, f"also_suits '{item}' not in {sorted(VALID_SPORTS)}")
            continue
        if item in seen:
            yield_error(path, line_no, f"also_suits contains duplicate '{item}'")
            continue
        seen.add(item)
        if item == r.get("sport"):
            yield_error(path, line_no, f"also_suits must not contain the record's own sport '{item}'")


def check_conditioning_record(path, line_no, r, schema, required):
    """Validate one conditioning protocol record.

    Conditioning is a genuinely different shape from Complex - no role, category,
    focus, execution, swap or equipment - so the Complex-specific checks
    (check_equipment_tags, check_inversion, the clunk-test regexes) do not apply
    and are not run here.
    """
    for field in required:
        if field not in r or r[field] in (None, ""):
            yield_error(path, line_no, f"missing required field '{field}'")

    if r.get("status") not in VALID_STATUSES:
        yield_error(path, line_no,
                    f"status '{r.get('status')}' not in {sorted(VALID_STATUSES)}")

    check_schema_conformance(path, line_no, r, "conditioning", schema)
    check_targets(path, line_no, r)
    check_how_to(path, line_no, r)
    check_conditioning_also_suits(path, line_no, r)


def check_ids(all_records):
    ids = {}
    # Superseded records DO still occupy their id — they must never be reused,
    # and circuits may still reference them.
    for path, line_no, r in all_records:
        cid = r.get("id")
        if cid in ids:
            yield_error(path, line_no, f"duplicate id {cid}, also at {ids[cid]}")
        else:
            ids[cid] = f"{path}:{line_no}"


def check_circuit_refs(circuit_paths, complex_ids, conditioning_ids):
    for path in circuit_paths:
        for line_no, r in load_jsonl(path):
            for st in r.get("stations", []):
                rt, rid = st.get("ref_type"), st.get("ref_id")
                if rt == "complex" and rid not in complex_ids:
                    yield_error(path, line_no, f"circuit '{r.get('name')}' references complex id {rid} which does not exist")
                if rt == "conditioning" and rid not in conditioning_ids:
                    yield_error(path, line_no, f"circuit '{r.get('name')}' references conditioning id {rid} which does not exist")


def check_bundle_freshness():
    """Warn when build/bundle-meta.json no longer matches what data/ would produce.

    The apps read build/app-bundle.json from raw.githubusercontent.com, so a
    stale bundle means the apps silently serve outdated data no matter how clean
    data/ is. That failure is invisible by construction - nothing in the records
    is wrong - so it needs its own check.

    Covers drift that promote.py's auto-rebuild cannot: a hand edit to a data
    file, a failed build, a rebuild that was never committed, or a checkout
    that landed data/ without the bundle.

    Deliberately a WARNING, not an error. Stale data published is bad, but the
    records themselves are valid and the fix is a rebuild, not a data change -
    blocking a validation run over it would train people to ignore this output.
    """
    meta_path = ROOT / "build/bundle-meta.json"
    rel = "build/bundle-meta.json"
    if not meta_path.exists():
        yield_warning(rel, 1, "does not exist - run scripts/build_bundle.py")
        return
    try:
        meta = json.loads(meta_path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        yield_warning(rel, 1, f"is unreadable ({exc}) - run scripts/build_bundle.py")
        return

    committed = meta.get("version")
    try:
        if str(ROOT / "scripts") not in sys.path:
            sys.path.insert(0, str(ROOT / "scripts"))
        from build_bundle import current_version
        live = current_version()
    except Exception as exc:                      # noqa: BLE001 - a broken check must not fail the run
        yield_warning(rel, 1, f"could not recompute the bundle version ({exc}) - skipping staleness check")
        return

    if committed != live:
        yield_warning(rel, 1,
            f"published bundle is STALE: meta says version {committed!r} but data/ now "
            f"hashes to {live!r}. The apps are serving outdated data. Fix with: "
            f"python scripts/build_bundle.py && git add build/ && git commit && git push")


def check_embedded_freshness():
    """Error when the bundle embedded in the APK differs from the published one.

    src/Aeon.App/Resources/Raw/app-bundle.json is a second copy of
    build/app-bundle.json, and it is the app's offline fallback - what gets
    served with no network and no usable cache. build_bundle.sync_embedded()
    writes it on every build, so it should never diverge.

    It did, repeatedly. It was refreshed by hand, so every data commit shipped
    an APK carrying an older bundle, and nothing said so: the records were
    valid, the published bundle was current, and the stale copy was only
    visible by comparing two files nobody thought to compare. A rebuild with no
    relevant change, a hand-edited embedded file, or a checkout that landed
    build/ without it would all reopen it.

    An ERROR, unlike check_bundle_freshness. A stale published bundle is a
    deployment lag and a rebuild fixes it with no judgement needed; a stale
    embedded copy means the APK and the website serve different data, and the
    app will quietly keep serving the old one after the network copy is already
    current. That is a correctness split, not a lag, and it should stop the run.
    """
    embedded = ROOT / "src/Aeon.App/Resources/Raw/app-bundle.json"
    published = ROOT / "build/app-bundle.json"
    emb_rel = "src/Aeon.App/Resources/Raw/app-bundle.json"
    pub_rel = "build/app-bundle.json"

    if not published.exists():
        return                          # bundle not built yet; build_bundle owns that
    if not embedded.exists():
        yield_error(emb_rel, 1,
                    "does not exist - the APK has no offline bundle. Fix with: "
                    "python scripts/build_bundle.py")
        return

    emb_bytes = embedded.read_bytes()
    pub_bytes = published.read_bytes()
    if emb_bytes == pub_bytes:
        return

    try:
        emb_v = json.loads(emb_bytes.decode("utf-8")).get("version")
        pub_v = json.loads(pub_bytes.decode("utf-8")).get("version")
    except (UnicodeDecodeError, ValueError):
        emb_v = pub_v = None

    detail = ""
    if emb_v and pub_v:
        detail = f" (embedded {emb_v!r}, published {pub_v!r})"
    yield_error(emb_rel, 1,
                f"does not match {pub_rel}{detail}. The APK would ship a different "
                f"dataset than the website serves. Fix with: "
                f"python scripts/build_bundle.py")


def main():
    global _REQUIRE_JSONSCHEMA
    complex_paths = glob.glob(str(ROOT / "data/complexes/*.jsonl"))
    inbox_paths = (glob.glob(str(ROOT / "data/inbox/proposed/*.jsonl")) +
                   glob.glob(str(ROOT / "data/inbox/rejected/*.jsonl")))
    circuit_paths = glob.glob(str(ROOT / "data/circuits.jsonl"))
    conditioning_paths = glob.glob(str(ROOT / "data/conditioning.jsonl"))

    # Conditioning lives in the same inbox directory but is a different record type.
    # It must be routed to check_conditioning_record, not check_record, or every
    # correctly-shaped protocol reports phantom errors for the complex-only fields
    # (role, category, focus, execution, swap, equipment) that it rightly lacks.
    CONDITIONING_INBOX = "conditioning.jsonl"

    def is_conditioning_path(p):
        return os.path.basename(p) == CONDITIONING_INBOX

    argv = sys.argv[1:]
    _REQUIRE_JSONSCHEMA = "--require-jsonschema" in argv
    argv = [a for a in argv if a != "--require-jsonschema"]

    if argv:
        targets = [p for p in argv if not is_conditioning_path(p)]
        cond_only = [p for p in argv if is_conditioning_path(p)]
        if not targets and not cond_only:
            targets = complex_paths + inbox_paths
    else:
        targets = [p for p in complex_paths + inbox_paths if not is_conditioning_path(p)]
        cond_only = []

    # A conditioning file named on the command line is checked instead of the default
    # inbox, so `validate.py data/inbox/proposed/conditioning.jsonl` inspects exactly
    # what it says. Without this the single-file form silently reported 0 records.
    explicit_cond = [Path(p) for p in cond_only]
    staging_paths = explicit_cond if explicit_cond else [
        ROOT / "data/inbox/proposed" / CONDITIONING_INBOX,
        ROOT / "data/inbox/rejected" / CONDITIONING_INBOX,
    ]

    complex_schema = load_schema("complex")
    all_records = []
    for path in targets:
        for line_no, r in load_jsonl(path):
            check_record(path, line_no, r, complex_schema)
            all_records.append((path, line_no, r))

    # Staged conditioning is included here too, so its ids are checked against the
    # live conditioning file and report a friendly message, rather than being
    # reported as a duplicate complex id (the two id spaces overlap deliberately).
    if staging_paths:
        for path in staging_paths:
            for line_no, r in load_jsonl(path):
                all_records.append((path, line_no, r))

    check_duplicates([t for t in all_records if not os.path.basename(t[0]) == CONDITIONING_INBOX])
    check_ids([t for t in all_records if not os.path.basename(t[0]) == CONDITIONING_INBOX])

    full_repo = not argv
    complex_ids = {r["id"] for _, _, r in all_records if "name" in r and "execution" in r}

    # Conditioning is validated as records in their own right, not only as
    # reference targets for circuits. It is a separate pass because its ids (1-33)
    # deliberately overlap the complex ids (1-33), so feeding it through check_ids
    # would report 33 false duplicate-id errors. Runs in single-file mode too, so a
    # staged protocol is checked before anyone promotes it.
    cond_schema = load_schema("conditioning")
    cond_required = cond_schema.get("required", []) if cond_schema else []
    conditioning_records = []
    for path in (conditioning_paths if full_repo else []) + staging_paths:
        for line_no, r in load_jsonl(path):
            check_conditioning_record(path, line_no, r, cond_schema, cond_required)
            conditioning_records.append((path, line_no, r))

    # Id uniqueness covers the LIVE conditioning file only. A staged record's id is
    # a placeholder: promote.py assigns the real id on promotion, so a collision
    # between a staged placeholder and a live id is not a real conflict and flagging
    # it would be noise. (Staged complexes carry unique placeholder ids for the
    # opposite reason - there, check_ids does run over the inbox.)
    live_cond_path = str((ROOT / "data" / "conditioning.jsonl").resolve())
    check_ids([t for t in conditioning_records
               if str(Path(t[0]).resolve()) == live_cond_path])

    if full_repo:
        conditioning_ids = {r["id"] for _, _, r in conditioning_records}
        check_circuit_refs(circuit_paths, complex_ids, conditioning_ids)
        check_bundle_freshness()
        check_embedded_freshness()

    if ERRORS:
        print(f"FAILED - {len(ERRORS)} issue(s):\n")
        for e in ERRORS:
            print(" -", e)
        if WARNINGS:
            print(f"\nplus {len(WARNINGS)} warning(s):\n")
            for w in WARNINGS:
                print(" ~", w)
        sys.exit(1)
    else:
        non_cond = [t for t in all_records if os.path.basename(t[0]) != CONDITIONING_INBOX]
        total = len(non_cond) + len(conditioning_records)
        print(f"OK - {total} record(s) validated, no issues.")
        if WARNINGS:
            print(f"\n{len(WARNINGS)} warning(s):\n")
            for w in WARNINGS:
                print(" ~", w)


if __name__ == "__main__":
    main()
