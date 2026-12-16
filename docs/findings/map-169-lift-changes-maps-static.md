# Map 169's lift takes the player to other maps, not up a floor; an unjoined stair head blocks the route there

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only readers (`CpkArchive`,
  `SquirrelScript`, `LayoutRecords`, `WalkGraph`, `NavSourceMesh`); nothing extracted to disk
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`squirrel-3-dmove-and-parameters-2026-12-09.md`](../raw-sources/squirrel-3-dmove-and-parameters-2026-12-09.md),
  [`squirrel-3-bitwise-and-compare-2026-12-16.md`](../raw-sources/squirrel-3-bitwise-and-compare-2026-12-16.md); builds on
  [`field-geometry-script-exits-static.md`](field-geometry-script-exits-static.md) and
  [`world-model-objects-classified-static.md`](world-model-objects-classified-static.md)
- **Functions:** none

For #2057. With dungeon flag `0x3c22` on map 169 (`f_0153_014`), no route reaches the way on. The lift there is real and
the player can use it, but it joins maps 164, 165, 168 and 169. It starts and ends on the floor the player is already on,
so it can't be a step of this route. What blocks the route is a 50-unit hole in the navigation floor at the top of a stair.

## The three gimmicks

| Gimmick | At | What it is | Confidence |
|---|---|---|---|
| `ele` | (0, 110, -933) | The platform that moves. The player doesn't use it directly. | high |
| `gimmick_002` | (274, 0, -2128) | The control the player uses. Its label is `AccessPointName_DNG_D04_19`, "Lift". | high |
| `gimmick_001` | (0, 1080, 953) | Unknown. No function, script constant or gimmick table row of this field names it. | high that no script here uses it |

`gimmick_001` has `ele`'s raw type (`0x00be0005`) and stands on a closed area of its own (area 3, y 1077). What it is in
the game is `[NEEDS VERIFICATION]`.

## What the lift does

`gimmick/gimmick_0153_014.cnut`'s `gimmick_002` only calls `DNG_G_D4elevater`. That function, in order:

1. Calls `DNG_G_AccesPointNearEnemyStart_SWORD_ED`, which reads flag `0x2900`; when it is on, the lift ends there. The
   function's name suggests an enemy is near; what sets the flag is `[NEEDS VERIFICATION]`.
2. Opens a list of five choices with `MsgRequestSelect_Ex`, after `MsgSetSelectMaskLabel` with `1 << n`, where `n` is the
   current map's own row: 0 for map 169, 1 for 168, 2 for 165, 3 for 164. Row 4 closes the list and ends.
3. Fades out, attaches the party to `ele` (`FldGmcSetAttachPartyCharaToMyself`), and plays `ele`'s animation 1 or 3, by
   whether the new stop's number (164 is 1, 165 is 2, 168 is 3, 169 is 4) is higher or lower.
4. Detaches the party and calls `DNG_G_callfield_eventend(map, position)`, which loads a map:

| Row | Loads map | Position | Which is |
|---|---|---|---|
| 0 | 169 | 0 | (0, 110, -933), on `ele` |
| 1 | 168 | 1 | (2, -388, 2866), on that map's `ele` |
| 2 | 165 | 10 | (96, 103, 3846), on that map's `ele` |
| 3 | 164 | 5 | (0, 103, 8444), on that map's `ele` |

It calls neither `FldPlayerSetByGimmick` nor `FldPlayerSetPosToGimmick`; in these scripts only shared helpers it doesn't
use name them.

**Condition.** Four gimmick functions call `DNG_G_D4elevater`, out of the game's 1,978 field scripts, one on each map:

| Map | Gimmick | Needs |
|---|---|---|
| 164 | `gimmick_000` | `0x2b3c`; without it, only a message |
| 165 | `gimmick_002` | `0x2b3c`; without it, only a message |
| 168 | `gimmick_035` | `0x2b3c`; without it, only a message. While `0x2b3e` is off, rows 1 to 3 are masked too, so the one ride is to map 169, and it sets `0x2b3e` |
| 169 | `gimmick_002` | no story flag; only `0x2900` off, as on every map |

`c023` on map 168 sets `0x2b3c`, with dungeon flag `0x3c21`. So the first ride is the story's way from 168 to 169; after
it the lift goes both ways between all four maps. It is neither story-only nor one-way. That a masked row can't be chosen
is `[NEEDS VERIFICATION]` by ear.

**Map 168 already leads there.** Its kind-5 marker for `0x3c21` converts to (390, 1796), 119 units from `gimmick_035`
(287, 1735).

## Where 0x3c22's way on is

`e_1` sets `0x3c22` and puts the player at (0, 0, -15071). The flag's walk ends at volume `w_2`, which loads map 171, at
(2447, 5230, 1964): area 1 of the `.NAV` cells, y 3900 to 6825. The player and all three lift positions
(`ele`, `gimmick_002`, arrival 0) are at y 0 to 110, in area 0, y 3 to 3876. Paths over the cells, with no search limit:

| From | To | Cells |
|---|---|---|
| (0, 0, -15071) | `w_2` | no path |
| (0, 0, -15071) | `gimmick_002` | 785 |
| (0, 0, -15071) | the stair head, (2068, 3876, 5527) | 1,840 |
| arrival 0, on `ele` | the stair head | 2,267 |
| across the gap, (1788, 3900, 5527) | `w_2` | 844 |

No lift stop helps from another map either: the arrivals in area 1 are 1 and 2, and no row of the lift uses them.

## What would join them

The stair head, at x 1788 to 2068 and z 5333 to 6432. In the file's triangle mesh:

