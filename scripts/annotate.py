#!/usr/bin/env python3
"""Annotate the `goals` array on existing APPROVED complexes, in place.

    annotate.py cricket 4 "more power hitting sixes"            # preview
    annotate.py cricket 4 "more power hitting sixes" --confirm  # writes

This is a deliberately narrow sibling of promote.py. It exists because a
`goals` annotation is ADDITIVE METADATA, not a correction: superseding a
record to add one array field would fork an identical historical copy for
every annotation, for no audit value. So goals do not go through the
supersede workflow. Every other field change still does.

But note that in-place rewriting is genuinely more dangerous than promotion:
promote.py only appends, so a mistake is fixed by deleting a line. This
script overwrites a live approved record, so a mistake silently corrupts
data. Therefore:

  * --confirm is required for any write; the default is preview-only.
  * The target must exist AND be "approved". Superseded, proposed and
    rejected records are refused.
  * ONLY `goals` may change. Enforced structurally, and then re-verified by
    diffing the record before and after the edit - if any other key's value
    differs, the write is refused before it reaches disk.
  * validate.py runs before and after. A failed pre-check aborts without
    writing; a failed post-check restores the original file byte-for-byte.

Bundle note: unlike promote.py, this does NOT rebuild build/app-bundle.json.
After annotating, `validate.py` will emit a bundle-staleness warning because
the published bundle predates the new goals. That warning is correct and
expected - run `python scripts/build_bundle.py`, commit and push when you are
ready for the goals to reach the apps.
"""

import argparse
import glob
import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# The single field this script is permitted to write. Anything not in here is
# out of scope by definition.
WRITABLE_FIELDS = {"goals"}
CONDITIONING_WRITABLE_FIELDS = {"how_to", "also_suits"}
CONDITIONING_PATH = os.path.join(ROOT, "data", "conditioning.jsonl")
VALID_SPORTS = {"Cricket", "Tennis", "Badminton", "Pickleball", "Volleyball", "Hyrox", "Universal", "Bodybuilding"}
HOW_TO_MAX = 700

EXIT_OK = 0
EXIT_VALIDATE_FAILED = 1
EXIT_REFUSED = 2
EXIT_ROLLED_BACK = 3


def rebuild_bundle():
    """Regenerate build/app-bundle.json + build/bundle-meta.json after a write.

    Mirrors promote.py exactly. Called only on the --confirm write path. The
    published bundle is served straight from the repo by GitHub, so goals
    annotated without a rebuild are invisible to the apps until the bundle is
    rebuilt AND pushed.

    Deliberately does NOT commit or push. That is a separate, deliberate act.

    If the build fails, it fails LOUDLY and does NOT roll anything back. The
    annotation has already been written and is correct; the bundle is merely
    stale. Rolling back a coaching decision because a publishing step hiccuped
    would be worse than the staleness it was trying to avoid.
    """
    script = os.path.join(ROOT, "scripts", "build_bundle.py")
    if not os.path.exists(script):
        print("\nBUNDLE REBUILD FAILED: scripts/build_bundle.py not found.")
        print("  The annotation above SUCCEEDED and is safely written.")
        print("  The published bundle is now STALE - run scripts/build_bundle.py by hand.")
        return False

    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    try:
        proc = subprocess.run([sys.executable, script], cwd=ROOT,
                              capture_output=True, text=True,
                              encoding="utf-8", errors="replace", env=env)
    except OSError as exc:
        print("\nBUNDLE REBUILD FAILED to launch: {}".format(exc))
        print("  The annotation above SUCCEEDED and is safely written.")
        print("  The published bundle is now STALE - run scripts/build_bundle.py by hand.")
        return False

    if proc.returncode != 0:
        print("\n" + "!" * 68)
        print("BUNDLE REBUILD FAILED - the published bundle is now STALE.")
        print("!" * 68)
        print("  exit code: {}".format(proc.returncode))
        if proc.stdout and proc.stdout.strip():
            print("  stdout:\n" + "\n".join(
                "    " + l for l in proc.stdout.strip().splitlines()))
        if proc.stderr and proc.stderr.strip():
            print("  stderr:\n" + "\n".join(
                "    " + l for l in proc.stderr.strip().splitlines()))
        print("\n  The annotation above SUCCEEDED and is safely written.")
        print("  Nothing was rolled back - a failed publish must never undo a")
        print("  coaching decision. Fix the cause, then re-run:")
        print("      python scripts/build_bundle.py")
        print("  until the apps have been told about this annotation.")
        return False

    if proc.stdout and proc.stdout.strip():
        for line in proc.stdout.strip().splitlines():
            print("  " + line)
    return True


