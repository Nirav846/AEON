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
VALID_SPORTS = {"Cricket", "Tennis", "Badminton", "Pickleball", "Volleyball", "Hyrox", "Universal", "Bodybuilding"}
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


_REQUIRE_FRESH_BUNDLE = False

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
    # A stale bundle is only a warning while editing; CI passes --require-fresh-bundle.
    report = yield_error if _REQUIRE_FRESH_BUNDLE else yield_warning

    meta_path = ROOT / "build/bundle-meta.json"
    rel = "build/bundle-meta.json"
    if not meta_path.exists():
        report(rel, 1, "does not exist - run scripts/build_bundle.py")
        return
    try:
        meta = json.loads(meta_path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        report(rel, 1, f"is unreadable ({exc}) - run scripts/build_bundle.py")
        return

    committed = meta.get("version")
    try:
        if str(ROOT / "scripts") not in sys.path:
            sys.path.insert(0, str(ROOT / "scripts"))
        from build_bundle import current_version
        live = current_version()
    except Exception as exc:                      # noqa: BLE001 - a broken check must not fail the run
        report(rel, 1, f"could not recompute the bundle version ({exc}) - skipping staleness check")
        return

    if committed != live:
        report(rel, 1,
            f"published bundle is STALE: meta says version {committed!r} but data/ now "
            f"hashes to {live!r}. The apps are serving outdated data. Fix with: "
            f"python scripts/build_bundle.py && git add build/ && git commit && git push")
        return

    # Version now covers programs and complex_redirects too, but keep a count check as
    # a belt-and-braces guard against any future mismatch.
    try:
        from build_bundle import current_counts
        live_counts = current_counts()
    except Exception:                             # noqa: BLE001 - version check already ran
        live_counts = {}
    published_counts = meta.get("record_counts") or {}
    drift = {k: (published_counts[k], live_counts.get(k))
             for k in published_counts
             if k in live_counts and published_counts[k] != live_counts[k]}
    if drift:
        detail = ", ".join(f"{k} {was}->{now}" for k, (was, now) in sorted(drift.items()))
        report(rel, 1,
            f"published bundle is STALE: record counts {detail} but the version is "
            f"unchanged. The app may not re-download it. "
            f"Fix with: python scripts/build_bundle.py && git add build/ && git commit && git push")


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


# ---------------------------------------------------------------------------
# Programs
# ---------------------------------------------------------------------------
# A program is a hand-written template of one repeating week: a list of sessions whose
# entries reference approved complexes or conditioning protocols by id. It is a third
# record type, so it is routed here rather than through check_record - a correctly
# shaped program has no category, focus, execution, swap or equipment, and the complex
# checks would report phantom errors for every field it rightly lacks.
#
# Sets, reps and rest live only in an entry's free-text rx and in the program's
# progression note. Nothing here checks prescriptions, because the design says there
# are none to check: the referenced complexes and protocols stay prescription-free.
PROGRAMS_INBOX = "programs.jsonl"
PROGRAMS_FILE = ROOT / "data" / "programs.jsonl"
DAY_WORKOUTS_FILE = ROOT / "data" / "day_workouts.jsonl"
CARE_DIR = ROOT / "data" / "care"
CARE_CARDS_DIR = CARE_DIR / "cards"
CARE_AREAS_FILE = CARE_DIR / "body_areas.jsonl"


def is_programs_path(p):
    return os.path.basename(str(p)) == PROGRAMS_INBOX


def is_day_workouts_path(p):
    return os.path.basename(str(p)) == "day_workouts.jsonl"


def also_suits_applies(home_sport, also_suits, target_sport):
    """Sport coherence for a program reference, mirroring src/Aeon.Data/AlsoSuitsRule.cs.

    The app decides "does this record suit this sport?" with that C# rule, so the
    validator must decide it the same way or it would bless a reference the browse
    screens will never show. Kept deliberately tiny and identical in shape:

      - the record's own sport is not a cross-sport fit (handled by the caller);
      - a Universal record suits any target;
      - a Universal target receives no also rows;
      - otherwise the target must be listed in also_suits.
    """
    if home_sport == target_sport:
        return True
    if target_sport == "Universal":
        return False
    if home_sport == "Universal":
        return True
    return target_sport in (also_suits or [])


def program_context():
    """Reference targets, per-sport roles and the redirect table, built once per run.

    Only approved complexes and approved conditioning protocols are legal reference
    targets. Every complex id is kept as well, purely so an error can say why an id
    was refused ("that complex exists with status 'superseded'").

    The redirect table is imported from build_bundle.py rather than re-implemented:
    it is the same collapsed old->current map that ships in the bundle, and this
    check's job is to tell an author which id to use. A second definition would drift
    and send them to a dead record.
    """
    approved_complexes, all_complexes = {}, {}
    for path in glob.glob(str(ROOT / "data/complexes/*.jsonl")):
        for _, r in load_jsonl(path):
            rid = r.get("id")
            if not isinstance(rid, int):
                continue
            all_complexes[rid] = r
            if r.get("status") == "approved":
                approved_complexes[rid] = r

    approved_conditioning = {}
    cond_path = ROOT / "data/conditioning.jsonl"
    if cond_path.exists():
        for _, r in load_jsonl(cond_path):
            if r.get("status") == "approved" and isinstance(r.get("id"), int):
                approved_conditioning[r["id"]] = r

    roles = {}
    for r in all_complexes.values():
        roles.setdefault(r.get("sport"), set()).add(r.get("role"))

    redirects = {}
    try:
        if str(ROOT / "scripts") not in sys.path:
            sys.path.insert(0, str(ROOT / "scripts"))
        from build_bundle import build_redirect_table, load_all_complex_records
        redirects, _, _, _ = build_redirect_table(load_all_complex_records())
    except (Exception, SystemExit):              # noqa: BLE001 - a hint must never fail the run
        redirects = {}

    return {
        "complexes": approved_complexes,
        "approved_complexes": approved_complexes,
        "all_complexes": all_complexes,
        "other_complexes": all_complexes,
        "conditioning": approved_conditioning,
        "roles": roles,
        "redirects": redirects,
    }


def check_program_text(path, line_no, where, e):
    """rx and note are free text, but blank or space-padded text is a data-entry slip."""
    rx = e.get("rx")
    if isinstance(rx, str):
        if not rx.strip():
            yield_error(path, line_no, f"{where}: rx must be a non-blank string")
        elif rx != rx.strip():
            yield_error(path, line_no, f"{where}: rx has leading or trailing spaces")
    note = e.get("note")
    if note is not None:
        if not isinstance(note, str):
            yield_error(path, line_no, f"{where}: note must be a string when present")
        elif not note.strip():
            yield_error(path, line_no, f"{where}: note must be a non-blank string")
        elif note != note.strip():
            yield_error(path, line_no, f"{where}: note has leading or trailing spaces")


def check_program_record(path, line_no, r, schema, ctx, schema_only=False):
    """Validate one program record.

    schema_only is used for data/inbox/rejected/programs.jsonl. A rejected program is
    a record of something already declined, and its references have usually moved on
    since, so its semantic checks would report errors nobody can act on.
    """
    check_schema_conformance(path, line_no, r, "program", schema)
    if schema_only:
        return

    name = r.get("name")
    label = f"[{name}]"

    if r.get("status") not in VALID_STATUSES:
        yield_error(path, line_no, f"status '{r.get('status')}' not in {sorted(VALID_STATUSES)}")

    # Same per-sport vocabulary rule as complexes: enforced only where
    # schema/goals.vocabulary.json has an entry for the sport.
    check_goals(path, line_no, r)

    sport = r.get("sport")
    role = r.get("role")
    sport_roles = ctx["roles"].get(sport, set())
    if role != "All" and role not in sport_roles:
        yield_error(path, line_no,
                    f"{label} role '{role}' does not exist for {sport} among complexes - "
                    f"use 'All' or one of {sorted(sport_roles)}")

    weeks = r.get("weeks")
    week_count = None
    if weeks is not None:
        if not isinstance(weeks, list):
            yield_error(path, line_no, f"{label} weeks must be an array")
        else:
            seen_week_nums = set()
            for i, w in enumerate(weeks, 1):
                if not isinstance(w, dict):
                    yield_error(path, line_no, f"{label} weeks[{i}] must be an object")
                    continue
                num = w.get("week")
                if not isinstance(num, int):
                    yield_error(path, line_no, f"{label} weeks[{i}] week must be an integer")
                else:
                    if num != i:
                        yield_error(path, line_no, f"{label} weeks[{i}] week must be {i} in order")
                    if num in seen_week_nums:
                        yield_error(path, line_no, f"{label} week number {num} is duplicated")
                    seen_week_nums.add(num)
                lab = w.get("label")
                if not isinstance(lab, str) or not lab.strip():
                    yield_error(path, line_no, f"{label} weeks[{i}] label must be a non-empty string")
                elif lab != lab.strip():
                    yield_error(path, line_no, f"{label} weeks[{i}] label has leading or trailing spaces")
            week_count = len(weeks)

    waves = r.get("waves")
    wave_map = {}
    if waves is not None:
        if not isinstance(waves, list):
            yield_error(path, line_no, f"{label} waves must be an array")
        else:
            if weeks is None:
                yield_error(path, line_no, f"{label} waves requires weeks")
            for i, w in enumerate(waves, 1):
                if not isinstance(w, dict):
                    yield_error(path, line_no, f"{label} waves[{i}] must be an object")
                    continue
                key = w.get("key")
                if not isinstance(key, str) or not key.strip():
                    yield_error(path, line_no, f"{label} waves[{i}] key must be a non-empty string")
                else:
                    if key in wave_map:
                        yield_error(path, line_no, f"{label} wave key '{key}' is duplicated")
                    wave_map[key] = w
                wweeks = w.get("weeks")
                if not isinstance(wweeks, list):
                    yield_error(path, line_no, f"{label} waves[{i}] weeks must be an array")
                else:
                    if week_count is not None and len(wweeks) != week_count:
                        yield_error(path, line_no,
                                    f"{label} wave '{key}' has {len(wweeks)} week value(s) but program declares {week_count} week(s)")
                    for j, val in enumerate(wweeks, 1):
                        if not isinstance(val, str) or not val.strip():
                            yield_error(path, line_no, f"{label} wave '{key}' week {j} must be a non-empty string")
                        elif val != val.strip():
                            yield_error(path, line_no, f"{label} wave '{key}' week {j} has leading or trailing spaces")

    week_rules = r.get("week_rules")
    if week_rules is not None and isinstance(week_rules, list):
        for i, rule in enumerate(week_rules, 1):
            if isinstance(rule, str) and rule != rule.strip():
                yield_error(path, line_no, f"{label} week_rules[{i}] has leading or trailing spaces")

    sessions = r.get("sessions")
    if not isinstance(sessions, list):
        return

    seen_session_names = {}
    for si, s in enumerate(sessions, 1):
        if not isinstance(s, dict):
            continue
        sname = s.get("name")
        if not isinstance(sname, str):
            continue
        skey = sname.strip().lower()
        if skey in seen_session_names:
            yield_error(path, line_no,
                        f"{label} session name '{sname}' repeats session "
                        f"{seen_session_names[skey]}")
        else:
            seen_session_names[skey] = si

        if "duration_min" in s:
            dm = s.get("duration_min")
            if not isinstance(dm, int) or isinstance(dm, bool):
                yield_error(path, line_no, f"{label} session {si} '{sname}' duration_min must be an integer")

        entries = s.get("entries")
        if not isinstance(entries, list):
            continue

        seen_refs = set()
        for pos, e in enumerate(entries, 1):
            if not isinstance(e, dict):
                continue
            where = f"{label} session {si} '{sname}' position {pos}"
            check_program_text(path, line_no, where, e)

            ref = e.get("ref")
            rid = e.get("id")
            wave = e.get("wave")

            if "rest" in e:
                rest = e.get("rest")
                if not isinstance(rest, str) or not rest.strip():
                    yield_error(path, line_no, f"{where}: rest must be a non-empty string")
                elif rest != rest.strip():
                    yield_error(path, line_no, f"{where}: rest has leading or trailing spaces")

            if wave is not None:
                if not isinstance(wave, str) or not wave.strip():
                    yield_error(path, line_no, f"{where}: wave must be a non-empty string")
                else:
                    if weeks is None or waves is None:
                        yield_error(path, line_no, f"{where}: wave '{wave}' requires program weeks and waves")
                    elif wave not in wave_map:
                        yield_error(path, line_no, f"{where}: wave '{wave}' is not defined in program waves")

            if ref == "exercise":
                if rid is not None:
                    yield_error(path, line_no, f"{where}: exercise entries must not have an id")
                ename = e.get("name")
                if not isinstance(ename, str) or not ename.strip():
                    yield_error(path, line_no, f"{where}: exercise entry requires a name")
                elif ename != ename.strip():
                    yield_error(path, line_no, f"{where}: exercise name has leading or trailing spaces")
                continue

            key = (ref, rid)
            if key in seen_refs and ref in ("complex", "conditioning") and isinstance(rid, int):
                yield_error(path, line_no,
                            f"{where}: repeats {ref} id {rid} in the same session")
            if ref in ("complex", "conditioning") and isinstance(rid, int):
                seen_refs.add(key)

            if ref == "complex":
                pool = ctx["complexes"]
            elif ref == "conditioning":
                pool = ctx["conditioning"]
            else:
                continue                    # schema enum already reported it

            if not isinstance(rid, int):
                continue

            rec = pool.get(rid)
            # A replaced program is frozen history: it may name complexes that
            # have since been replaced too.
            if rec is None and r.get("status") == "superseded":
                continue
            if rec is None:
                msg = f"{where}: {ref} id {rid} is not an approved record"
                if ref == "complex":
                    current = ctx["redirects"].get(str(rid))
                    if current is not None:
                        msg += f" (id {rid} was superseded; use {current})"
                    else:
                        old = ctx["other_complexes"].get(rid)
                        if old is not None:
                            msg += f" (that complex exists with status '{old.get('status')}')"
                yield_error(path, line_no, msg)
                continue

            home = rec.get("sport")
            also = rec.get("also_suits") or []
            if not also_suits_applies(home, also, sport):
                yield_error(path, line_no,
                            f"{where}: {ref} id {rid} is a {home} record and does not "
                            f"suit {sport}")


def check_program_duplicates(program_records):
    """Ids unique across the live file and both inboxes; names among live programs.

    A superseded program keeps its id forever, so ids are checked over every status.
    Names are only compared between non-rejected, non-superseded records: a retired
    program may legitimately share its name with the record that replaced it.
    """
    ids = {}
    names = {}
    for path, line_no, r in program_records:
        pid = r.get("id")
        if pid in ids:
            yield_error(path, line_no, f"duplicate program id {pid}, also at {ids[pid]}")
        else:
            ids[pid] = f"{path}:{line_no}"

        if r.get("status") in ("rejected", "superseded"):
            continue
        key = (r.get("sport"), str(r.get("name", "")).strip().lower())
        if key in names:
            yield_error(path, line_no,
                        f"duplicate program name '{r.get('name')}' also at {names[key]}")
        names[key] = f"{path}:{line_no}"


def check_day_workout_record(path, line_no, r, schema):
    check_schema_conformance(path, line_no, r, "day_workout", schema)
    if r.get("status") not in VALID_STATUSES:
        yield_error(path, line_no, f"status '{r.get('status')}' not in {sorted(VALID_STATUSES)}")
    name = str(r.get("name", "")).strip()
    if not name:
        yield_error(path, line_no, "name must be a non-empty string")
    sports = r.get("sports")
    if r.get("muscle_group") == "Court" and not isinstance(sports, list):
        yield_error(path, line_no, f"[{name}] 'Court' day workout must have a non-empty sports array")
    allowed_sports = set(sports) if isinstance(sports, list) else set()
    blocks = r.get("blocks")
    if not isinstance(blocks, list) or not blocks:
        yield_error(path, line_no, f"[{r.get('name')}] blocks must be a non-empty array")
        return
    for bi, b in enumerate(blocks, 1):
        if not isinstance(b, dict):
            yield_error(path, line_no, f"[{r.get('name')}] block {bi} must be an object")
            continue
        exs = b.get("exercises")
        if not isinstance(exs, list) or not exs:
            yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercises must be a non-empty array")
            continue
        for ei, e in enumerate(exs, 1):
            if not isinstance(e, dict):
                yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} must be an object")
                continue
            for field in ("name", "rx"):
                v = e.get(field)
                if not isinstance(v, str) or not v.strip():
                    yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} {field} must be non-empty")
                elif v != v.strip():
                    yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} {field} has leading or trailing spaces")
            for field in ("rest", "note"):
                v = e.get(field)
                if v is None:
                    continue
                if not isinstance(v, str) or not v.strip():
                    yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} {field} must be a non-empty string when present")
                elif v != v.strip():
                    yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} {field} has leading or trailing spaces")
            sport_notes = e.get("sport_notes")
            if sport_notes is not None:
                if not isinstance(sport_notes, dict):
                    yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} sport_notes must be an object")
                    continue
                for sport_key in sport_notes:
                    if sport_key not in allowed_sports:
                        yield_error(path, line_no, f"[{r.get('name')}] block {bi} exercise {ei} sport_notes key '{sport_key}' is not listed in sports {sorted(allowed_sports)}")


