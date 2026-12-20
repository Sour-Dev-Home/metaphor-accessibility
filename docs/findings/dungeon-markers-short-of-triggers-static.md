# On maps 187 and 207 the game's dungeon markers stand away from the walk-in or door that sets the next flag

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.StoryFlags`,
  `tools/Metaphor.FieldGeometry`, `tools/Metaphor.CpkExtract`), output kept in git-ignored `out/` and `extracted/`; and
  opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md) and
  [`chapter8-story-steps-static.md`](chapter8-story-steps-static.md) and
  [`ladders-join-the-warship-decks-static.md`](ladders-join-the-warship-decks-static.md)
- **Functions:**
  - fldGmcLadder::vf3 | 0x69d270 | .ecode | Field | known only | A ladder's update: with no table row bound, it skips the row's on byte and flags and offers the prompt. | finding
  - fldGmcLadder::vf7 | 0x69d650 | .ecode | Field | known only | Binds the table row whose id equals the ladder's, matching the id alone; with none it binds nothing. | finding

Found by the virtual walk (#2369, #2370). On the waterway's map 187 (`f_0155_005`, field row 41) and the temple's map
207 (`f_0157_005`, row 63), the game's marker for three dungeon stages stands where reaching it sets nothing, so the
guide stopped there. `data/objectives/waypoints.json` now drafts the trigger for each of those stages and shuts the
map's markers for the row until the flag after them. On map 187 a long ladder with no table row joins the drained
cistern to the upper level (#2369); the world model now writes it.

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

**Map 187's upper level.** The way up is two ladders through the cistern. The lower level (area 0, height -650) rings
the cistern (area 3, -1450); the upper level (area 1) reaches south over the cistern's north end as a walkway at 480
(x 5750 to 6750, z 10750 to 13000), then climbs to 760. Nothing in the walk map joins the three, and:

- `endcheck`'s lines after the six gates say the water is drained and the party "should be able to descend now"
  (`MES_D06_05_e04_001`); `e_5`, by the ladder's top, says before that the cistern holds sewage (`MES_D06_05_e09_001`).
- The scene's planner prefab `md_castle_d6_05_sewer_4_HugeWaterTankRoom_01_planner_pf.layout` holds two ladder entries
  beside the two doors (instances 1 and 2, model 351): instance 3, kind 6 model 326, at (6348, -1450, 5115), and
  instance 4, kind 6 model 327, at (6350, -1440, 10823).
- `o_0006_326_00.GMD` is `HugeWaterTankRoom_Short_ladder_01`; `o_0006_327_00.GMD` is
  `HugeWaterTankRoom_Long_ladder_01`. Each holds the nodes `ladder_bottom` at (0, 0, 0) and `ladder_top`, at
  (42, 800, -7) in the short one and (42, 1920, -7) in the long one, both unturned and unscaled. In both files a node is
  its name's length (`u16`), the name, 4 bytes, then the position, a quaternion and a scale. So ladder 3 climbs from the
  cistern to the lower level at -650, and ladder 4 from the cistern's north end to the upper walkway at 480.
- The ladder table has a row for 3 (waiting for `0x2d5a`, the flag `suimencheck` sets with `0x3c35`) and none for 4. No
  row anywhere holds id 4. `vf7` keeps the row whose id equals the ladder's, comparing the id alone, so ladder 4 binds
  none; `vf3` checks the row's on byte and flags only when one is bound, so ladder 4 offers its prompt at any time.
  That `vf3`'s other gate, the byte at `+0x28c1` that `vf7` sets when the ladder's type reads 8, holds for ladder 4 as it
  must for ladder 3 is inferred `[NEEDS VERIFICATION]`, and so is that the prompt climbs it, by ear. Ladder 4 waits for no
  flag, so before `0x2d5a` a route may also take it down into the undrained cistern; whether the game lets the player
  climb down then is `[NEEDS VERIFICATION]`.

The world model now reads a ladder's ends from its model's nodes when it has no `in_`/`out_` volumes, and writes a
ladder with no row (no flag, never shut) for each scene entry whose model has both nodes and whose id no row holds
(`LadderModel`, `LadderTable.Ladders`). Map 187's file now has ladder 3 from area 3 to area 0 after `0x2d5a`, and
ladder 4 from area 3 to area 1. The water's own model (`suimen`) and the `obj_117` to `obj_133` gimmicks, the breakable
walls along the upper level's west corridor (`obj_0155_005`'s functions each call `breakthrough`), aren't the way up.

Routes take a ladder only with `field.routeLadders` on, still a testing setting, so with the defaults the guide still
can't reach `e_2` from the lower level. The walk of `0x3c35` (`flag 0x3c35 --field routeCrossings,routeLadders`) still
fails: the walk doesn't hold `0x2d5a` at that stage, though `suimencheck` sets it with `0x3c35`, and its virtual field
climbs no ladder. With ladder 3's flag cleared for a trial run (not committed), the guide led to ladder 3's top and said
"Take the ladder here", then the walk stopped there. Stage `0x3c35` stays failing in the walk.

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
5. The ladders (#2369): `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   EN/message/field/dng_D06_01.msg COMMON/model/field/object/o_0006_326_00.GMD o_0006_327_00.GMD --out extracted/<dir>`;
   the node names and positions read by the layout above with a short Python script, and the scene entries with
   `LayoutScene.Parse` over `layout/f_0155_005.layout` and its prefabs (`DoorPlaces.PrefabPath`). The two functions
   read with `pwsh scripts/dev/ghidra.ps1 decompile 0x69d650` and `0x69d270` (the shared Ghidra project, Java 25).
   The world model's tests: `--filter "FullyQualifiedName~LadderTableTests|FullyQualifiedName~LadderModelTests"`.
