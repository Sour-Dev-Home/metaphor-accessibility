# The world model's files agree on every exit's map but disagree in 323 places: one-way exits, half doors and objects off the ground

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Checking our own generated files (`data/fields/maps/`, built offline from the game's archive by
  `tools/Metaphor.FieldGeometry`) against each other; nothing read from the game here
- **Sources:** none, see Steps; builds on [`world-model-static.md`](world-model-static.md) and
  [`world-model-objects-static.md`](world-model-objects-static.md)
- **Functions:** none

For #1869 item 3. `WorldCheck` (`tools/Metaphor.FieldGeometry/WorldCheck.cs`) reads the index and the field files
and lists each disagreement as a line, `<field> <check>: <detail>`.

**(a) Consistency:**

- `exit-no-map`: an exit (a volume or door with a `to`) leads to a map id the index doesn't have.
- `exit-failed-map`: an exit leads to a map whose field has no file.
- `exit-no-arrival`: an exit names an arrival index its target field doesn't have.
- `off-ground`: people, chests, gather points or examine points have no walkable area near: their `area` is null, which
  the builder gives when no cell lies within 8 cells across and 300 units up or down (`FieldGeometryBuilder`'s
  `AreaRadiusCells` and `AreaVertical`). This is counted per field and kind, only for fields with a navmesh. Enemies,
  triggers, gimmicks, props and unknowns aren't counted, since they may stand off the ground on purpose.
- `duplicate`: the same object (kind, source, name and position) twice, or a map id two of the checked field files
  claim (with `--released`, only the released ones). Since
  [`world-model-exits-through-helpers-static.md`](world-model-exits-through-helpers-static.md), also the same exit twice
  and two arrivals at one place.
- `no-file`: a field the caller named (such as a line of `released-fields.txt`) has no file.

**(b) Cross-source** (door layout, script exit and arrival; the minimap icons can't check them, see below):

- `door-half`: a door the scene layout places but whose script loads no map, or one whose script loads a map but that
  no scene entry places.
- `one-way`: an exit to a field that has no exit back.

The full check runs it over the 26 released fields: `WorldCheckTests` compares the lines with
[`data/fields/world-check-released.txt`](../../data/fields/world-check-released.txt), so a regenerated model that
changes them fails until the list is updated. `field-geometry --check-world` runs it over every field on demand.

A disagreement is a lead, not a bug. The model may be wrong (an unresolved script call), or the game may be what it is
(a one-way drop). Which one each line is stays `[NEEDS VERIFICATION]` until someone walks it or reads its script.

## Evidence

**Every field (375 files), 2026-12-09:**

| Check | Lines | Fields | Notes |
|---|---|---|---|
| `exit-no-map` | 0 | | every exit's map id is in the index |
| `exit-failed-map` | 0 | | every exit leads to a field the model has |
| `exit-no-arrival` | 11 | 10 | all "arrival 0 of 0": the model has no arrivals for the target field (no `.pos`, or one that does not parse) |
| `off-ground` | 93 | 66 | 124 of 1,122 people, 51 of 240 examine points, 33 of 267 gather points, 9 of 9 chests in the fields listed |
| `duplicate` | 0 | | |
| `door-half` | 136 | 71 | 103 placed but load no map, 33 load a map but aren't placed |
| `one-way` | 83 | 57 | exits named `door_#` 35, `collision_#` 22, `e_#` 9, `w_#` 6, `door#` 4 |

The 11 `exit-no-arrival` lines: `f_0154_011` `e_2` to map 195; `f_0155_002` `door_0001` to 495; `f_0155_004`
`door_0002` to 496; `f_0155_005` `door_0002` to 497; `f_0155_006` `door_0003` to 498; `f_0156_004` `door3` to 598;
`f_0156_009` `door5` to 599; `f_0157_005` `door_0001` to 600; `f_0157_011` `door_0001` to 601; `f_0161_005`
`door_0005` to 573 and `door_0006` to 575.

**The 26 released fields:** 44 lines, listed in `world-check-released.txt`: 22 `one-way`, 17 `off-ground` and 5
`door-half`. Some of these:

- `f_0150_004` (Main Road): all eight crossings lead to `f_0001_001` (the capital), which has no exit back to the road.
  The game may enter the capital by a scene rather than a walk-back exit.
- `f_0151_004` `w_1` leads to `f_0151_003`, whose own `w_1` is a trigger with no resolved map: likely the return
  exit whose map call the model doesn't resolve (`world-model-objects-static.md`, the triggers named like exits).
  `f_0151_003` `w_2` leads to `f_0016_001`, whose `backToField` leads to `f_0151_004` instead.
- `f_0150_002` `door_0004` and `door_0012`, and `f_0011_001` `INN01_Goto_Bedroom`, are placed doors whose script
  loads no map. They are likely doors into a room of the same field, or locked ones `[NEEDS VERIFICATION]`.

**Not a static check:** whether the minimap's icon points agree with the doors and exits. The game's minimap tables
convert the icons to world coordinates, so no fit is needed, but only 63 of 345 icons stand within 300 units of a
model feature: they mark mission targets and building entrances, not layout objects
([`world-model-minimap-icons-static.md`](world-model-minimap-icons-static.md)). `--check-icons` prints the comparison
on demand, and the per-icon check is left for the dev-mode live compare on #1869.

## Steps

.NET SDK 9.0.319, 2026-12-09, from the repository root.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --check-world > out.txt` writes every field's
   lines, then the counts by kind and the totals by check.
2. Count the fields per check with `grep " <check>: " out.txt | grep -v "^total" | cut -d" " -f1 | sort -u | wc -l`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --check-world --released` gives the released
   fields' lines, which are the list in `data/fields/world-check-released.txt`.
4. `dotnet test tests/Metaphor.Features.Field.Tests --filter WorldCheckTests`.