def check_care_card(path, line_no, card, card_schema, area_ids, approved_complexes, redirects, all_complexes):
    """Validate one Care card, including its links into the complex database.

    Array order is coaching order and is deliberately never checked for sorting.
    Complex links are allowed when the id is approved, or when it is superseded
    with a redirect; the redirect is reported as a warning with the current id.
    """
    check_schema_conformance(path, line_no, card, "care_card", card_schema)

    area_id = card.get("area_id")
    if area_id not in area_ids:
        yield_error(path, line_no, f"[{card.get('card_id')}] area_id '{area_id}' has no body area record")

    for section in ("stability", "strength"):
        items = card.get(section)
        if not isinstance(items, list) or not items:
            continue
        equipment = {i.get("equipment") for i in items if isinstance(i, dict)}
        # Mobility items may be bodyweight-only; stability and strength lists
        # must offer a route on the gym floor and one with no equipment.
        if not {"gym", "no_equip"} <= equipment:
            yield_error(path, line_no,
                        f"[{card.get('card_id')}] {section} needs at least one gym and one no_equip item")

    for section in ("mobility", "stability", "strength"):
        items = card.get(section)
        if not isinstance(items, list):
            continue
        for pos, item in enumerate(items, 1):
            if not isinstance(item, dict) or "complex_id" not in item:
                continue
            cid = item["complex_id"]
            label = f"[{card.get('card_id')}] {section}[{pos}] '{item.get('name')}'"
            where = f"{label} complex_id {cid}"
            if cid in approved_complexes:
                current = approved_complexes[cid]
            elif str(cid) in redirects:
                target = redirects[str(cid)]
                yield_warning(path, line_no,
                              f"{where} is superseded; current id is {target}")
                current = approved_complexes.get(target)
            else:
                old = all_complexes.get(cid)
                detail = f" (status '{old.get('status')}')" if old else ""
                yield_error(path, line_no, f"{where} is not an approved complex{detail}")
                continue
            if current is not None and item.get("name") != current.get("name"):
                yield_warning(path, line_no,
                              f"{label} name differs from complex '{current.get('name')}'")