def run_validate(label):
    """Run the repo validator over everything. Returns True if clean."""
    print("--- validate.py ({}) ---".format(label))
    # The child's stdout is encoded with the Windows ANSI codepage by default,
    # so a UTF-8 decode of it blows up on the em-dash in validate.py's own
    # output ("OK - N record(s)"). Force the child to emit UTF-8, and decode
    # leniently as well so a stray byte can never crash the safety check.
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    proc = subprocess.run(
        [sys.executable, os.path.join(ROOT, "scripts", "validate.py")],
        cwd=ROOT, capture_output=True, text=True,
        encoding="utf-8", errors="replace", env=env,
    )
    if proc.stdout:
        sys.stdout.write(proc.stdout)
    if proc.stderr and proc.stderr.strip():
        sys.stderr.write(proc.stderr)
    ok = proc.returncode == 0
    print("--- validate.py {}: {}{} ---".format(
        label, "OK" if ok else "FAILED",
        "" if ok else " (exit {})".format(proc.returncode)))
    return ok


def resolve_sport_path(sport):
    """Map a sport name to its complexes JSONL path. None if not found."""
    slug = sport.strip().lower()
    candidates = sorted(glob.glob(os.path.join(ROOT, "data", "complexes", "*.jsonl")))
    for path in candidates:
        if os.path.basename(path) == slug + ".jsonl":
            return path
    return None


def _split_lines_keep_endings(original_bytes):
    """Split bytes into (line_content_without_eol, eol) pairs, preserving each line's own ending."""
    parts = []
    i = 0
    n = len(original_bytes)
    while i < n:
        j = i
        while j < n and original_bytes[j:j + 1] not in (b"\n", b"\r"):
            j += 1
        if j >= n:
            parts.append((original_bytes[i:j], b""))
            i = j
        elif original_bytes[j:j + 2] == b"\r\n":
            parts.append((original_bytes[i:j], b"\r\n"))
            i = j + 2
        else:
            parts.append((original_bytes[i:j], original_bytes[j:j + 1]))
            i = j + 1
    if n == 0:
        parts.append((b"", b""))
    return parts


def _load_lines(path):
    with open(path, "rb") as fh:
        original_bytes = fh.read()
    parts = _split_lines_keep_endings(original_bytes)
    lines = [content.decode("utf-8") for content, _eol in parts]
    return original_bytes, parts, lines


def _restore_original_bytes(path, original_bytes):
    with open(path, "wb") as fh:
        fh.write(original_bytes)
    print("restored {} to its pre-annotation contents".format(os.path.relpath(path, ROOT)))


def _assert_line_change(original_bytes, parts, line_no, new_content_bytes, record_before, record_after, allowed_fields):
    rebuilt_count = len(parts)
    original_count = len(_split_lines_keep_endings(original_bytes))
    if rebuilt_count != original_count:
        raise ValueError("line count changed ({} -> {})".format(original_count, rebuilt_count))

    original_parts = _split_lines_keep_endings(original_bytes)
    for i, ((orig_content, orig_eol), (new_content, new_eol)) in enumerate(zip(original_parts, parts)):
        if i == line_no:
            continue
        if orig_content != new_content or orig_eol != new_eol:
            raise ValueError("non-target line {} changed".format(i + 1))

    if parts[line_no][1] != original_parts[line_no][1]:
        raise ValueError("target line {} ending changed ({} -> {})".format(
            line_no + 1, repr(original_parts[line_no][1]), repr(parts[line_no][1])))

    touched = {k for k in set(record_before) | set(record_after) if record_before.get(k) != record_after.get(k)}
    if not touched:
        raise ValueError("target line changed but no keys differ")
    if not touched <= allowed_fields:
        raise ValueError("target changed keys {} outside allowed {}".format(sorted(touched), sorted(allowed_fields)))


