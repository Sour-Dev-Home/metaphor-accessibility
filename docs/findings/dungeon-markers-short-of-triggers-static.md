# On maps 187 and 207 the game's dungeon markers stand away from the walk-in or door that sets the next flag

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.StoryFlags`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `out/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md) and
  [`chapter8-story-steps-static.md`](chapter8-story-steps-static.md)
- **Functions:** none

Found by the virtual walk (#2369, #2370). On the waterway's map 187 (`f_0155_005`, field row 41) and the temple's map
207 (`f_0157_005`, row 63), the game's marker for three dungeon stages stands where reaching it sets nothing, so the
guide stopped there. `data/objectives/waypoints.json` now drafts the trigger for each of those stages and shuts the
map's markers for the row until the flag after them. Map 187's lower level still has no join to its upper level.

## Evidence

**The triggers** (`story-events.json` from `tools/Metaphor.StoryFlags --events`, places from
`data/fields/maps/`):

| Map | Top dungeon flag | Game marker | What sets the next flag |
|---|---|---|---|
| 187 | `0x3c35` | #41 at (6356, 18991), area 1 | walk-in `e_2` at (6357.8, 742, 17917.7), 1,646 wide: sets `0x3c36`, `0x3c37` |
| 187 | `0x3c37` | #43 at (3507, 22136), area 1 | walk-in `e_3` at (2445.4, 745, 22119.3), 300 wide, 1,061 west of #43: sets `0x3c38` |
| 207 | `0x3c4d` | #65 twice: (8982, -8960), area 0; (-12024, -10580), area 32 (a lift car, walled off) | walk-in `e_2` at (-10139.2, 15.2, -11504.9): sets `0x2f28`, `0x3c4e` |
| 207 | `0x3c4e` | #66 at (9324, -20750), area 2, which no route joins | `door_0014` at (5100, 0, -17425), with `0x2f08` and `0x2fa5` off: plays `e08_061_106m`, sets `0x2fa5`, `0x3c4f` |

The guide keeps only the markers it has a route to and takes the nearest (`ObjectiveGuide`, `MarkerFloors`), so on
207 it took the east #65, about 19,000 units from `e_2`; a draft gives way to a marker with a route (#1097). So the
fix is a draft at each trigger, after the stage's flag and before the next, plus a marker gate on the map's row:
`after: 0x3c38` on 187, `after: 0x3c4f` on 207. On 187 the gate also keeps out the markers before `0x3c35`, #37
and #40. #40 has no route, so the six switch drafts already led there. #37 stands about 700 units north of `e_1`, a
2,011-wide walk-in that the way from the way in to `s_6`, the first switch draft, crosses. On map 207, `0x3c4d` is
set before the player arrives (map 206's `init`), so the gate keeps only these two stages' markers out. Both gates and all four drafts use dungeon flags, which the
waypoint parser accepts (#2352).

**Map 187's upper level.** No data read joins the lower level (area 0) to the upper (areas 1, 26):

- The ways in land on area 0 (position 0, from maps 185 and 186) or on area 1 (position 1, from map 188).
- The only ladder (table row 3, waiting for `0x2d5a`) stands at (6348, -1450, 5115), down into the channel (area 3).
- The only action spots are the two dash jumps `in_1` and `in_2`, both on area 1.
- `gimmick_0155_005`'s `suimencheck` sets `0x2d58`, `0x2d59` and `0x2d5a` after 2, 4 and 6 switches. Each time it calls
  `DNG_G_AnimChange` on `suimen`, the field's water model.
- After `0x2d5a`, `endcheck` plays `sD06_05_04`, calls `DNG_G_AnimChange("suimen", 5)` then `6`, and sets the
  party at (6350, -650, 5756), on the lower level.

That the water's new level makes a way up is a guess `[NEEDS VERIFICATION]`. The `obj_117` to `obj_133` gimmicks
that the guidance report names as the island's joins stand in a row along the upper level's west corridor,
(-4415 to 1263, 760, 21895 to 22339), far from the lower level, so they aren't that way either. Stage `0x3c35` stays
failing in the walk.

## Steps

Game build 548ddc95, .NET SDK 9.0, 2026-12-20.

1. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --events <extracted scripts> --out out/sf`, then
   read `out/sf/story-events.json`'s events for fields `f_0155_005` and `f_0157_005`.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk gimmick/gimmick_0155_005
   suimencheck endcheck s_6`, and the same for `collision/f_0155_005` `e_2`, `e_5`, `r_1` and `init/fini_0155_005`
   `pre_fadein_init`, `post_fadein_init`.
3. The places, areas, markers, ladders and action spots are in `data/fields/maps/f_0155_005.json` and
   `f_0157_005.json` (`-- base.cpk --all`).
4. `dotnet test tests/Metaphor.Features.Field.Tests -c Release --filter DungeonTriggerDraftsTests`, then
   `--guidance-report` and the walk sweep (`docs/contributors/reference/field-walk-coverage.md`'s first line).