def check_glossary(path):
    """Exercise how-to cues: a name, a short cue, and no term claimed twice."""
    if not path.exists():
        return
    try:
        entries = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        yield_error(str(path), 1, f"could not read glossary ({exc})")
        return
    if not isinstance(entries, list):
        yield_error(str(path), 1, "glossary must be an array")
        return
    seen = {}
    for pos, entry in enumerate(entries, 1):
        if not isinstance(entry, dict) or set(entry) - {"name", "aliases", "cue"}:
            yield_error(str(path), pos, "glossary entry takes only name, aliases and cue")
            continue
        name, cue, aliases = entry.get("name"), entry.get("cue"), entry.get("aliases", [])
        if not isinstance(name, str) or len(name.strip()) < 3:
            yield_error(str(path), pos, "glossary entry needs a name")
            continue
        if not isinstance(cue, str) or not 10 <= len(cue) <= 200:
            yield_error(str(path), pos, f"[{name}] cue must be 10 to 200 characters")
        if not isinstance(aliases, list) or not all(isinstance(a, str) and a.strip() for a in aliases):
            yield_error(str(path), pos, f"[{name}] aliases must be a list of names")
            continue
        for term in [name, *aliases]:
            key = " ".join(term.lower().replace("-", " ").split())
            if key in seen:
                yield_error(str(path), pos, f"[{name}] term '{term}' is already used by {seen[key]}")
            seen[key] = name