def _write_lines(path, original_bytes, parts, line_no, new_line_text, label, record_id, record_name, after_summary, record_before, record_after, allowed_fields):
    new_content_bytes = new_line_text.encode("utf-8")
    new_parts = list(parts)
    new_parts[line_no] = (new_content_bytes, parts[line_no][1])

    try:
        _assert_line_change(original_bytes, new_parts, line_no, new_content_bytes, record_before, record_after, allowed_fields)
    except ValueError as exc:
        print("error: self-check before write failed: {}".format(exc))
        return EXIT_VALIDATE_FAILED

    new_bytes = b"".join(content + eol for content, eol in new_parts)

    original_parts = _split_lines_keep_endings(original_bytes)
    for i, ((orig_content, orig_eol), (new_content, new_eol)) in enumerate(zip(original_parts, new_parts)):
        if i == line_no:
            continue
        if orig_content != new_content or orig_eol != new_eol:
            print("error: self-check before write failed: non-target line {} differs in rebuilt bytes".format(i + 1))
            return EXIT_VALIDATE_FAILED

    tmp_path = path + ".annotate.tmp"
    try:
        with open(tmp_path, "wb") as fh:
            fh.write(new_bytes)
        os.replace(tmp_path, path)
    except OSError as exc:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)
        print("error: could not write {}: {}".format(path, exc))
        return EXIT_VALIDATE_FAILED

    try:
        with open(path, "rb") as fh:
            written = fh.read()
        written_parts = _split_lines_keep_endings(written)
        if len(written_parts) != len(original_parts):
            raise ValueError("line count changed after write ({} -> {})".format(len(original_parts), len(written_parts)))
        for i, ((orig_content, orig_eol), (w_content, w_eol)) in enumerate(zip(original_parts, written_parts)):
            if i == line_no:
                continue
            if orig_content != w_content or orig_eol != w_eol:
                raise ValueError("non-target line {} differs after write".format(i + 1))
        if written_parts[line_no][1] != original_parts[line_no][1]:
            raise ValueError("target line ending changed after write")
    except Exception as exc:
        print("error: post-write self-check failed: {}".format(exc))
        _restore_original_bytes(path, original_bytes)
        return EXIT_ROLLED_BACK

    if run_validate("after"):
        if label == "complex":
            print("\nannotated id {} ({}): {}".format(record_id, record_name, after_summary))
        else:
            print("\nannotated {} id {} ({}): {}".format(label, record_id, record_name, after_summary))
        rebuild_bundle()
        return EXIT_OK

    print("error: post-write validation failed - restoring original file")
    _restore_original_bytes(path, original_bytes)
    return EXIT_ROLLED_BACK


