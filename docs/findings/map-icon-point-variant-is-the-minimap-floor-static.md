# An icon-point file's number is the minimap floor its markers are on

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our own readers; nothing written out
- **Sources:** none, see Steps; follows [`map-icon-point-variants-static.md`](map-icon-point-variants-static.md) and
  [`minimap-data-converts-map-points-to-world.md`](minimap-data-converts-map-points-to-world.md) ("Floors")
- **Functions:** none

For #2048. An icon point has an x and a z but no height. Its file, `mip_<a>_<b>_<c>.dat`, has a number `c`, and `c` is
the slot of a floor in the map's `MiniMap_SetData.bin` row, which gives that floor's height. So a marker's floor is known.
Confidence: high for dungeon markers (kind 5), medium for field markers (kind 4). That the game draws a point only on that
floor's map is `[NEEDS VERIFICATION]`: the drawing side wasn't read.

## Evidence

- **Every number is a floor.** Of the 131 files whose field a map loads, 127 have a `c` below the map's count of floors.
  Of the other 4, three are on maps with no minimap (147, 178, 190) and one is map 185's `_001`, with one floor.
- **The ground is on that floor.** A height is on the highest floor at or below it, as `MiniMapFrames.FrameFor` has it.
  Over the maps with two floors or more and one frame for all, a marker counts as right when walkable ground of its file's
  floor lies within 12 cells (240 units) on each axis:

  | Points | With ground near | On the file's floor | Expected by chance |
  |---|---|---|---|
  | Kind 4 and 5 | 42 | 37 | 20.5 |
  | Kind 5 alone | 32 | 31 | 15.5 |

  "By chance" is the share of a map's floors with ground near the marker, summed. 13 more points have no ground near on
  any floor. The misses are map 187's row 40 (kind 5), and maps 12 and 16's, where rows 60, 67, 71 and 74 have a copy in
  each floor's file.
- **The two maps of #2048:**

  | Map | Marker | File | Its floor starts at | Ground near it, by floor |
  |---|---|---|---|---|
  | 159 (`f_0153_004`) | row 11, (2100, 6470) | `_002` | 2400 | 655, 1306, **2443** |
  | 159 | row 12, (-8, 4175) | `_003` | 3000 | 7, **3091** |
  | 159 | row 13, (-42, 24150) | `_004` | 3800 | **5038** |
  | 169 (`f_0153_014`) | rows 21 and 22, (1380, 3886) | `_002` | 4600 | 3, 3900, **5523** |

  Each agrees with what ends the stage there: `e_3` at y 2441 (row 11), `door_0001` at y 3090 (row 12), and the exit
  `w_2` at y 5230 (row 22), from `data/fields/maps/`.

Maps 14, 15 and 114 have a different frame for each floor; the mod still takes the frame nearest the player there.

**Map 164, dungeon flag `0x3c1d`.** The row 17 marker's floor there is y 2, at (1248, 11770), and no door, volume or person
is within 1,000 units. `door_0003` sets `0x3c1d` with `0x2b21`, and the volume `collision_026` (2457, 90, 9827), which
loads map 165, needs `0x2b21` ([story events](story-events-from-scripts-static.md)). So the mod leads there in place of the
marker, as a draft `[NEEDS VERIFICATION]` by ear.

## Not settled

- No ground route to row 11's floor on map 159 or rows 21 and 22's on map 169 was found, so the mod leads part of the way.
  On map 169 that ends at y 3792, on the stair whose head
  [the cells don't join to the upper floor](map-169-lift-changes-maps-static.md); map 159's cause isn't known. With the testing
  setting `field.routeCrossings` on, a route leads over both breaks (#2054, #1580).

## Steps

.NET SDK 9.0.319, 2026-12-16, main `39c22688`, `METAPHOR_GAME_EXE` set to the Steam install. A throwaway console
program outside the repository, referencing `tools/Metaphor.FieldWalk`:

1. Read `exist_mipoint.dat` with `MapIconPoints.ParseExisting`, each map's floors with `MiniMapFrames.Parse` and `Floors`,
   and compare each listed number with the count.
2. Place each kind 4 and 5 point with the floor's frame. For each floor, ask `WalkGraph.CellsNear` (12 cells) at heights 100
   apart within the floor's own heights: it gives one cell a column, the nearest to the height asked for, so one ask misses
   the other floors.
3. The walks: `dotnet run -c Release --project tools/Metaphor.FieldWalk -- flag 0x3c17 --events out/sf/story-events.json
   --transcript`, and the same for `0x3c1d`, `0x3c21` and `0x3c22`.