LIBRARY_GROUPS = {"Olympic variations", "Power", "Braking and landing", "Legs",
                  "Upper body", "Trunk and carries", "Protection"}
LIBRARY_MOVEMENTS = {"First step", "Side push-off", "Brake and cut", "Lunge and recover",
                     "Rotation", "Overhead hit or throw", "Arm slowing", "Jump",
                     "Landing", "Crouch", "Grip control"}
LIBRARY_LEVELS = {"Beginner", "Intermediate", "Advanced"}


def check_library(path):
    """Exercise library: fixed vocabularies, required text and unique names."""
    if not path.exists():
        return
    try:
        entries = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        yield_error(str(path), 1, f"could not read library ({exc})")
        return
    seen = set()
    for pos, e in enumerate(entries, 1):
        name = e.get("name", "")
        for key in ("name", "muscles", "how_to", "why"):
            if not str(e.get(key, "")).strip():
                yield_error(str(path), pos, f"[{name}] missing {key}")
        if name.lower() in seen:
            yield_error(str(path), pos, f"duplicate library name '{name}'")
        seen.add(name.lower())
        if e.get("group") not in LIBRARY_GROUPS:
            yield_error(str(path), pos, f"[{name}] unknown group '{e.get('group')}'")
        if e.get("level") not in LIBRARY_LEVELS:
            yield_error(str(path), pos, f"[{name}] unknown level '{e.get('level')}'")
        moves = e.get("movements") or []
        if not moves or set(moves) - LIBRARY_MOVEMENTS:
            yield_error(str(path), pos, f"[{name}] bad movements {moves}")
        if not e.get("equipment"):
            yield_error(str(path), pos, f"[{name}] missing equipment")


