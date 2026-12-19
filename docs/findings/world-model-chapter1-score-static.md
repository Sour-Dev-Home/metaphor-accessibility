# The world model explains 7 of the 13 F9 waypoints, all 54 drafts and every chest, pickup, door and exit count chapter 1's area descriptions state

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Comparing our own generated files (`data/fields/maps/`) with our hand-made data
  (`data/objectives/waypoints.json`, `data/fields/area-descriptions.json`); nothing read from the game here
- **Sources:** none, see Steps; builds on [`world-model-objects-static.md`](world-model-objects-static.md),
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md) and
  [`objective-route-check-chapter-1-static.md`](objective-route-check-chapter-1-static.md)
- **Functions:** none

For #1869 item 4. `ChapterScore` (`tools/Metaphor.FieldGeometry/ChapterScore.cs`, `field-geometry --chapter-score 1`)
scores two things:

- **Waypoints.** A waypoint agrees when a model feature (an object, door, volume or arrival) stands within 300 units of
  it across the ground ("across the ground" is x and z). Any feature counts, including enemy spawns and unknown
  objects, so in a dense field a waypoint can agree by chance; nothing checks that the feature is the objective's
  target. The F9 points (the rows without `"draft"`) were logged in game in by-ear sessions from 2026-12-04 on; the
  drafts were written from the game's scripts and layouts. `waypoints.json` names no chapter, so every waypoint is
  scored.
- **Area descriptions.** Each count a chapter 1 area description states ("Eight pickups and four doors", "No doors or
  pickups", "Nothing to pick up", "Three chests, seven pickups") agrees when the model has the same number. Pickups
  are the model's `gather` and `chest` objects, and doors are its `doors` list. A description that states its chests
  apart counts them against the `chest` objects, and its pickups against the `gather` objects only.

## Evidence

Rerun on 2026-12-18 (`main` at `7c5bcbbd`, after #2187 drafted descriptions for the rest of chapter 1):

| What | Agree | Of |
|---|---|---|
| F9 points | 7 | 13 |
| drafts | 54 | 54 |
| chest counts | 2 | 2 |
| pickup counts | 16 | 16 |
| door counts | 6 | 6 |
| exit counts | 3 | 3 |

Before chests were read apart, `f_0151_005` ("Three chests, seven pickups") and `f_0151_007` ("One chest, five
pickups") showed as pickup disagreements, 7 against 10 and 5 against 6: the model has 3 chests and 7 gather points, and
1 chest and 5 gather points. The descriptions were right; the score read only their pickups. On 2026-12-09 the score
was 6 of 12 F9 points, 15 of 15 drafts, 8 of 8 pickup and 4 of 4 door counts.

**The F9 points that agree:**

- `f_0011_007`: an examine volume at 75 units.
- `f_0150_002`: `door_0004` at 82, arrival 6 at 0, and `door_0013` at 96.
- `f_0150_006`: an examine volume at 97.
- `f_0151_001`: volume `e_2` at 0.
- `f_0178_041`: arrival 1 at 241.

Two F9 points are whole numbers and one equals arrival 6 exactly (`-10052, 2774, 7223`), so they were likely copied
from data rather than logged `[NEEDS VERIFICATION]`. The `f_0151_001` point equals volume `e_2` and a draft row
exactly, so it too looks copied from data `[NEEDS VERIFICATION]`; without both, 5 of 11 agree.

**The six that differ:**

- Four lie on `f_0150_002` row 5's path through the fort (their rows carry the `after`/`before` flags of that path). Their nearest features are a trigger at 1,240, an object at
  459, a person at 312 and an arrival at 502.
- Two `f_0150_004` points are 1,330 and 1,115 from the nearest volume.

A route F9 point marks where the player should walk, often between features, so a miss there is not a model error.
Whether the `f_0150_004` points are route points or destinations, and whether all six are open
ground, is `[NEEDS VERIFICATION]`: the score has no navmesh lookup.

**Not independent.** The drafts were made from the same layouts and scripts the model reads
(`objective-draft-waypoints-chapter-1-static.md`), and the ten area descriptions are drafts "from the map data
(exits, doors, pickups, floors, size)" (#1820's commit; `docs/contributors/how-to/write-an-area-description.md`).
Their full agreement shows the model keeps what that data had; it doesn't check the model against the game. Only the
F9 points were logged in game.

**Exits** are scored since
[`world-model-exits-through-helpers-static.md`](world-model-exits-through-helpers-static.md), 3 of 3: `f_0150_004`
says "Eight crossing points" (the model has eight exit volumes with a `to`), `f_0150_001` "The only exit" and
`f_0150_005` "No exits". **Not read:** door counts given in other words: "Its door" (`f_0011_007`), "The inn's door" and "two more doors"
(`f_0001_001`), the shop doors and the inn's (`f_0001_002`), "The barracks door" and "a gate" (`f_0001_003`). By hand
the model has 1, 3, 5 and 2 doors there, which fits.

## Steps

.NET SDK 9.0.319, 2026-12-09, from the repository root.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --chapter-score 1` prints a line per waypoint and
   per stated count, then `score <what>: <agree> of <all>`.
2. `dotnet test tests/Metaphor.Features.Field.Tests --filter ChapterScoreTests`.
