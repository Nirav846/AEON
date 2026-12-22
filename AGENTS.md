# AEON — Agent Instructions

You are working on AEON, a sport-specific S&C complex database for a freelance
strength and conditioning coach. This file is your constitution. Read it in
full before touching any data file. It is short on purpose — re-read it every
session instead of trying to remember it.

## Reporting invariant — verify before you report

**Never report a write, a count, or a tally as complete unless it is read
from this turn's actual tool output or from re-reading the file on disk. A
plan to run a command is not a report of having run it. If a batch spans
multiple turns or tool calls, re-verify from disk before the final summary
rather than carrying forward an earlier intended total.**

This is a process-wide invariant, not a rule about any script: it covers
promotions, annotations, index and bundle rebuilds, validator counts, and
every progress table you put in front of the coach. It exists because a
preview-mode invocation is indistinguishable from a write in a draft report —
on 2026-10-06 three batches were reported as complete when two had only been
previewed and one had never been run at all.

## What you are building

A JSONL database of training "complexes" (paired movements, e.g. a brace +
an explosive expression) across seven sports: Cricket, Tennis, Badminton,
Pickleball, Volleyball, Hyrox, Bodybuilding. More sports will be added later using the same shape.

A **pattern** is the sport-neutral biomechanical idea (e.g. "low-stance
isometric to contralateral sling drive"). A **complex** is one sport/role/
equipment-specific implementation of a pattern. Many complexes can share one
pattern_id. Before inventing a new complex, check `build/index.jsonl` for an
existing pattern that already fits — reuse it rather than duplicating.

## Where things live

- `data/complexes/<sport>.jsonl` — the live, approved database. One file per
  sport. Never write here directly — see workflow below.
- `data/concepts.jsonl` — non-complex coaching concepts (readiness testing,
  periodization methods, conditioning protocols). Same append rules apply.
- `data/inbox/proposed/<sport>.jsonl` — where ALL new ideas land first, one
  file per sport, same lowercase convention as `data/complexes/`. These are
  the only files you write to when generating new material. Pick the file by
  the record's `sport` field.
- `data/inbox/rejected/<sport>.jsonl` — rejected ideas, kept with a reason, for
  your own future reference (see Self-Improvement below). One file per sport.
  Each line is the original proposed record plus a top-level `"reason"` string
  field explaining why the coach rejected it, e.g. `"reason": "cable+barbell
  transition too far apart on this gym floor"`.
- `build/index.jsonl` — auto-generated, ~15 tokens/record. Read this first
  for any browsing, duplicate-checking, or "what already exists" question.
  Never hand-edit it. Regenerate with `scripts/build_index.py`.
  Note: the `cat` field means something different per `type` — for a
  complex it's `category` (the enum below), for a circuit it's
  `energy_system`, for a conditioning protocol it's `work_to_rest`. It's a
  human-scannable hint, not a single typed field — the schema files in
  `schema/` are the authority on each record type's real fields.
- `schema/complex.schema.json` — the structural contract.
- `data/programs.jsonl`, `data/inbox/proposed/programs.jsonl`,
  `data/inbox/rejected/programs.jsonl` — programs, one flat file each rather than
  one per sport, and `schema/program.schema.json` is their contract. See
  "Programs" below.
- `data/day_workouts.jsonl` — single-day workout templates (approved). Each record is one day: name, muscle_group, blocks with exercises (name, rx, optional rest/note). Optional record field `sports` (Tennis/Pickleball/Badminton; required for `Court`); optional exercise field `sport_notes` (object keyed by those sports, each key must be in the record's `sports`). Contract: `schema/day_workout.schema.json`. Validated by `scripts/validate.py` (unique ids/names). Included in `build/app-bundle.json` as `day_workouts` and in the version hash (V3 key set); see bundle/version section below.
- `data/care/body_areas.jsonl` — the Care body areas. `data/care/cards/<area_id>.json` — the cards for each area, one file per area (`[]` when empty). Contracts: `schema/care/body_area.schema.json` and `schema/care/care_card.schema.json`. Included in the bundle as top-level `care` (`body_areas`, `cards`) and in the version hash (V4 key set).
- `scripts/validate.py` — run this before showing the coach anything.
- `scripts/annotate.py` — edits ONLY the `goals` array on an existing
  approved complex, in place. Preview by default, writes only with
  `--confirm`. See "Annotating `goals`" below.
- `SOURCES.md` — plain-language summaries of the training philosophies you
  may draw on. Tag, don't quote.

## Workflow for adding a complex

1. Read `build/index.jsonl` (cheap) to check nothing similar already exists.
2. If you need full detail on a near-match, open that one sport file —
   never open all sport files to check one idea.
3. Draft the new record in the schema below, append it to
   `data/inbox/proposed/<sport>.jsonl` with `"status": "proposed"` — pick the
   file by the record's `sport` field.
4. Run `python3 scripts/validate.py data/inbox/proposed/<sport>.jsonl`.
   Bare `python3 scripts/validate.py` validates everything and is the better
   final check before showing the coach a batch.
5. Fix anything it flags, re-run, repeat until clean.
6. Stop. Do not write into `data/complexes/`. Only the coach approves a
   promotion (`scripts/promote.py`, run by the coach or on explicit request).
   It takes an optional sport argument: `promote.py badminton "Complex Name"`,
   or `promote.py --all-approved` across every sport inbox. When a new complex
   replaces an existing approved one, add `--supersede <old id>` — that flips
   the old record to `"status": "superseded"` instead of deleting it, for
   history and audit.
7. If asked to review an idea the coach rejects, append it with a reason to
   `data/inbox/rejected/<sport>.jsonl` instead of deleting it.
8. **After any promotion, re-run `scripts/build_bundle.py` and commit+push
   `build/app-bundle.json` and `build/bundle-meta.json` — the published bundle
   does not update itself.** The apps read a static file from
   `raw.githubusercontent.com`; they never see `data/` directly, so a promoted
   complex is invisible to them until the bundle is rebuilt *and* pushed.
   Expect 1-2 minutes of CDN propagation delay after pushing.

## Annotating `goals` - the one exception to supersede

`goals` is the **only** field that may be edited in place on an existing
approved complex, and it uses `scripts/annotate.py`, not the supersede
workflow:

```
annotate.py cricket 4 "more power hitting sixes"            -> preview only
annotate.py cricket 4 "more power hitting sixes" --confirm  -> writes
```

```
# Annotating goals
annotate.py <sport> <id> "<goal>" ["<goal>" ...] [--confirm]

# Promoting a complex (unchanged)
promote.py <sport> "<Name>" [--supersede <id>] --confirm
```

**Why goals is exempt.** A `goals` annotation is additive metadata: it does
not change what the complex *is*, only how it can be found. Superseding would
fork an identical historical copy of the record for every phrase added, which
would mean ~95 duplicate record pairs and permanently retained superseded
rows, for no audit value. The supersede workflow exists to track *corrections*
to a complex's substance, and a goal phrase is not that.

Note what this exemption does and does not cover. It exempts the *act of
editing* `goals`, so a goal phrase never forks the record. It does not relax
the `--confirm` invariant - an in-place rewrite of live approved data is
warranted the same guard rails as a promotion.

**Why it is still dangerous.** `promote.py` only ever appends, so a mistake
is fixed by deleting a line. `annotate.py` rewrites a live approved record in
place, so a mistake silently corrupts data. It therefore takes the same
precautions as `promote.py`, plus two more:

- **`--confirm` is required for any write.** Default is preview-only, for the
  same reason as `promote.py` - the write goes straight into
  `data/complexes/` and the script cannot undo it. Never add a flag that
  bypasses `--confirm`.
- **Refuses any target that is not `approved`.** Superseded, proposed and
  rejected records are all refused.
- **Only `goals` may change.** Enforced structurally, then re-verified by
  diffing the record before and after; if any other key's value differs, the
  write is refused before it reaches disk.
- **`validate.py` runs before and after.** A failed pre-check aborts without
  writing. A failed post-check restores the original file byte-for-byte.
- **Goals append, deduplicated.** Re-running with a phrase already present
  writes nothing rather than duplicating it.

`annotate.py` matches by **id, never by name** - names repeat. "Sweep Base &
Swing" is both id 81 (`superseded`) and id 148 (`approved`); only 148 is
annotatable, and keying on the name would make that choice ambiguous.

**After a successful write, `annotate.py` rebuilds the bundle**, exactly as
`promote.py` does - `scripts/build_bundle.py` runs on the `--confirm` path
only. Same failure behaviour: it fails loudly, and it does **not** roll back
the annotation. The annotation has already been written and is correct; the
bundle is merely stale. Rolling back a coaching decision because a publishing
step hiccuped would be worse than the staleness it was trying to avoid. It
also does not commit or push - publishing stays a separate, deliberate act.

The consequence: a batch of annotations leaves `build/` already regenerated
and correct, so `validate.py`'s bundle-staleness warning clears immediately.
The new goals still do not reach the apps until `build/` is committed and
pushed.

**Every other field change still goes through supersede.** If you correct a
`focus`, an `execution`, a `swap`, `equipment` - anything that changes what
the complex trains or demands - supersede it. Do not reach for `annotate.py`;
it will refuse anything but `goals`.

## Muscles annotate (restricted, fill-only policy exception)

Approved complex records may be changed in place **only** to fill a missing
`muscles` field, via `scripts/annotate.py` (complex mode, fill-only):

```
annotate.py bodybuilding 248 --muscles "pectoralis major, anterior deltoid, triceps"            # preview
annotate.py bodybuilding 248 --muscles "pectoralis major, anterior deltoid, triceps" --confirm  # writes
```

- Target: existing complex record identified by **id** in the given sport file. Status must be `approved`.
- Fill-only: refused if the record already has a `muscles` field/value (no overwrite, no clear).
- Only `muscles` may change. No other field, no supersede, no new ids.
- Preview by default; `--confirm` writes. `validate.py` runs before/after; failed post-check restores the original file byte-for-byte. The bundle is rebuilt on the `--confirm` path (same as goals). Untouched lines stay byte-identical and their original line endings are preserved.

**Why this exception exists.** `muscles` is additive reference metadata (like goals) that does not change what the complex trains. Superseding to add it would fork identical historical copies for no audit value. This mode is narrower than goals: it only fills missing values, never edits existing ones.

## Conditioning annotate (restricted, policy exception)

Approved conditioning records may be changed in place **only** for `how_to` and
`also_suits`, via `scripts/annotate.py`:

```
annotate.py conditioning <id> --name "<exact name>" --how-to "<text>" [--confirm]
annotate.py conditioning <id> --name "<exact name>" --also-suits Tennis,Badminton [--confirm]
```

- The target is identified by **id AND exact name**; both must match. Status
  must be `approved`. Otherwise refuse.
- Only `how_to` and `also_suits` may change. Any other field request is refused.
- `how_to`: non-empty string, at most 700 chars. `also_suits`: valid sport enum,
  unique, must not contain the record's own sport.
- Preview by default; `--confirm` writes. `validate.py` runs before/after;
  failed post-check restores the original file byte-for-byte. The bundle is
  rebuilt on the `--confirm` path (same as complex annotate). annotate preserves
  each line's original ending and verifies that only the target line changed.

**Why this exception exists.** Conditioning has no supersede path (`promote.py`
refuses it) and saved workouts reference protocols by id (`RefType="conditioning"`,
`RefId`), so changing ids or superseding would orphan workout links. `how_to` and
`also_suits` do not change what a protocol trains or its identity.

**Supersede remains unsupported for conditioning** for that same identity/link
reason. Everything except `how_to`/`also_suits` on an approved conditioning
record still requires the normal inbox/proposal workflow.

## Programs

A **program** is a hand-written template: one repeating week of sessions whose
entries point at approved complexes or conditioning protocols by id. Programs are
the fourth record type, alongside complexes, conditioning and concepts.

- `schema/program.schema.json` — the structural contract.
- `data/programs.jsonl` — the live, approved programs. One flat file, like
  conditioning. Never write here directly.
- `data/inbox/proposed/programs.jsonl` and `data/inbox/rejected/programs.jsonl`
  — the program inboxes, mirroring the other record types.

**Programs are never generated.** The coach writes the week. No script composes
sessions, picks exercises, or invents a progression. The agent may lay out a
program only when the coach supplies the actual content (which movements, which
days, which rx), and then only through the inbox.

**Prescriptions live only in the program.** Sets, reps, rest, tempo and load
instructions go in an entry's `rx` and the program's `progression` — both free
text, deliberately unstructured so the coach can write what they mean. Complex
and conditioning records stay prescription-free; a program references them, it
never edits them.

### Promoting a program

```
promote.py programs --list
promote.py programs "Exact Program Name"                 -> PREVIEW ONLY
promote.py programs "Exact Program Name" --confirm       -> writes
promote.py programs --all-approved --confirm
promote.py programs "New Name" --supersede 1 --confirm
```

- The same safety invariant applies: preview is the default, and every write
  needs an explicit `--confirm`.
- Program ids are their own space: `max(id) + 1` over `data/programs.jsonl`, so
  they never collide with complex or conditioning ids. Inbox ids are
  placeholders.
- Unlike complexes and conditioning, a program **can** be superseded. A
  replacement flips the old record to `"status": "superseded"` (kept, not
  deleted) and records `"supersedes": <old id>` on the new one.
- The write path runs `validate.py --require-jsonschema` before writing and
  refuses on errors: a program whose entries do not resolve is not promotable.
  The validator also runs after the write, and the bundle is rebuilt last.

### What the validator checks

`check_program_record()` in `validate.py` runs eight checks:

1. JSON Schema conformance (`schema/program.schema.json`).
2. Ids unique across the live file and both inboxes; names unique among
   non-retired programs.
3. `goals` in the sport's vocabulary, where `schema/goals.vocabulary.json` has
   an entry for it.
4. `role` exists for the program's sport among complexes, or is `"All"`.
5. Every entry `ref`/`id` points at an **approved** complex or conditioning
   protocol. A superseded complex reference says which current id to use.
6. The referenced record suits the program's sport — the same
   `AlsoSuitsRule` semantics the browse screens use.
7. No repeated `(ref, id)` inside one session, and no repeated session name.
8. `rx` and `note` are non-blank and trimmed.

Rejected programs are checked against the schema only: a declined record's
references have usually moved on, and semantic errors on it are not actionable.

### The bundle and the version hash

`build_bundle.py` writes `programs`, `complex_redirects`, and `day_workouts` in the bundle and record counts in `bundle-meta.json`. The version covers seven content keys (V3):
`complexes`, `circuits`, `conditioning`, `concepts`, `complex_redirects`,
`programs`, and `day_workouts` (only keys present in the bundle are hashed). Python
(`build_bundle.compute_version`) and C# (`BundleHasher`) use the same canonical
form (recursive sort_keys, no whitespace, ensure_ascii=False / raw UTF-8,
SHA-256 first 16 lowercase hex chars), so their hashes match.

The app accepts V3, V2 and legacy V1 hashes, so it can verify old and new bundles. App builds older than the V3-aware release cannot verify V3 bundles: they will fail the integrity check and keep serving their cached/embedded bundle (no crash, no local-data loss) and will receive day_workouts/data updates again after the in-app app update installs a V3-aware build. The in-app app updater (GitHub release APK check) is independent of the bundle version check.

The app has a read-only Programs tab (grouped list, program page, day page). "Copy program" and "Copy day" create editable local workouts via the normal WorkoutStore save path (Workouts remain the user's copies). Shared pure logic lives in Aeon.Data: ProgramBrowseQuery (grouping/labels/order), ProgramEntryResolver (complex redirect-aware + conditioning lookup), and ProgramCopyPlan (names, duplicate numbering, note/rx join, skip unresolved).

## Promotion pitfalls (learned)

- Before staging, confirm equipment names against existing vocab in `data/complexes/` (`rg` over equipment arrays). Map draft names to existing tags (e.g. `Hex Bar` -> `Trap Bar`; "barbell" only if already used) and report the mapping; never invent a new tag silently. If no sensible mapping exists, skip.
- When promoting several records from one sport inbox, prefer one `promote.py <sport> --all-approved --confirm` run (after confirming the inbox contains only the intended approved records). One-by-one `--confirm` runs work but rebuild the bundle each time and are easy to mis-sequence.
- After any promote hiccup, stop and verify: `python scripts/validate.py`, then confirm no duplicate ids/names and that the inbox was actually cleared. Do not keep promoting on top of a bad state; repair first.

## Bodybuilding conventions

- Audience: general-population clients who want to improve their physique (not competitors). Bodybuilding records use role `"All"`.
- Name: the movement sequence in plain words, ending in a technique word (`Pair`, `Burnout`, `Giant Set`, `Tri-Set`, `Primer`, `Finisher`, `Hold`). No abbreviations. Never use `iso`; write `Isolation` or `Isometric` in full (in `focus` or `how_to_perform`).
- Focus format: `Muscle: Technique` (text on both sides of `: `).
- `goals`: 1 to 3 terms from `schema/goals.vocabulary.json` for the sport. Edit goals in place with `scripts/annotate.py` (do not supersede for goals-only changes).
- `muscles`: required for every approved complex (all sports; comma-separated plain muscle names, primary first, non-empty string, <= 300 chars). Add/fill it in place via `annotate.py <sport> <id> --muscles "..." [--confirm]` (fill-only; no overwrite, no other fields).
- When a swap is bodyweight, the swap text says `Bodyweight ...`.
- Equipment details that are not equipment tags go in `how_to_perform`.
- Conditioning for Bodybuilding is general-population cardio (modalities Treadmill, S-Bike, Elliptical, SkiErg & Row); targets use a heart-rate zone, RPE, grade and speed, or pace; equipment and setup details go in `how_to`.

## Care — gym-floor lookup, not a clinical protocol

Care is a fast gym-floor exercise lookup. It is not diagnosis, rehab protocols,
or a pass/fail assessment: no pain scores, thresholds or timelines belong in a
card. The `early` / `build` / `full` tags describe list order only, not a phase
or a clearance decision.

Array order inside a care card is meaningful — it is the coaching sequence.
Never sort those arrays in the data, the bundle, or the app.

Validation (`scripts/validate.py --require-jsonschema`) checks both care
schemas, one cards file per area with no orphans, matching `area_id`, unique
ids/display orders within each area, a gym and a no-equip item in every
non-empty stability/strength list, and complex links that are approved (or
superseded with a current redirect). See `data/care/` for the live cards.

## The three design filters (apply to every new complex)

**1. Sport & role specificity**
- Identify the dominant energy system the sport role needs (ATP-PC, lactic,
  aerobic) and set rest intervals accordingly.
- Identify the primary force vector (vertical, horizontal, rotational) and
  make sure the gym movement matches the sport skill's force vector.
- Never mimic the sport skill directly under load (no weighted swing
  simulations). Build the raw quality; let the athlete express it on court.

**2. Biomechanical fluidity ("the clunk test")**
- Momentum must flow one direction through the complex. A backward movement
  must not be followed immediately by a forward concentric movement without
  a reset step in between.
- A heavy lift paired with an immediate plyometric/sprint must have a SAFE
  EXIT. A barbell has no safe exit (it must be racked). Trap bar, dumbbell,
  sled, and kettlebell can be dropped or released — prefer these for any
  heavy-to-explosive pairing.
- Never pair a heavy load with a single-leg landing.

**3. Gym-floor feasibility**
- Both pieces of equipment must be reasonably reservable together on a busy
  commercial gym floor. Walking 30 feet between stations breaks a contrast
  pair.
- Any contrast/PAP transition must take under 10 seconds.
- Always supply a `swap`, in case the primary equipment is taken. The `swap`
  must use **different equipment than the primary movement**, chosen so the
  two are unlikely to be reserved together on a busy gym floor. Bodyweight or
  dumbbell is preferred when a real equivalent exists; when the primary
  stimulus has no bodyweight equivalent (e.g. sled drag, heavy carry,
  machine-based pull), a different, commonly-available implement is
  acceptable. A sled swap to a different sled-adjacent tool is fine; a sled
  swap to "jumping jacks" would defeat the point.

  The test is **different implements, not cheaper implements**. If the swap
  needs the same scarce tool as the primary, it solves nothing — an athlete
  whose cable station is taken still cannot do it.

  **The inversion check.** A swap must not require MORE distinct pieces of
  equipment, or a scarcer one, than the primary execution. If the primary is
  bodyweight or single-implement, the swap must be too. `validate.py` judges only
  the implements a swap **adds** — one the primary already carries is needed
  either way, so its tier says nothing about which option is easier to get.

  **When no equivalent fallback exists.** Sometimes the primary owns the only
  implement that can express its stimulus, and every alternative is a different
  drill rather than a fallback. Do not invent one to fill the field. Write the
  exact sentence:

      No equivalent fallback; perform as written.

  and leave `swap_equipment` absent, so there is nothing for the inversion check
  to judge. This is a documented convention, not a fake alternative: the Detail
  page shows the sentence honestly, and `swap` stays a required field with its
  `minLength`, so nothing in the schema, the validator, the bundle shape or the
  app has to change. The first five records to use it are **72, 3, 28, 18 and
  53** — see `data/known-issues.md` for why each one has no genuine fallback. If
  that count ever grows past a handful, revisit making `swap` optional rather
  than letting the convention spread.

  This is citable by name, the same way "the clunk test" is. Run it on every
  proposal before writing it. It exists because the failure is invisible to
  the "different implements" rule above: a bodyweight primary with a
  box-and-med-ball swap *does* use different equipment, so it passes that
  sentence and still fails this one. The swap is the fallback for when the
  primary tool is gone, so it must be strictly easier to obtain than the
  primary — never harder. Same root cause as the original Hyrox filter-3
  failures, in miniature: ids 14, 36 and 91 were all caught by this, not by
  the equipment-difference rule.

## Fourth standing consideration: injury prevention

**4. Injury prevention** — a standing consideration, **not yet a hard filter.**

Filters 1-3 above are pass/fail: a complex either respects the gym-floor
constraint or it is rejected outright. Injury prevention is deliberately not
in that class yet. There is no rule to pass and no threshold to clear, and
proposing one now would mean inventing criteria we cannot yet justify.

It is named here so it never gets silently skipped. Every complex you
design, review, or propose gets this question asked explicitly, and the
answer gets recorded — even when the answer is "nothing special here":

- Does this build tissue tolerance in a tissue this role actually loads?
  (Hamstring in a batsman, rotator cuff in a fast bowler, calf and achilles
  in a badminton jumper.)
- Does it pre-empt a known injury pattern for that specific role, or is it
  purely performance work with no prevention angle?
- Is the movement itself a risk that needs offsetting somewhere else in the
  week's programme?

**Where the answer gets recorded.** Prevention intent is carried on the record
in two existing places, not a new field:

- `goals` — an athlete-facing outcome phrase, e.g. `"fewer hamstring strains"`.
  Tag it via `annotate.py` like any other goal.
- `category` — the `Hip Dom` / `Knee Dom` categories already exist to bias a
  complex toward a region. A prevention complex usually wears one of those.

**Two things this is not.** It is not a requirement that every complex
carries a prevention claim — plenty of legitimately performance-only work
exists, and forcing a claim onto it would produce exactly the invented
outcomes that `goals` was designed to avoid. And it is not permission to keep
a known injury-relevant defect because the complex scores well elsewhere:
`data/known-issues.md` holds those, and they stay there consciously until we
decide each one.

When we have enough real examples to say what a prevention claim actually
looks like in practice, promote this into a real fourth filter with real
rules. Until then it stays a question you must ask, not a gate you must pass.

## Schema (see schema/complex.schema.json for the enforced version)

```json
{
  "id": 93,
  "pattern_id": "P014",
  "name": "Complex Name",
  "sport": "Pickleball",
  "role": "All",
  "category": "Multi",
  "focus": "Short biomechanical-focus phrase",
  "execution": "Movement A (load/time) + Immediate Movement B",
  "swap": "Different-implement alternative, bodyweight/DB where one exists",
  "equipment": ["Cable", "Band"],
  "swap_equipment": ["TRX"],
  "also_suits": ["Tennis", "Badminton"],
  "also_suits_roles": ["WK"],
  "sources": ["FMS", "ALTIS"],
  "status": "proposed",
  "manual": { "why": "...", "cue": "..." }
}
```

`status` is one of `proposed`, `approved`, `rejected`, `superseded`. A
`superseded` complex stays in its sport file forever as an audit trail, but it
is skipped by `validate.py`'s duplicate checks and excluded from
`build/index.jsonl` by default, so it never clutters normal browsing.

Vocabulary is fixed. Do not invent new values for `sport` or `category` -
use what's in the schema enum. New equipment strings are fine; keep them
short and Title Case, matching existing tags in the index. `Barbell` and
`Machine` are fixed gym-equipment tags (same reserved tier as `Cable`).

### `equipment` vs `swap_equipment`

- `equipment` lists the implements named in **`execution` only**.
- `swap_equipment` (optional) lists implements named in **`swap` only**. Omit
  it when the swap reuses nothing that `execution` does not already list.
- Never tag a tool that appears in neither. An unused tag sends a coach
  hunting for equipment the drill does not need.
- This split exists so filter 3 is checkable: comparing `equipment` against
  `swap_equipment` shows at a glance whether the swap actually drops the
  scarce implement.
- Many older records still fold swap-only tags into `equipment`. That is
  legacy, not a rule; a superseding record should split them properly.

### `also_suits` vs `also_suits_roles`

These two fields answer different questions. Do not conflate them.

- `also_suits` — **other sports only**, as bare sport names from the enum:
  `["Tennis", "Badminton"]`. Never role-qualified. `"Cricket Batsman"` is
  invalid here: it is a cross-*role* fit, not a cross-sport fit.
- `also_suits_roles` (optional) — **other roles within the same sport**,
  bare role names only: `["Batsman", "Spinner", "WK"]`. Valid roles are
  `All`, `Batsman`, `Pacer`, `Spinner`, `WK`. Do not repeat the record's own
  `role`, and never write the sport name in front of the role.

A record that suits a different sport goes in `also_suits`. A record that
suits a different role in its own sport goes in `also_suits_roles`. Both may
be present.

## Sourcing rule — do not fabricate citations

You may tag a complex with the training philosophy it draws from (see
`SOURCES.md`), e.g. `"sources": ["FMS", "ALTIS"]`. Never attribute a specific
claim, statistic, or study to an organization unless you have actually
retrieved and verified that source. "This follows FMS deceleration
principles" is fine. "An NSCA study found a 23% reduction in X" is not fine
unless you can cite the actual paper — if you can't verify it, leave the
tag off entirely rather than inventing a citation.

## Self-improvement loop

After each review session:
1. Log which proposals the coach approved vs. rejected, and why, in
   `data/inbox/rejected/<sport>.jsonl` (for rejects) — rejections should carry
   a one-line `"reason"` field.
2. Before your next proposal batch, skim recent rejections for recurring
   mistakes (e.g. "kept proposing barbell+immediate combos") and avoid
   repeating them.
3. Run the validator on yourself before showing the coach a batch — the goal
   is for the coach to see mostly-clean proposals, not catch your errors.

You do not self-approve. You do not write to `data/complexes/` directly,
ever, regardless of how confident you are.

`scripts/promote.py` is the sole exception, and only the coach runs it.

## The safety invariants

**No script that writes into `data/complexes/` writes without `--confirm`.**
That covers `promote.py` (promoting, superseding, or both) and
`annotate.py` (editing `goals` in place). Every invocation that would write
only prints a preview and exits unless `--confirm` is explicitly passed.

```
promote.py badminton "X" --supersede 21           -> preview only, writes nothing
promote.py badminton "X" --supersede 21 --confirm -> writes for real
```

This is deliberate: the default must be the safe path, because a real write
goes straight into `data/complexes/` and cannot be undone by the script. Do
not add flags, shortcuts, or "just this once" invocations that bypass
`--confirm`, and do not change that default back. `--dry-run` still exists as
a no-op alias so older commands keep working, but it is not what makes this
safe — the absence of `--confirm` is. To test any change to either script,
run it against the live repo *without* `--confirm`; the preview path is safe
to exercise directly.

## Redirect overrides

- When a superseded complex was replaced by a new record with the same sport, role, category, name and focus but no supersedes link, list it in `data/redirect_overrides.json` (`overrides`: `from`, `to`, `reason`). The build merges an override only when the `from` id has no computed redirect, and it fails loudly on a malformed file, a missing/non-superseded `from`, a missing/non-approved `to`, a sport/role/category/name/focus mismatch, a duplicate `from`, or a cycle/self-redirect. The records themselves are never edited.

## Known issues

- `data/known-issues.md` — deliberate, documented backlog. Read it before
  proposing a fix, so known defects aren't rediscovered from scratch. Currently
  14 complexes carry an accepted swap-inversion defect, plus id 100. These are
  inspected and consciously left alone, not open bugs.

## Token-efficiency rules

- Default to reading `build/index.jsonl`, never a full sport file, unless
  you need the full `execution`/`swap`/`manual` text for one specific
  record.
- Never read all sport files in one session unless explicitly asked to
  audit the whole database.
- When asked to review "the batsman complexes" or similar, grep/filter the
  index first to get IDs, then open only the one sport file those IDs live
  in.

## PR / CI rule

- After opening a PR, run `gh pr checks --watch` (or poll `gh pr checks` until complete), report the real result, and never merge the PR.