- The stair's slope rises to y 3898 at x 2013, then a level strip runs to x 1949.
- The upper floor starts at x 1899, also at y 3898. Between x 1899 and 1949 there is no floor: a level hole 50 units wide.
- The walls at x 1899 stop at z 5333 and start again at z 6432, so the opening is clear, and `WallCrosses` is false.

The cells are kept 100 units from each edge, so the hole leaves them 280 apart, with a rise of 24. Each thing that joins
areas turns this gap down:

- The world model lists it twice, with no wall, but `crossable` is false because the mesh has no floor over the hole.
- `NavGaps.Bridge` takes only a rise above the climb (50), and only from an area of at most 50,000 cells. Area 0 has 318,146.
- `NavGaps.Into` has the same limits, and area 1 has 198,383 cells.

Before #1580's fix (below), changing that flag alone wouldn't have reached the player: `Metaphor.Core` embedded only the 26
fields in `data/fields/released-fields.txt` and #2054's, and `f_0153_014` was in neither, so the mod had no gap data for map 169.

**With the gap open.** The same planner, given this field's data with the two gaps marked crossable in memory, finds a route
to `w_2` from (0, 0, -15071), (0, 0, -14252) and (0, 110, -933), over the gap at the stair head. With the data before
the fix, or none, all three are `NoPath`. That the player can walk over the hole in the game is
`[NEEDS VERIFICATION]` by ear.

## Where else a hole like this is

The world model's 375 fields have 2,195 gaps that aren't crossable and have no wall. For each, the mesh's floor was followed
from one end to the other every 5 units, so a width reads up to 10 too wide (map 169's 50 reads as 55). On 128 of them the floor breaks and comes back
within the climb, 31 of those in chapter 1 (the released fields and all of `f_0150`, `f_0151` and `f_0153`).

| Break with both edges within 5 units in height, at most 60 wide | Field | Width |
|---|---|---|
| map 169's stair head, two gaps | `f_0153_014` | 50 |
| two areas of under 100 cells | `f_0004_001` | 50 |
| two gaps | `f_0155_002` | 60 |
| one gap | `f_0157_001` | 15 |
| two gaps | `f_0181_012` | 15 |

Map 169 is the only one in chapter 1. The other chapter 1 breaks have a step of 8 or more between their edges, or are 85 or wider. The list keeps at most four gaps for a pair of areas,
so a hole it left out would be missed.

**Routes over them.** Each of these 8 gaps lists its `hole` in `data/fields/maps/` and stays uncrossable. The mod ships the
holes of `f_0153_014` alone, with that field's four crossable gaps between areas 0 and 4, and uses them only with the testing
setting `field.routeCrossings` on, when nothing else finds a route. The virtual walk lets its player over a listed hole and
names it in its report, so its arrival at map 171 is no evidence that the game does.

Between up to 40 placed points and gap ends on each of the 5 fields, all 3,531 routes found without the holes are the same
with them, corner for corner (step 7).

**Map 159 isn't this.** Between (1392, 2443, 6829) and (1392, 2443, 6209), where `0x3c17`'s route breaks, the mesh has floor at
y 2441 the whole way; the cells stop for 620 units. #2054 reads the game's own action spots over that break.

The idea of reading a lift's script for where it puts the player is from
[Unseen Desire](https://github.com/AquaRose7/unseen-desire) (GPL-3.0, commit
`a849efc9baa7fd12f665f66d782ebe139b64c199`), `database/tools/palace_warps.py` lines 184-242 and
`p5r.accessibility/Components/Navigation/WarpRows.cs` lines 6-27 and 85-105. No code is copied.

## Steps

.NET SDK 9.0.319, 2026-12-16, main `b2984354`; `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the
header. A throwaway console program outside the repository, referencing `tools/Metaphor.StoryFlags` and
`tools/Metaphor.FieldWalk`, read `base.cpk` in place. No committed tool lists a script's instructions;
`tools/Metaphor.CpkExtract` gets the same files out, and the readers named below are the repository's.

1. `SquirrelScript.Read` on this field's five scripts (`collision`, `door`, `gather`, `gimmick`, `init`): listed the
   instructions of `gimmick_002`, `DNG_G_D4elevater`, `DNG_G_callfield_eventend`, `e_1`, `w_2`, `door_0001`, `door_0002` and
   the `init` functions, and every function that holds `ele`, `gimmick_001` or `gimmick_002` as a constant.
2. The same for maps 164, 165 and 168 (`f_0153_009`, `_010`, `_013`), and a search of all 1,978
   `COMMON/field/source/script` files for `DNG_G_D4elevater` and for `BitOn` and `BitGet` of `0x2b3c` and `0x2b3e`.
3. `LayoutRecords.Parse` on the four fields' `.gmk` and `.pos` files, and the rows of `f_0000_000.gmctbl`.
4. `MapIconPoints.Parse` on `mip_0153_013_001.dat`, converted with `MiniMapFrames`.
5. `NavRoutePlanner.Plan` to `w_2` with no gap data, with `data/fields/maps/f_0153_014.json`, and with its two gaps from
   area 0 to 1 marked crossable; and the gap survey over every file in `data/fields/maps/`.
6. `WalkGraph.Path` with a limit of 3,000,000 cells for the paths, and `NavSourceMesh`'s triangles with x 1880 to 1970,
   y 3700 to 4200 and z 5000 to 6800 for the stair head.
7. On #1580's branch: `NavRoutePlanner.Plan` between every two of those points, with each field's `FieldLinks` given as its
   gaps alone and again as its crossings too, and the outcome, log line and corners compared.