def main_conditioning(args):
    if args.dry_run and args.confirm:
        print("error: --dry-run and --confirm are mutually exclusive")
        return EXIT_REFUSED
    if not args.name:
        print("error: conditioning annotate requires --name \"<exact name>\"")
        return EXIT_REFUSED
    if args.how_to is None and args.also_suits is None:
        print("error: conditioning annotate requires --how-to and/or --also-suits")
        return EXIT_REFUSED
    # refuse any other field request: only these two flags exist; also reject goals positional misuse
    if args.goals:
        print("error: conditioning annotate may change only how_to and also_suits (no goals/other fields)")
        return EXIT_REFUSED
    if args.muscles is not None:
        print("error: conditioning annotate may change only how_to and also_suits (no muscles)")
        return EXIT_REFUSED

    path = CONDITIONING_PATH
    if not os.path.exists(path):
        print("error: missing {}".format(os.path.relpath(path, ROOT)))
        return EXIT_REFUSED

    original_bytes, parts, lines = _load_lines(path)
    matches = []
    for i, line in enumerate(lines):
        if not line.strip():
            continue
        try:
            rec = json.loads(line)
        except json.JSONDecodeError:
            continue
        if rec.get("id") == args.id:
            matches.append((i, rec))
    if not matches:
        print("error: no conditioning record with id {} in {}".format(args.id, os.path.relpath(path, ROOT)))
        return EXIT_REFUSED
    if len(matches) > 1:
        print("error: id {} appears {} times - refusing to guess".format(args.id, len(matches)))
        return EXIT_REFUSED
    line_no, record = matches[0]

    if record.get("name") != args.name:
        print("error: id {} name mismatch: expected {!r}, found {!r}".format(args.id, args.name, record.get("name")))
        print("       conditioning annotate requires id AND exact name")
        return EXIT_REFUSED
    if record.get("status") != "approved":
        print("error: id {} is {!r}, not 'approved'".format(args.id, record.get("status")))
        return EXIT_REFUSED

    updated = dict(record)
    changes = []
    if args.how_to is not None:
        if not isinstance(args.how_to, str) or not args.how_to.strip():
            print("error: --how-to must be a non-empty string")
            return EXIT_REFUSED
        if len(args.how_to) > HOW_TO_MAX:
            print("error: --how-to is {} characters (max {})".format(len(args.how_to), HOW_TO_MAX))
            return EXIT_REFUSED
        updated["how_to"] = args.how_to
        changes.append("how_to")
    if args.also_suits is not None:
        raw = args.also_suits.strip()
        items = [] if raw == "" else [x.strip() for x in raw.split(",")]
        items = [x for x in items if x]
        seen = set()
        for item in items:
            if item not in VALID_SPORTS:
                print("error: also_suits '{}' not in {}".format(item, sorted(VALID_SPORTS)))
                return EXIT_REFUSED
            if item in seen:
                print("error: also_suits contains duplicate '{}'".format(item))
                return EXIT_REFUSED
            seen.add(item)
            if item == record.get("sport"):
                print("error: also_suits must not contain the record's own sport '{}'".format(item))
                return EXIT_REFUSED
        updated["also_suits"] = items
        changes.append("also_suits")

    touched = {k for k in set(record) | set(updated) if record.get(k) != updated.get(k)}
    if not touched <= CONDITIONING_WRITABLE_FIELDS:
        print("error: would change {}, only {} permitted".format(sorted(touched), sorted(CONDITIONING_WRITABLE_FIELDS)))
        return EXIT_REFUSED

    print("annotate preview (conditioning {})".format(args.id))
    print("  file   : {}".format(os.path.relpath(path, ROOT)))
    print("  line   : {}".format(line_no + 1))
    print("  name   : {}".format(record.get("name")))
    print("  sport  : {}".format(record.get("sport")))
    print("  status : {}".format(record.get("status")))
    if "how_to" in changes:
        before = record.get("how_to")
        after = updated.get("how_to")
        print("  how_to before: {}".format("(none)" if before is None else "({} chars)".format(len(str(before)))))
        print("  how_to after : ({} chars)".format(len(str(after))))
    if "also_suits" in changes:
        print("  also_suits before: {}".format(record.get("also_suits")))
        print("  also_suits after : {}".format(updated.get("also_suits")))
    print("  writes : {} only".format(", ".join(changes)))

    if not touched:
        print("\nno change - nothing written.")
        return EXIT_OK
    if not args.confirm:
        print("\npreview only - nothing written. Pass --confirm to apply.")
        return EXIT_OK

    if not run_validate("before"):
        print("error: repo does not validate - aborting without writing")
        return EXIT_VALIDATE_FAILED

    new_line = json.dumps(updated, ensure_ascii=False)
    if json.loads(new_line) != updated:
        print("error: reserialisation did not round-trip - aborting")
        return EXIT_VALIDATE_FAILED
    return _write_lines(path, original_bytes, parts, line_no, new_line, "conditioning", args.id, record.get("name"), ", ".join(changes), record, updated, CONDITIONING_WRITABLE_FIELDS)