AUDIT_NOTE = re.compile(r"\|\||TAG CLEANUP|DATA FIX|FILTER \d|CLUNK-TEST|Supersedes id")


def check_published_why():
    """Audit history stays in the records; the app must never show it."""
    import build_bundle
    bundle = build_bundle.load_active()[0]
    for rec in bundle.get("complexes", []):
        why = (rec.get("manual") or {}).get("why", "")
        if AUDIT_NOTE.search(why):
            yield_error(str(ROOT / "data/why_display.json"), 1,
                        f"complex {rec.get('id')} would show an audit note; add its coaching reason here")


def check_care(area_schema, card_schema, ctx):
    """Validate the Care data directory: both schemas, file/record identity,
    uniqueness within each area, and complex links. Order is never sorted."""
    if not CARE_AREAS_FILE.exists() or not CARE_CARDS_DIR.is_dir():
        return

    areas = []
    for line_no, r in load_jsonl(CARE_AREAS_FILE):
        check_schema_conformance(CARE_AREAS_FILE, line_no, r, "body_area", area_schema)
        areas.append((line_no, r))

    area_ids = {}
    display_orders = {}
    area_names = {}
    for line_no, area in areas:
        aid = area.get("area_id")
        if aid in area_ids:
            yield_error(CARE_AREAS_FILE, line_no, f"duplicate care area_id '{aid}', also at {area_ids[aid]}")
        area_ids[aid] = line_no
        order = area.get("display_order")
        if order in display_orders:
            yield_error(CARE_AREAS_FILE, line_no,
                        f"duplicate care display_order {order}, also at {display_orders[order]}")
        display_orders[order] = line_no
        key = str(area.get("name", "")).strip().lower()
        if key in area_names:
            yield_error(CARE_AREAS_FILE, line_no,
                        f"duplicate care area name '{area.get('name')}', also at {area_names[key]}")
        area_names[key] = line_no

    check_glossary(CARE_DIR / "glossary.json")
    check_library(CARE_DIR / "library.json")
    check_published_why()

    card_paths = sorted(CARE_CARDS_DIR.glob("*.json"))
    file_by_area = {}
    for path in card_paths:
        stem = path.stem
        if stem not in area_ids:
            yield_error(str(path), 1, f"orphan care cards file '{path.name}' - no body area '{stem}'")
            continue
        if stem in file_by_area:
            yield_error(str(path), 1, f"duplicate care cards file for area '{stem}'")
            continue
        file_by_area[stem] = path

    for aid in area_ids:
        if aid not in file_by_area:
            yield_error(str(CARE_CARDS_DIR / f"{aid}.json"), 1,
                        f"missing care cards file for area '{aid}'")

    seen_card_ids = set()
    for aid, path in file_by_area.items():
        try:
            cards = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError) as exc:
            yield_error(str(path), 1, f"could not read care cards ({exc})")
            continue
        if not isinstance(cards, list):
            yield_error(str(path), 1, "care cards file must be an array")
            continue
        orders = {}
        for pos, card in enumerate(cards, 1):
            if not isinstance(card, dict):
                yield_error(str(path), pos, "care card must be an object")
                continue
            check_care_card(path, pos, card, card_schema, area_ids,
                            ctx["approved_complexes"], ctx["redirects"], ctx["all_complexes"])
            if card.get("area_id") != aid:
                yield_error(str(path), pos,
                            f"[{card.get('card_id')}] area_id '{card.get('area_id')}' does not match file '{aid}'")
            cid = card.get("card_id")
            if cid in seen_card_ids:
                yield_error(str(path), pos, f"duplicate care card_id '{cid}'")
            seen_card_ids.add(cid)
            order = card.get("display_order")
            if order in orders:
                yield_error(str(path), pos,
                            f"[{cid}] duplicate display_order {order}, also at card {orders[order]}")
            orders[order] = pos


