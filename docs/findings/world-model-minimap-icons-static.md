# Minimap icons mostly mark places the world model has no feature for, so they can't check it statically

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry
  --check-icons`) against the committed world model (`data/fields/maps`); only derived numbers, ids and names are
  written
- **Sources:** none, see Steps; builds on
  [`minimap-data-converts-map-points-to-world.md`](minimap-data-converts-map-points-to-world.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md) and
  [`world-model-checks-static.md`](world-model-checks-static.md)
- **Functions:** none

For #1869, check (b): do the minimap's icon points agree with the world model's objects, doors and exits?

**Result:** no fit is needed, because the game's minimap tables already give the conversion. But only 63 of 345 icons
stand within 300 units of a model feature. The icons seem to mark mission targets and building entrances rather than
the layout's objects `[NEEDS VERIFICATION]`. Too few icons agree with the model for a static check to tell an error in
the model from an icon that marks something else. The check is kept
as an on-demand report, and the per-icon comparison is left for the dev-mode live compare.

## Evidence

**The conversion is data, not a fit.** Each map's minimap record gives `(Ox, Oz, s)`, and an icon point `(px, py)`
lands at world `x = Ox − s·px`, `z = Oz − s·py` ([note](minimap-data-converts-map-points-to-world.md); high
confidence for maps 1 to 3, where 27 of 35 objective markers land on the navmesh). `IconCheck`
(`tools/Metaphor.FieldGeometry/IconCheck.cs`) applies the first frame of each field's first map. Icon points carry no
height, so on maps with several floors the frame may be the wrong one `[NEEDS VERIFICATION]`.

**The comparison.** For each field with a `mip` file, a minimap frame and a model file (107 fields; 5 more fields with
icons have no model file or no frame and are skipped), every icon is
compared with the nearest model feature across the ground: an object other than a prop or enemy spawn, a door, a
volume or an arrival. "Near" uses the chapter score's reach, 300 units.

| Icon kind | Near a feature | All fields | Released fields |
|---|---|---|---|
| 2 | 4 | 38 | 0 of 10 |
| 3 | 0 | 2 | |
| 4 (field mission) | 22 | 137 | 6 of 35 |
| 5 (dungeon mission) | 28 | 132 | 1 of 11 |
| 6 | 6 | 24 | |
| 7 | 3 | 12 | |
| All | 63 | 345 | 7 of 56 |

Distances of all 345 icons to the nearest feature: 63 within 300, 149 from 300 to 1,000, 125 from 1,000 to 3,000 and
8 beyond that. No field had zero features.

**Why so few are near:**

- **Kind 4** marks field-mission targets ([note](objective-map-icon-points-static.md)). In the royal capital
  (`f_0001_001`), 7 of its kind-4 rows share one point, `(-3, 16589)`, about 1,600 units from the nearest volume. The
  model has no feature there, so the target is likely a person or place that a script places, not the layout
  `[NEEDS VERIFICATION]`.
- **Kind 2**: for 29 of the 38 icons, the nearest feature is an arrival, 250 to 860 units away (median 445) (in `f_0001_002`,
  five sit 460 to 545 units from arrivals 18 to 22). That fits an icon on a building's entrance, with the arrival where
  the player steps out in front of it `[NEEDS VERIFICATION]`. With a wider reach this kind could check arrivals, but
  the offset isn't fixed, so a static check would only guess.
- **Kind 5** marks dungeon-mission points, the place the mod guides to ([note](objective-map-icon-points-static.md)).
  Only 28 of the 132 stand near a feature, so they likely mark places rather than objects `[NEEDS VERIFICATION]`.

Of the 63 near icons, the nearest feature is an arrival for 23, a trigger for 17, an NPC for 11, an examine point or
a gather point for 4 each, a volume for 2, and a door or a gimmick for 1 each.

## Steps

From the repository root, with `METAPHOR_GAME_EXE` set:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --check-icons` prints a line per icon
   (`near|far <field> kind <k> #<index> (<x>, <z>): nearest <feature> at <distance>`), then the counts per kind and
   the fields compared and skipped.
2. Add `--released` to check only the fields in `data/fields/released-fields.txt`.

Unit tests on made-up tables: `tests/Metaphor.Features.Field.Tests/FieldGeometry/IconCheckTests.cs`.

## Open

- Which icon kind is drawn where, and what kinds 2, 3, 6 and 7 mean: a dev-mode capture of the minimap beside the
  player's position.
- Whether multi-floor maps pick their frame by the player's height (`MiniMapFrames.FrameFor`).
