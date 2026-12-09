# The world model explains 6 of the 12 F9 waypoints, all 15 drafts and all 12 counts in chapter 1's area descriptions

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
  it across the ground. The F9 points were logged in game by ear on 2026-12-08; the drafts were written from the
  game's scripts and layouts.
- **Area descriptions.** Each count a chapter 1 area description states ("Eight pickups and four doors", "No doors or
  pickups", "Nothing to pick up") agrees when the model has the same number. Pickups are the model's `gather` and
  `chest` objects, and doors are its `doors` list.

## Evidence

| What | Agree | Of |
|---|---|---|
| F9 points | 6 | 12 |
| drafts | 15 | 15 |
| pickup counts | 8 | 8 |
| door counts | 4 | 4 |

**The F9 points that agree:**

- `f_0011_007`: an examine volume at 75 units.
- `f_0150_002`: `door_0004` at 82, arrival 6 at 0, and `door_0013` at 96.
- `f_0150_006`: an examine volume at 97.
- `f_0178_041`: arrival 1 at 241.

**The six that differ** are route points, not destinations:

- Four lie on `f_0150_002` row 5's path through the fort. Their nearest features are a trigger at 1,240, an object at
  459, a person at 312 and an arrival at 502.
- `f_0150_004` row 1 is 1,330 from the nearest volume.
- `f_0151_001` row 7 is 1,180 from the nearest enemy spawn.

An F9 point marks where the player should walk, often between features, so a miss is not a model error. That these
six are open ground is `[NEEDS VERIFICATION]`, since the score has no navmesh lookup.

**Not independent.** The drafts were made from the same layouts and scripts the model reads
(`objective-draft-waypoints-chapter-1-static.md`), and the ten area descriptions are drafts "from the map data
(exits, doors, pickups, floors, size)" (#1820's commit; `docs/contributors/how-to/write-an-area-description.md`). Their full agreement shows the model keeps what that data had; it doesn't check the
model against the game. Only the F9 points were logged in game. Counts a description gives in other words ("two more
doors", "a few things to examine") aren't read.

## Steps

.NET SDK 9.0.319, 2026-12-09, from the repository root.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --chapter-score 1` prints a line per waypoint and
   per stated count, then `score <what>: <agree> of <all>`.
2. `dotnet test tests/Metaphor.Features.Field.Tests --filter ChapterScoreTests`.