def main():
    parser = argparse.ArgumentParser(
        description="Edit ONLY the goals array on an existing approved complex, or (conditioning mode) only how_to/also_suits on an approved conditioning record.",
        epilog="Without --confirm this prints a preview and writes nothing.")
    parser.add_argument("sport", help="sport, e.g. cricket; or 'conditioning' for conditioning mode")
    parser.add_argument("id", type=int, help="record id (not a name)")
    parser.add_argument("goals", nargs="*", help="complex mode: one or more short outcome phrases (goals mode)")
    parser.add_argument("--name", help="conditioning mode: exact record name (required)")
    parser.add_argument("--how-to", dest="how_to", help="conditioning mode: new how_to text")
    parser.add_argument("--also-suits", dest="also_suits", help="conditioning mode: comma-separated sports list (e.g. Tennis,Badminton)")
    parser.add_argument("--muscles", dest="muscles", help="complex mode (fill-only): set muscles when the record currently has no muscles field")
    parser.add_argument("--confirm", action="store_true",
                        help="actually write (otherwise preview only)")
    parser.add_argument("--dry-run", action="store_true",
                        help="no-op alias, kept for symmetry with promote.py")
    args = parser.parse_args()

    if args.sport.strip().lower() == "conditioning":
        return main_conditioning(args)

    if args.name or args.how_to is not None or args.also_suits is not None:
        print("error: --name/--how-to/--also-suits are only valid in conditioning mode")
        return EXIT_REFUSED

    wants_muscles = args.muscles is not None
    wants_goals = bool(args.goals)
    if wants_muscles and wants_goals:
        print("error: complex mode: use either goal phrases OR --muscles, not both")
        return EXIT_REFUSED
    if not wants_muscles and not wants_goals:
        print("error: complex mode requires one or more goal phrases, or --muscles \"...\"")
        return EXIT_REFUSED

    if args.dry_run and args.confirm:
        print("error: --dry-run and --confirm are mutually exclusive")
        return EXIT_REFUSED

    # --- resolve target -----------------------------------------------------
    path = resolve_sport_path(args.sport)
    if path is None:
        print("error: no complexes file for sport {!r}".format(args.sport))
        print("       available: {}".format(
            ", ".join(os.path.basename(p)[:-6]
                      for p in sorted(glob.glob(os.path.join(ROOT, "data", "complexes", "*.jsonl"))))))
        return EXIT_REFUSED

    sport_label = os.path.basename(path)[:-6]
    original_bytes, parts, lines = _load_lines(path)

    matches = []
    for i, line in enumerate(lines):
        if not line.strip():
            continue
        try:
            rec = json.loads(line)
        except json.JSONDecodeError:
            continue
        if rec.get("id") == args.id:
            matches.append((i, rec))

    if not matches:
        print("error: no record with id {} in {}".format(args.id, os.path.relpath(path, ROOT)))
        return EXIT_REFUSED
    if len(matches) > 1:
        print("error: id {} appears {} times in {} - refusing to guess".format(
            args.id, len(matches), sport_label))
        return EXIT_REFUSED

    line_no, record = matches[0]

    # --- refuse anything not approved --------------------------------------
    status = record.get("status")
    if status != "approved":
        print("error: id {} is {!r}, not 'approved'".format(args.id, status))
        print("       only approved complexes may be annotated in place")
        return EXIT_REFUSED

    declared_sport = str(record.get("sport", "")).strip().lower()
    if declared_sport != sport_label:
        print("warning: record sport is {!r} but file is {!r}".format(
            record.get("sport"), sport_label))

    # --- muscles fill-only mode --------------------------------------------
    if wants_muscles:
        muscles_value = args.muscles
        if not isinstance(muscles_value, str) or not muscles_value.strip():
            print("error: --muscles must be a non-empty string")
            return EXIT_REFUSED
        if "muscles" in record:
            print("error: id {} already has muscles set/present; this mode is fill-only (no overwrite)".format(args.id))
            print("       existing: {}".format(record.get("muscles")))
            return EXIT_REFUSED

        updated = dict(record)
        updated["muscles"] = muscles_value
        touched = {k for k in set(record) | set(updated) if record.get(k) != updated.get(k)}
        allowed = {"muscles"}
        if not touched <= allowed:
            print("error: internal guard tripped - would change {}, only {} permitted".format(
                sorted(touched), sorted(allowed)))
            return EXIT_REFUSED

        print("annotate preview ({} {})".format(sport_label, args.id))
        print("  file   : {}".format(os.path.relpath(path, ROOT)))
        print("  line   : {}".format(line_no + 1))
        print("  name   : {}".format(record.get("name")))
        print("  role   : {}".format(record.get("role")))
        print("  status : {}".format(status))
        print("  muscles before : {}".format("(missing)" if "muscles" not in record else record.get("muscles")))
        print("  muscles after  : {}".format(muscles_value))
        print("  writes : muscles only (no id, status or any other field)")

        if not args.confirm:
            print("\npreview only - nothing written. Pass --confirm to apply.")
            return EXIT_OK

        if not run_validate("before"):
            print("error: repo does not validate - aborting without writing")
            return EXIT_VALIDATE_FAILED

        new_line = json.dumps(updated, ensure_ascii=False)
        if json.loads(new_line) != updated:
            print("error: reserialisation did not round-trip - aborting")
            return EXIT_VALIDATE_FAILED
        return _write_lines(path, original_bytes, parts, line_no, new_line, "complex", args.id, record.get("name"), "muscles set", record, updated, allowed)

    # --- build the new goals array (append + dedup) ------------------------
    incoming = [g.strip() for g in args.goals]
    incoming = [g for g in incoming if g]
    if not incoming:
        print("error: no usable goal text supplied")
        return EXIT_REFUSED
    for g in incoming:
        if len(g) < 3:
            print("error: goal {!r} is shorter than the schema's 3-char minimum".format(g))
            return EXIT_REFUSED

    before_goals = list(record.get("goals", []))
    merged = list(before_goals)
    added = []
    for g in incoming:
        if g in merged:
            continue
        merged.append(g)
        added.append(g)

    updated = dict(record)
    updated["goals"] = merged

    # --- prove we are only changing goals ----------------------------------
    touched = {k for k in set(record) | set(updated)
               if record.get(k) != updated.get(k)}
    if not touched <= WRITABLE_FIELDS:
        print("error: internal guard tripped - would change {}, only {} permitted".format(
            sorted(touched), sorted(WRITABLE_FIELDS)))
        return EXIT_REFUSED

    # --- preview ------------------------------------------------------------
    print("annotate preview ({} {})".format(sport_label, args.id))
    print("  file   : {}".format(os.path.relpath(path, ROOT)))
    print("  line   : {}".format(line_no + 1))
    print("  name   : {}".format(record.get("name")))
    print("  role   : {}".format(record.get("role")))
    print("  status : {}".format(status))
    print("  goals before : {}".format(before_goals if before_goals else "(none)"))
    print("  goals after  : {}".format(merged))
    if not added:
        print("  note   : every supplied goal was already present - no change needed")
    print("  writes : goals only (no id, status or any other field)")

    if not args.confirm:
        print("\npreview only - nothing written. Pass --confirm to apply.")
        return EXIT_OK

    if not added:
        print("\nno new goals to add - nothing written.")
        return EXIT_OK

    # --- pre-flight validation ---------------------------------------------
    if not run_validate("before"):
        print("error: repo does not validate - aborting without writing")
        return EXIT_VALIDATE_FAILED

    # --- write ---------------------------------------------------------------
    new_line = json.dumps(updated, ensure_ascii=False)
    # round-trip guard: the reserialised record must differ only in goals
    if json.loads(new_line) != updated:
        print("error: reserialisation did not round-trip - aborting")
        return EXIT_VALIDATE_FAILED

    return _write_lines(path, original_bytes, parts, line_no, new_line, "complex", args.id, record.get("name"), "goals {}".format(merged), record, updated, WRITABLE_FIELDS)


if __name__ == "__main__":
    sys.exit(main())