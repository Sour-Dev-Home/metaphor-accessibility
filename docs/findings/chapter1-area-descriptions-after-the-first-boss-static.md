# The map data holds enough to draft descriptions for the camp, the trail, the mine and the rest area

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline: the committed map files in `data/fields/maps/`
  (from `tools/Metaphor.FieldGeometry`) and `MapData.bin` with `MapName.msg` from `extracted/`, read-only. Nothing here
  was seen in the running game
- **Sources:** none, see Steps; builds on [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md),
  [`mine-walk-stage-by-stage-static.md`](mine-walk-stage-by-stage-static.md),
  [`timed-run-map-146-static.md`](timed-run-map-146-static.md) and
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md)
- **Functions:** none

For #546 (after #698's ten drafts). `data/fields/area-descriptions.json` now has a draft for each of maps 139 to 147,
374 and 499. Sizes, where you come in, exits, doors, pickups and breaks are read from the map files; none is heard.

## Evidence

Compass: north is +z and east is -x, the convention #698's drafts already use (map 137 arrives at x 25540 and leaves at
9409, "west" to "east"). "Size" is the extent of the walkable areas of 500 cells or more.

| Map | Place (`MapName.msg` by `MapData.bin` label MD5) | Read from the map file |
|---|---|---|
| 374 | Mountain Forest Camp | 8,400 x 8,080; arrival 0 near the middle; `collision_000` (prompt) and two people at the fire; 1 pickup, 1 examine; no doors. That the fire rests and moves the story on: the waypoints note's `CampFire` row |
| 139 | Nord Forest Trail | 33,760 x 10,660; arrival 0 at the west end, `e_2` at the east end loads 140; 8 pickups, 36 enemy spots, 1 merchant script |
| 140 | Northern Entrance | 8,220 x 4,060; arrival 0 central, `e_2` east loads 141; 12 people, 1 merchant script; no pickups |
| 141 | Dig site #1 | 24,380 x 4,100; y falls 2,300 from the arrival to `w_2`, which loads 58, the study, whose door leads on to 142 (mine-walk note: 140, 141, 58, 142); 6 enemies, 7 props, 1 pickup, 1 examine |
| 142 | Storehouse | 16,620 x 5,280, 8 areas; arrival 0 west, `w_2` east loads 143; 7 people, 1 pickup |
| 143 | Dig site #2 | 29,860 x 8,980; arrival 0 west, `w_2` far east loads 144; 3 chests, 7 pickups, 37 enemy spots; crossing spots `in_1` to `in_8` at x -19,600 to -24,000 (the east half) |
| 144 | Dig site #3 | 29,820 x 11,880; arrival 0 west, `w_2` far north-east loads 145; `door_0002` loads 499, `door_0001` has no destination (the boss door, per the mine-walk note); 2 chests, 10 pickups, 28 enemy spots |
| 145 | Crystal Cavern | 26,380 x 10,200; y rises 1,400; arrival 0 south-west, `w_2` far north-east loads 146; 1 chest, 5 pickups, 9 enemy spots |
| 146 | Miners' Bridge | 29,120 x 3,520, one flat area; arrival 0 at the west end; the run is as in the timed-run note (about 17 s, floor falls behind) |
| 147 | Mine Camp | 17,380 x 6,020; arrival 0 north, near the middle; `GoingtoBed` is about 400 units from it; 3 people, 1 examine; no doors or pickups |
| 499 | Rest Area | 1,040 x 1,300; arrival 0 at the edge; the rest menu opens on arrival (draft-waypoints note, `DNG_G_Saferoom`) |

Names: `MapData.bin` row `+0x1c` label MD5 matched against `MapName.msg` labels (the table note's method).

## Not established `[NEEDS VERIFICATION]`

- **The stealth stretch on map 144** is from the by-ear notes in #2144 (2026-12-17), not the map files; a note on #2143
  places the same tunnel on map 145. Whether either has a stealth rule is unread.
- **That the props are boxes** ([props note](mine-props-not-in-walk-cells-static.md)); the draft says "props".
- **The roads between the fort and the trail.** `fini_0150_006` and `fini_0190_001` both load map 374 and
  `f_0190_001` has no map file, so what lies between the camp and the trail is unknown. Maps 148 (Southern Entrance:
  no ways on, empty) and 149 (a copy of 142's geometry) are off the route and left out.
- **The shops, inns and halls (maps 20 to 28)** are in Grand Trad, where chapter 1 ends, and are not drafted.
- Every direction and count is from data; by-ear checks of all eleven are still to do.

## Steps

1. `python -I` over `data/fields/maps/f_0150_006.json`, `f_0151_001` to `_009` and `f_3020_001`: bounding box of the
   areas with 500 cells or more, `volumes` with a `to`, `doors`, `arrivals`, `objects` by kind and `crossings`.
2. Names: MD5 of each `@label` in `MapName.msg` against `MapData.bin` row `+0x1c` for each map id (row = `0x10 + 0x2c *
   id`).
3. `dotnet test tests/Metaphor.Features.Field.Tests --filter "FullyQualifiedName~AreaDescriptions"` for the length cap
   and the list of maps.
