import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = ROOT / "scripts"


def write_jsonl(path, records):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("".join(json.dumps(r, ensure_ascii=False) + "\n" for r in records), encoding="utf-8", newline="\n")


class PromoteProgramSupersedeTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="aeon-promote-test-")
        self.root = Path(self.tmp.name)
        (self.root / "scripts").mkdir(parents=True)
        for name in ["promote.py", "validate.py", "build_bundle.py"]:
            shutil.copy2(SCRIPTS / name, self.root / "scripts" / name)
        shutil.copytree(ROOT / "schema", self.root / "schema")
        (self.root / "data" / "inbox" / "proposed").mkdir(parents=True)
        (self.root / "data" / "inbox" / "rejected").mkdir(parents=True)
        (self.root / "data" / "complexes").mkdir(parents=True)
        shutil.copy2(ROOT / "data" / "conditioning.jsonl", self.root / "data" / "conditioning.jsonl")
        write_jsonl(self.root / "data" / "inbox" / "proposed" / "conditioning.jsonl", [])
        write_jsonl(self.root / "data" / "inbox" / "rejected" / "conditioning.jsonl", [])
        write_jsonl(self.root / "data" / "complexes" / "cricket.jsonl", [{
            "id": 1, "name": "C1", "sport": "Cricket", "role": "All", "category": "Speed",
            "pattern": "p", "pattern_id": 1, "focus": "f", "execution": "e", "swap": "s",
            "equipment": ["Bodyweight"], "status": "approved"
        }])
        write_jsonl(self.root / "data" / "programs.jsonl", [])
        write_jsonl(self.root / "data" / "inbox" / "proposed" / "programs.jsonl", [])

        if str(SCRIPTS) not in sys.path:
            sys.path.insert(0, str(SCRIPTS))
        import promote  # noqa: E402
        self.promote = promote
        self._old = {
            "ROOT": promote.ROOT,
            "PROGRAMS_FILE": promote.PROGRAMS_FILE,
            "PROGRAMS_INBOX": promote.PROGRAMS_INBOX,
            "INBOX_DIR": promote.INBOX_DIR,
        }
        promote.ROOT = self.root
        promote.PROGRAMS_FILE = self.root / "data" / "programs.jsonl"
        promote.PROGRAMS_INBOX = self.root / "data" / "inbox" / "proposed" / "programs.jsonl"
        promote.INBOX_DIR = self.root / "data" / "inbox" / "proposed"

    def tearDown(self):
        for k, v in self._old.items():
            setattr(self.promote, k, v)
        self.tmp.cleanup()

    def _live_program(self, pid=10, name="Prog A", status="approved"):
        return {
            "id": pid,
            "name": name,
            "sport": "Cricket",
            "role": "All",
            "goals": ["strength"],
            "summary": "A simple approved program used for promotion tests.",
            "progression": "Add load gradually.",
            "sessions": [{
                "name": "Day 1",
                "focus": "Build base",
                "entries": [
                    {"ref": "complex", "id": 1, "rx": "3 x 5"},
                    {"ref": "conditioning", "id": 1, "rx": "10 min easy", "note": "easy"}
                ]
            }],
            "status": status,
        }

    def _inbox_program(self, name="Prog A", ref_id=1):
        return {
            "id": 999,
            "name": name,
            "sport": "Cricket",
            "role": "All",
            "goals": ["strength"],
            "summary": "Replacement program with the same name for supersede tests.",
            "progression": "Add load gradually.",
            "sessions": [{
                "name": "Day 1",
                "focus": "Build base",
                "entries": [
                    {"ref": "complex", "id": ref_id, "rx": "3 x 5"},
                    {"ref": "conditioning", "id": 1, "rx": "10 min easy", "note": "easy"}
                ]
            }],
            "status": "approved",
        }

    def test_same_name_supersede_end_state_validates(self):
        write_jsonl(self.promote.PROGRAMS_FILE, [self._live_program(pid=10, name="Prog A")])
        inbox = [self._inbox_program(name="Prog A", ref_id=1)]
        write_jsonl(self.promote.PROGRAMS_INBOX, inbox)
        rc, out = self.promote.validate_program_supersede_end_state(inbox, inbox, supersede_id=10, next_id=11)
        self.assertEqual(rc, 0, out)

    def test_duplicate_name_without_supersede_fails_validation(self):
        write_jsonl(self.promote.PROGRAMS_FILE, [self._live_program(pid=10, name="Prog A")])
        write_jsonl(self.promote.PROGRAMS_INBOX, [self._inbox_program(name="Prog A", ref_id=1)])
        proc = subprocess.run(
            [sys.executable, str(self.root / "scripts" / "validate.py"), "--require-jsonschema"],
            cwd=self.root, capture_output=True, text=True)
        self.assertNotEqual(proc.returncode, 0)
        self.assertIn("duplicate program name", (proc.stdout or "") + (proc.stderr or ""))

    def test_bad_reference_blocks_supersede_write(self):
        write_jsonl(self.promote.PROGRAMS_FILE, [self._live_program(pid=10, name="Prog A")])
        bad = [self._inbox_program(name="Prog A", ref_id=9999)]
        write_jsonl(self.promote.PROGRAMS_INBOX, bad)
        rc, out = self.promote.validate_program_supersede_end_state(bad, bad, supersede_id=10, next_id=11)
        self.assertNotEqual(rc, 0)
        combined = (out or "").lower()
        self.assertTrue(("not an approved record" in combined) or ("resolve" in combined) or ("bad ref" in combined), out)


if __name__ == "__main__":
    unittest.main()