def check_day_workout_duplicates(records):
    ids = {}
    names = {}
    for path, line_no, r in records:
        rid = r.get("id")
        if rid in ids:
            yield_error(path, line_no, f"duplicate day_workout id {rid}, also at {ids[rid]}")
        else:
            ids[rid] = f"{path}:{line_no}"
        if r.get("status") in ("rejected", "superseded"):
            continue
        key = str(r.get("name", "")).strip().lower()
        if key in names:
            yield_error(path, line_no, f"duplicate day_workout name '{r.get('name')}' also at {names[key]}")
        else:
            names[key] = f"{path}:{line_no}"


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
    global _REQUIRE_FRESH_BUNDLE
    _REQUIRE_FRESH_BUNDLE = "--require-fresh-bundle" in argv
    argv = [a for a in argv if a != "--require-fresh-bundle"]

    if argv:
        targets = [p for p in argv
                   if not is_conditioning_path(p) and not is_programs_path(p) and not is_day_workouts_path(p)]
        cond_only = [p for p in argv if is_conditioning_path(p)]
        programs_only = [p for p in argv if is_programs_path(p)]
        day_only = [p for p in argv if is_day_workouts_path(p)]
        if not targets and not cond_only and not programs_only and not day_only:
            targets = complex_paths + inbox_paths
    else:
        targets = [p for p in complex_paths + inbox_paths
                   if not is_conditioning_path(p) and not is_programs_path(p)]
        cond_only = []
        programs_only = []
        day_only = []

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

    # Programs have their own flat file and their own inbox, so they are checked as
    # records in their own right. Their ids form a third id space: they are never fed
    # through check_ids, which covers complexes and live conditioning only.
    prog_schema = load_schema("program")
    rejected_programs = (ROOT / "data/inbox/rejected" / PROGRAMS_INBOX).resolve()
    explicit_programs = [Path(p).resolve() for p in programs_only]
    if explicit_programs:
        program_scan_paths = explicit_programs
    elif not argv:
        program_scan_paths = [p for p in (
            PROGRAMS_FILE.resolve(),
            (ROOT / "data/inbox/proposed" / PROGRAMS_INBOX).resolve(),
            rejected_programs,
        ) if p.exists()]
    else:
        program_scan_paths = []

    program_records = []
    if program_scan_paths:
        ctx = program_context()
        for path in program_scan_paths:
            schema_only = path == rejected_programs
            for line_no, r in load_jsonl(path):
                check_program_record(path, line_no, r, prog_schema, ctx,
                                     schema_only=schema_only)
                program_records.append((str(path), line_no, r))
        check_program_duplicates(program_records)

    # Day workouts: single-day templates (separate record type, own schema/file).
    care_area_schema = load_schema("care/body_area")
    care_card_schema = load_schema("care/care_card")

    day_schema = load_schema("day_workout")
    explicit_day = [Path(p).resolve() for p in day_only]
    if explicit_day:
        day_scan_paths = explicit_day
    elif not argv:
        day_scan_paths = [p for p in (DAY_WORKOUTS_FILE.resolve(),) if p.exists()]
    else:
        day_scan_paths = []
    day_records = []
    for path in day_scan_paths:
        for line_no, r in load_jsonl(path):
            check_day_workout_record(path, line_no, r, day_schema)
            day_records.append((str(path), line_no, r))
    if day_records:
        check_day_workout_duplicates(day_records)

    if not argv:
        care_ctx = program_context()
        care_ctx["approved_complexes"] = care_ctx["complexes"]
        check_care(care_area_schema, care_card_schema, care_ctx)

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
        total = len(non_cond) + len(conditioning_records) + len(program_records) + len(day_records)
        print(f"OK - {total} record(s) validated, no issues.")
        if WARNINGS:
            print(f"\n{len(WARNINGS)} warning(s):\n")
            for w in WARNINGS:
                print(" ~", w)


if __name__ == "__main__":
    main()
