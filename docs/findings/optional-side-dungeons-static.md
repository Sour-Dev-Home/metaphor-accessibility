# The 16 optional side dungeons are an entrance, a floor and an end room each, entered by travel gates and marked by kind-6 points, with no dungeon flags

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.TravelNetwork`,
  `tools/Metaphor.FieldWalk`), output kept in git-ignored `extracted/` and `out/`
- **Sources:** none, see Steps; builds on [`world-model-static.md`](world-model-static.md),
  [`world-model-checks-static.md`](world-model-checks-static.md),
  [`world-model-guidance-report-static.md`](world-model-guidance-report-static.md),
  [`quests-and-bounties-static.md`](quests-and-bounties-static.md),
  [`travel-network-static.md`](travel-network-static.md),
  [`dungeon-mechanisms-static.md`](dungeon-mechanisms-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md) and
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md)
- **Functions:** none

For #2420. Field groups `f_0170` to `f_0186` but `f_0176` are 123 maps in `MapData.bin`, 87 of them with ground in the
world model. 47 of those hold an arrival point, a door or an object; the other 40 are empty variants. Each group used
in play is an entrance, a floor (`_X2`) and, in 12 groups, an end room (`_X3`), reached from the travel map by one of
17 gates (two in `f_0178`). No event on these fields sets a dungeon flag (`0x3c0c` on); their floors hold no kind-4 or
kind-5 icon point, only kind-6 points by the floor's end door. The 47 maps are now in `data/fields/released-fields.txt`.

## Evidence

**Maps.** The walk coverage's map table (`docs/contributors/reference/field-walk-coverage.md`, its Maps section) lists
123 maps for the 16 groups, 87 loading with ground. The world-model files of 40 of the 87 hold no arrival point, door or
object (`f_0170_001`, `_003`, `_023`, `_033`, `f_0171_003` to `_033` and the `_021`/`_023`, `_041`/`_043` and
`_051`/`_053` pairs of later groups, and `f_0178_013`); the main chapters' releases leave out maps with no arrival the
same way (`ShippedFieldLinksTests`, chapter 10's resting rooms). The released 47 are listed in the table below.

**Travel gates.** With the 47 released, `travel-network` marks 17 travel-map destinations released, one per entrance:
`f_0170_021`, `f_0171_001`, `f_0172_001`, `f_0173_031`, `f_0174_011`, `f_0175_011`, `f_0177_001`, `f_0178_011`,
`f_0178_041`, `f_0179_011`, `f_0180_001`, `f_0181_011`, `f_0182_031`, `f_0183_041`, `f_0184_001`, `f_0185_001` and
`f_0186_001` (`data/travel/*.json`, `"released": true`).

**Quests.** `data/quests/quests.json` links 21 quests and bounties to the groups through their sites and givers:
bounties 14 (`f_0184`, chapter 8), 16 (`f_0170`, chapter 4), 21 (`f_0175`), 46 and 80 (`f_0180`, `f_0181`), 63
(`f_0174`), 112 (`f_0172`) and 134 (`f_0179`); quests 8, 18, 40, 41, 42, 60, 88, 89, 97, 98, 99, 113 and 120. The
chapters are that file's `chapter`, which it lists as unverified.

**Ways in.** Four entrances lead into their floor by a walk-in volume (`w_2`: `f_0170_021`, `f_0171_001`, `f_0172_001`,
`f_0179_011`), five by a placed door (`f_0177_001`'s `door_0002`, and `door_0001` on `f_0180_001`, `f_0184_001`,
`f_0185_001`, `f_0186_001`). On the other eight (`f_0173_031`, `f_0174_011`, `f_0175_011`, `f_0178_011`, `f_0178_041`,
`f_0181_011`, `f_0182_031`, `f_0183_041`) the door's script loads the floor but no scene layout places it: the released
world check's `door-half: door_000N loads a map, not placed` lines (`data/fields/world-check-released.txt`). Those eight
have no scene of their own; their door stands in the group's base scene, which the world model now reads
([`side-dungeon-entrances-and-ends-static.md`](side-dungeon-entrances-and-ends-static.md), #2421).

**Ends.** Twelve floors, in 11 groups, have a placed door whose script loads no map (`door-half: door_0002 placed, loads
no map`; `f_0184_002` also `door_0003`, whose interact event sets `0x32ad`). The end rooms' `door_0001` loads the floor
back (`one-way` lines), with no layout placing it on 8 of them and no arrival point at all on `f_0174_013`, `f_0175_013` and
`f_0184_003`. The floor's door is the quest's boss door, whose battle runs in place, and no script loads the end rooms
([`side-dungeon-entrances-and-ends-static.md`](side-dungeon-entrances-and-ends-static.md), #2422).

**Stairs and warps (#2438).** Six floors join their levels by walk-in volumes (`.hittbl` kind 1) whose function calls
a helper with a constant: `c000_stair` calls `stair_QuestDungeon(3, 0)`, a function of the collision script's shared
include whose one `FldSetPlayerPos` call takes its first parameter unchanged (a `MOVE` from that parameter's register),
and map 333's `c000_warp` calls `T3N10_warp(3)`, whose one `FldPlayerSetPos` does the same. The world model read only a
direct `FldPlayerSetPos(n)` (#2229), so these volumes had no `moves` and the routes knew no way between the levels. Read
through the helper (`FieldGeometryBuilder.PlayerMoves`), they move the player to an arrival on 294 (`f_0173_032`, 14
volumes), 303 (`f_0174_012`, 8), 312 (`f_0183_042`, 12), 318 (`f_0175_012`, 4), 330 (`f_0185_002`, 2) and 333
(`f_0181_012`, 10); no other released field's volumes change. They come in pairs: each arrival is 100 to 286 units from
the volume that moves the player back to the level the first one left (`c000_stair`, at `y` 0, sets the player down at
arrival 3, at `y` -1,687, 140 units from `c001_stair`, which calls `stair_QuestDungeon(2, 1)`). That the argument is an
arrival index, as chapter 3's note reads `FldPlayerSetPos`, and that the game sets the player down there, are read from
the data [NEEDS VERIFICATION: by ear]. With the testing setting `routeMoves` a route takes a pair's volumes as crossings
(walk in, no press) and the walk tool moves the player through them, each once the story flag its volume waits for
(`requires`) is set; a move with no volume back beside its arrival (a death plane, a push-back stop) or one that needs a
press is never taken (`FieldLinks.PairedMoves`).

With it, the quest loops' floor's end is reached on 17 of 21 loops, up from 14, and 59 of 92 legs, up from 56, with 4
loops going round, up from 2 (the sweep's Quest dungeons section): 294, 318 and 330 now reach the boss door, and no
main-story row changes. Three floors still stall, each [NEEDS VERIFICATION: by ear]:

- **315** (`f_0184_002`, bounty 14): the floor starts on area 2 (`y` -1,316 to 19) and the boss door stands on area 1
  (`y` -3,971 to -3,716). No action spot, stair or crossable gap joins area 2 to area 0 or 1. Beside where the walk
  stops, near (353, 19159), the small areas 46 and 55 end in ledges that drop 1,881 to 2,014 units (`data/fields/edges/`),
  down to area 0's height; whether the game lets the player drop there is unknown. Area 0 joins area 1 by nothing either;
  the lever `gimmick_001` works `gimmick_000`, on area 0.
- **333** (`f_0181_012`, bounty 80): all 10 warps wait for flag `0x3343` (their `.hittbl` rows' `requires`). The
  floor's own script reads it once, in `pre_fadein_init` of `fini_0181_012`, to show the effects whose layout name holds
  `hide_`; no script the tools read sets it (its value, 13123, is a constant in only that script and `fini_0030_001`),
  so what turns the warps on is unknown, and with it unset the route has no way between the levels. With the flag
  taken as set (a run before the gate was read), the route then leads up a walkway one navmesh cell wide at `x` 6,000,
  `z` 6,700 to 7,250, where the walk's ground holds all along (a probe of its `GroundAt`), and the follow-the-mod walker
  paces across its mouth, between `x` 5,835 and 6,183 at `z` 6,709, for the rest of its 600 s. How wide it is in the
  game is unknown.
- **345** (`f_0186_002`, quest 113): drops take the player from area 2 to 5 to 0 (`y` -3,970 to -3,934), and the boss door stands
  on area 6 (`y` -6,568 to -6,544). Nothing in the data joins area 0 to the lower areas 1, 16 or 6. The one candidate is
  `gimmick_004`, on area 0 at (-4000, -3937, 0): the same model as the two lever-worked gimmicks, whose animation the
  gimmick script's `setup` sets (`FldGmcSetAnim`) after reading quest 113's state (`Quest_GetStatus(113)`).

To repeat: steps 1 and 2, then `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` and
`-- --guidance-report`, then the sweep (step 7; its Quest dungeons section, from #2424) and `-- quest <n> --trace <dir>`
for 8, 14, 21, 80, 88 and 113, the traces read with `tools/Metaphor.WalkView`. The scripts: `dotnet run --project
tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk <script> <function>...` with
`COMMON/field/source/script/collision/f_0173_032.cnut c000_stair c001_stair stair_QuestDungeon`,
`COMMON/field/source/script/collision/f_0181_012.cnut c000_warp T3N10_warp`,
`COMMON/field/source/script/init/fini_0181_012.cnut pre_fadein_init` and
`COMMON/field/source/script/gimmick/gimmick_0186_002.cnut setup`; the flag's other scripts by a search of the extracted
scripts for the 4-byte little-endian 13123.

**Kind-6 points.** The world-model files' markers give the eleven floors that have them one or two kind-6 points
(variant 0 to 8), the nearest 2,400 to 3,000 units from the floor's door that loads no map: `f_0173_032` 2,400,
`f_0174_012` 2,977, `f_0175_012` 2,429, `f_0177_002` 2,539, `f_0178_012` 2,570, `f_0178_042` 2,539, `f_0180_002` 2,500,
`f_0181_012` 2,415, `f_0183_042` 3,000, `f_0184_002` 2,405 and `f_0186_002` 2,500. No main-chapter dungeon field is a
side dungeon (the entrance `f_0178_041` holds chapter 10's hand-written row 89 waypoint, which still leads there), and
the mod has read only kind 4 and kind 5 so far (`ObjectiveMarkers`). That a kind-6 point marks a side dungeon's end is
[NEEDS VERIFICATION: by ear]; `SideDungeons` leads to it behind the testing setting `objectiveSideDungeons`. Main
dungeons `f_0154` to `f_0157` also hold kind-6 points, which stay unread.

**No dungeon flags.** `story-events.json` holds 162 events on these fields (65 talks, 43 walk-ins, 33 calls, 10 chests,
4 gathers, 3 gimmicks on `f_0182_032`, 3 entry events, 1 interact on `f_0184_002`). Every flag they set, clear or test
(147) is between `0x1cdf` and `0x338b`; none is in the dungeon range from `0x3c0c`. Control search: the same query over
the main dungeon `f_0153` finds the dungeon flags `0x3c16` to `0x3c25` set there. So the walk tool's `Dungeon` records,
which walk a run of dungeon flags with an objective row each, hold none of these dungeons (#2424).

**Generated data.** Regenerating with the 47 released adds, and changes nothing for the fields released before:
`mechanisms.json` 10 floors (switches, drops, dash-jumps; no lift), `field-enemies.json` 17 floors with 956 spawns,
`ambient.json` 45 maps' beds with no looping emitter (`f_0170_031` and `f_0178_011` have no bed), `edges/` 47 files;
`stealth-sections.json` is unchanged (no section on these fields). The one changed line in `field-enemies.json` is a
comma after the last enemy row. The released world check adds 47 lines, all on side-dungeon fields; the guidance report
adds 44 lines and changes two count lines, one added line counted under chapter 10 (`f_0178_041`, whose row 89 waypoint
is chapter 10's, [chapter10-story-steps-static.md](chapter10-story-steps-static.md)). The released field links add one
field with holes, `f_0181_012`.

| Group | Maps | With ground | Released | Way in | Mechanisms | Kind-6 | Ways on reached | Stages planned | Stages reached |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `f_0170` | 15 | 7 | 3 | walk-in | none | 0 | 2 of 2 | 0 | 0 |
| `f_0171` | 12 | 9 | 2 | walk-in | none | 0 | 2 of 2 | 0 | 0 |
| `f_0172` | 9 | 3 | 2 | walk-in | none | 0 | 2 of 2 | 0 | 0 |
| `f_0173` | 3 | 3 | 3 | door, unplaced | 6 dash-jumps | 1 | 1 of 1 | 0 | 0 |
| `f_0174` | 6 | 5 | 3 | door, unplaced | 28 dash-jumps, 4 switches | 1 | 1 of 1 | 0 | 0 |
| `f_0175` | 6 | 5 | 3 | door, unplaced | 2 dash-jumps, 9 drops, 1 switch | 1 | 1 of 1 | 0 | 0 |
| `f_0177` | 7 | 3 | 3 | door | none | 2 | 2 of 2 | 0 | 0 |
| `f_0178` | 8 | 6 | 5 | 2 doors, unplaced | none | 4 | 1 of 2 | 0 | 0 |
| `f_0179` | 6 | 5 | 2 | walk-in | none | 0 | 2 of 2 | 0 | 0 |
| `f_0180` | 6 | 5 | 3 | door | 2 dash-jumps, 2 drops, 5 switches | 1 | 2 of 2 | 0 | 0 |
| `f_0181` | 9 | 7 | 3 | door, unplaced | 12 dash-jumps | 1 | 1 of 1 | 0 | 0 |
| `f_0182` | 6 | 5 | 3 | door, unplaced | 10 dash-jumps, 2 drops, 1 switch | 0 | 1 of 1 | 0 | 0 |
| `f_0183` | 12 | 9 | 3 | door, unplaced | 10 dash-jumps, 2 switches | 1 | 1 of 1 | 0 | 0 |
| `f_0184` | 3 | 3 | 3 | door | 6 dash-jumps, 1 switch | 1 | 2 of 3 | 0 | 0 |
| `f_0185` | 9 | 7 | 3 | door | 6 dash-jumps, 3 drops, 2 switches | 0 | 2 of 3 | 0 | 0 |
| `f_0186` | 6 | 5 | 3 | door | 2 dash-jumps, 10 drops, 2 switches | 1 | 3 of 3 | 0 | 0 |
| All | 123 | 87 | 47 | | 128 | 14 | 26 of 29 | 0 | 0 |

The ways on are the sweep's per-map routes (its Maps section) over the group's maps with ground: from each map's first
arrival, how many of the volumes and doors that lead to another map a route reaches. The three not reached: map 363
(`f_0178_012`, "some ways on not reached") and the end rooms `f_0184_003` and `f_0185_003`, which have no arrival point
to start from. Releasing the 47 changes no line of the sweep's output: its coverage page is the same as on `main`.
Stages planned and reached are 0 for every group: the sweep plans stages only from dungeon flags. The quest loops below
walk these dungeons instead.

**Quest loops (#2424).** The sweep now walks, for each of the 21 quests and bounties, a loop of five legs: the giver,
the travel point, the way in, the floor's end and the turn-in (the coverage page's Quest dungeons section, settings with
`objectiveSideDungeons` on). Each leg starts on its own: a talk from its map's first arrival that reaches the person, the
way in from the entrance's first arrival, the floor from where the way in leads or, with no placed way in, from the floor
field's first arrival. A leg is reached when the player sets off its thing: a talk, the volume or door into the floor,
or the floor's first door that loads no map, the boss door `door_0002` on the 12 floors that have one
([`side-dungeon-entrances-and-ends-static.md`](side-dungeon-entrances-and-ends-static.md)), walked only for the quest
that door asks about (`SideDungeonGuide.ShippedBossQuests`). The way in and the floor
are walked with the quest's state read as accepted (2), as the side dungeons' guide needs; the talks with it unread.
The travel point counts as reached when `data/travel/` marks it released; that it sets the player down at the
entrance's first arrival is [NEEDS VERIFICATION]. A bounty's giver and turn-in are taken as the capital barracks'
clerk (`npc_0011_007_BARRACK_01`), which is [NEEDS VERIFICATION] (#2435). The legs start with every step flag up to the
first row of the quest's chapter in `quests.json`, or the last chapter's when it has none.

No loop goes round: 48 of 100 legs reached, 27 of the 62 with a walk. Where they stop, by leg:

| Leg | Reached | Why the others stop |
| --- | --- | --- |
| Giver | 0 of 16 (5 more are a follower's) | O has nothing to lead to (14), or leads to the main row's target on the giver's map (quests 41, 120): #2240 |
| Travel point | 21 of 21 | all 17 points are released |
| Way in | 21 of 21 | |
| Floor's end | 6 of 21, on maps 285, 303, 312, 360, 363 and 372 | the way to the boss door stalls on 6 floors (#2438); 5 floors have no door that loads no map, and the boss doors of quests 97, 98, 99 and 120's floors fight another quest's battle, so these 9 have no walk (#2434) |
| Turn-in | 0 of 13 walked | as the giver; 8 quests' data name no turn-in talk (#2435) |

So 16 loops stop at the giver, 4 at the floor's end (8, 18, 88, 113) and 1 at the turn-in (89). Every leg's reason is in
the coverage page's second Quest dungeons table.

Since #2434 and #2435 the end leg walks to the floor ends the scripts place, and a follower's or event's turn-in is
skipped ([`side-dungeon-floor-ends-and-turn-ins-static.md`](side-dungeon-floor-ends-and-turn-ins-static.md)): 2 loops
go round (18, 89), 56 of 92 legs are reached, 35 of the 71 with a walk; 16 loops stop at the giver and 3 at the floor's
end (8, 88, 113). With #2438's stairs, 4 go round (8, 18, 88, 89), 59 legs are reached, 38 with a walk, and 1 loop
stops at the floor's end (113).

## Steps

.NET SDK 9.0, 2026-12-21; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk > out/list.txt`, then extract the
   scripts and tables as [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md) step 1 does,
   plus `Mission_Field_Data.bin`, into `extracted/1870` (4,558 files).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/1870 --out out/sf` prints
   `scripts 2191, unreadable 0; events 5737 ...`.
3. Events on the groups: `jq -r '.events[] | select(.field != null and (.field|test("^f_01(7[0-9]|8[0-6])"))) |
   [.field, .trigger, (.sets|join(",")), (.needs|join(","))] | @tsv' out/sf/story-events.json`; the control search
   swaps the pattern for `^f_0153`.
4. Maps, arrivals, doors, volumes and markers: `jq '.fields[0] | {maps, arrivals, doors, volumes, markers}'
   data/fields/maps/<field>.json`; the 47 released are those whose `arrivals`, `doors` or `objects` is not empty.
5. With them added to `data/fields/released-fields.txt`: `dotnet run --project tools/Metaphor.FieldGeometry -c Release
   -- --edges base.cpk`, then `--mechanisms`, `--field-enemies`, `--ambient` and `--stealth` (each with `base.cpk`),
   `--check-world --released` and `--guidance-report`; `dotnet run --project tools/Metaphor.TravelNetwork -c Release --
   base.cpk`.
6. Kind-6 distances: for each floor, the distance in `x, z` between each `markers[]` entry of kind 6 and each door with
   a position and no `to`.
7. Walks: `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json --out
   out/sweep.md`, then the Maps table's rows for the groups' fields.
8. Quest loops: the same sweep's Quest dungeons section; one loop with its walks' summaries:
   `dotnet run --project tools/Metaphor.FieldWalk -c Release -- quest 42 --events out/sf/story-events.json`.
