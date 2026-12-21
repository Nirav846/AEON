import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = ROOT / "scripts"
sys.path.insert(0, str(SCRIPTS))
import validate  # noqa: E402


def base_record():
    return {
        "id": 99,
        "name": "Fixture Program",
        "sport": "Cricket",
        "role": "All",
        "goals": ["strength"],
        "summary": "Fixture summary long enough for schema.",
        "progression": "Progress weekly.",
        "weeks": [
            {"week": 1, "label": "Build"},
            {"week": 2, "label": "Deload"},
        ],
        "waves": [
            {"key": "trap_dl", "weeks": ["4 x 5 @ RPE 7", "3 x 3 @ RPE 6"]},
        ],
        "week_rules": ["Use RPE to cap load.", "Stop one rep before failure."],
        "sessions": [
            {
                "name": "Day 1",
                "focus": "Lower",
                "duration_min": 45,
                "entries": [
                    {"ref": "exercise", "name": "Trap Bar Deadlift", "rx": "4 x 5 @ RPE 7", "section": "Strength", "wave": "trap_dl", "rest": "2-3 min", "note": "Brace hard"},
                    {"ref": "complex", "id": 1, "rx": "3 x 5", "section": "Power"},
                ],
            }
        ],
        "status": "approved",
    }


def ctx():
    return {
        "complexes": {1: {"id": 1, "sport": "Cricket", "status": "approved", "name": "C1", "also_suits": []}},
        "conditioning": {1: {"id": 1, "sport": "Cricket", "status": "approved", "name": "Cond", "also_suits": []}},
        "other_complexes": {1: {"id": 1, "sport": "Cricket", "status": "approved", "name": "C1"}},
        "redirects": {},
        "roles": {"Cricket": {"All", "Batsman", "Pacer", "Spinner", "WK"}},
    }


class ProgramV2ValidationTests(unittest.TestCase):
    def setUp(self):
        validate.ERRORS = []
        validate.WARNINGS = []
        self.schema = validate.load_schema("program")

    def run_record(self, rec):
        validate.check_program_record("data/programs.jsonl", 1, rec, self.schema, ctx())
        return list(validate.ERRORS)

    def test_valid_v2_fixture_passes(self):
        errs = self.run_record(base_record())
        self.assertEqual([], errs)

    def test_missing_wave_definition_rejected(self):
        rec = base_record()
        rec["sessions"][0]["entries"][0]["wave"] = "missing"
        errs = self.run_record(rec)
        self.assertTrue(any("not defined" in e for e in errs), errs)

    def test_wrong_wave_length_rejected(self):
        rec = base_record()
        rec["waves"][0]["weeks"] = ["4 x 5 @ RPE 7"]
        errs = self.run_record(rec)
        self.assertTrue(any("week value" in e or "declares" in e for e in errs), errs)

    def test_unknown_section_rejected(self):
        rec = base_record()
        rec["sessions"][0]["entries"][0]["section"] = "Mobility"
        errs = self.run_record(rec)
        self.assertTrue(any("section" in e.lower() for e in errs), errs)

    def test_exercise_with_id_rejected(self):
        rec = base_record()
        rec["sessions"][0]["entries"][0]["id"] = 99
        errs = self.run_record(rec)
        self.assertTrue(any("must not have an id" in e for e in errs), errs)

    def test_wave_without_weeks_rejected(self):
        rec = base_record()
        del rec["weeks"]
        errs = self.run_record(rec)
        self.assertTrue(any("requires weeks" in e.lower() or "weeks" in e.lower() for e in errs), errs)

    def test_existing_style_record_still_valid(self):
        rec = {
            "id": 1,
            "name": "Old Program",
            "sport": "Cricket",
            "role": "All",
            "goals": ["strength"],
            "summary": "Existing style summary long enough.",
            "sessions": [
                {"name": "Day 1", "focus": "Base", "entries": [
                    {"ref": "complex", "id": 1, "rx": "3 x 5"},
                    {"ref": "conditioning", "id": 1, "rx": "10 min"},
                ]}
            ],
            "status": "approved",
        }
        errs = self.run_record(rec)
        self.assertEqual([], errs)


if __name__ == "__main__":
    unittest.main()
