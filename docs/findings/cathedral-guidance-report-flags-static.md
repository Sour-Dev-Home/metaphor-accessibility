# Most of the guidance report's flags on chapter 2's cathedral were fixes it didn't know of: it now reads a marker's floor, a dungeon marker past a doorway, waypoints by an exit and the floor players arrive on

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry
  --all`, `--objective-routes`, `--mechanisms`, `--script-dump` and `--script-calls`), nothing extracted; only derived
  numbers, ids and names are written
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`dungeon-mechanisms-static.md`](dungeon-mechanisms-static.md),
  [`world-model-guidance-report-static.md`](world-model-guidance-report-static.md),
  [`chapter2-story-steps-static.md`](chapter2-story-steps-static.md),
  [`map-icon-point-variant-is-the-minimap-floor-static.md`](map-icon-point-variant-is-the-minimap-floor-static.md) and
  [`map-169-lift-changes-maps-static.md`](map-169-lift-changes-maps-static.md)
- **Functions:** none

For #2186 (chapter 2's tracker): the [guidance report](../../data/fields/guidance-report.json) flagged 49 lines on the
cathedral (`f_0153_*`, maps 156 to 176) and towns 1 to 3: 49 lines in all, now 23. The route check ("`O`'s target and its route from each
arrival point") shows that most of them are handled by fixes already in the mod: the report didn't know about those
fixes. It now does, and what's left is listed below. Chapter 2's counts, before and after:

| Check | Before | After |
|---|---|---|
| flat-marker | 4 | 0 |
| marker-off-ground | 5 | 0 |
| island | 15 (8 "none found") | 12 (5 "none found") |
| chain | 4 | 0 |
| door-check | 11 | 11 |
| large | 10 | 0 |

## Evidence

**Flat markers (#2048).** The mod aims a dungeon marker at the floor its `mip` variant names (`MarkerFloors`), on a
map of two or more minimap floors that share one frame. The `--all` pass now writes that floor's height as `floor`
the next floor's as `floorTop`, and whether it is the lowest (`lowest`, which reaches down without limit) on each such marker (88 markers on 32 fields). Map 159's #11 and #12 are on the
floors at 2,400 and 3,000, map 169's #21 and #22 on the one at 4,600. `flat-marker` now flags only markers whose floor
the mod can't tell, and the island check counts a marker only on the areas of its own floor.

**Markers past a doorway (#2049, #1871).** Every cathedral marker off the walkable ground stands in the next room,
past the exit it leads through:

| Map | Marker | Exit | Across |
|---|---|---|---|
| 156 | kind 5 #10 (-42, 11951) | `w_2` to 159 | 1,812 |
| 157 | kind 4 #14 (-8, 3850) | `w_2` to 158 | 2,329 |
| 165 | kind 5 #17 (17022, -5542) | `door_0005` to 167 | 1,919 |
| 167 | kind 5 #17 (-2038, -722) | `door_0006` to 168, above `door_0001` | 1,897 |
| 171 | kind 5 #24 (14720, 5484) | `door_0001` to 172 | 1,993 |

The route check reaches each from every arrival on the main floor (165's other four stand off the navmesh or on
islands 3 and 14): the route ends at the nearest ground, by the doorway. On a dungeon's floors (a dungeon number with
a kind 5 marker), `marker-off-ground` now skips a marker within 2,500 units of an exit (`PastExit`, a judgement
[NEEDS VERIFICATION]), and such a marker marks that exit for `chain`. A town has exits everywhere, so town markers
are still flagged: chapter 1's 9 stay. Whether "nearest walkable point" at a door is
clear enough by ear is [NEEDS VERIFICATION].

**Chains (#2110, #2023).** The four chains were:
- towns 1, 2 and 3 to map 156, over `f_0001_003`'s `collision_e04_008_001`: that exit is row 11's event (it needs
  `0x1177`), and from row 14 the way in is `collision_003` to map 157. #2110's waypoints stand at each town's exit on
  that way (`f_0001_001` `collision_001`, `f_0001_002` `collision_002`, `f_0001_003` `collision_003`, each within 11
  units). `chain` now counts a waypoint within 600 units of an exit as marking it, takes any floor of the dungeon
  (`f_0153_*`) as its end, and flags a town only when no way is marked at every step;
- map 157's `w_2` to 158: 157 is a floor of the cathedral with a field mission marker (#14), so `chain` took it for a
  town. A floor's walk now ends only at another dungeon's floor. Marker #14 is past `w_2` (table above), and #2023's
  story guess leads to `w_2` on rows 15 and 16 (route check: yes, 5 of 5).

**Islands.** Fixed by the report, not by data:
- map 156: the side room (area 0, 8,026 cells) is bigger than the corridor the player arrives on (area 1, 7,666 cells,
  arrivals 0 and 5, `w_2`), and no one arrives in it. The main floor is now the biggest group an arrival stands on
  (the biggest when none does). Arrival counts aren't compared: cutscene places in the `.pos` files count as
  arrivals too. Elsewhere this changes 4 chapter 1 interiors (maps 24, 25, 28, 58), whose flagged room swaps;
- map 159, areas 2 and 14: a marker with its floor known now counts only on the areas with ground between its floor's
  height and the next floor's. Marker #11's floor is 2,400 to 3,000 and none of its listed areas (1, 2, 3) is on it;
  the mod's own search finds its ground at (2312, 6329), and the route check reaches that from 6 of 11 arrivals,
  arrival 0 (from map 156) among them. Marker #12's floor (3,000 to 3,800) leaves areas 0 and 8.

A marker with a known floor but none of its listed areas on that floor (map 159's #11) now counts nowhere, and
no check names it; the mod says the floor is above or below when it finds no ground there. A check for that is left
for later.

A marker with no known floor still counts on every group with ground near it, the main floor's too: map 138's ledge
(#1580) is one "level" with the floor below it, and that flag stays.

Left, each with why:

| Map | Island | Why it stays |
|---|---|---|
| 158 | area 14, chest `tbox_000` (1901, -486, -43) | No join in the files. Its gaps run to areas 38 and 46, where action spots `in_2` and `in_1` (kind 3) start and land, at (3557, -486, -301) and (3867, -486, -295): likely the way in [NEEDS VERIFICATION]. A chest, not a story step |
| 159 | area 8, arrival 5 (0, 3090, 3303), marker #12 (-8, 4175) | Its gaps to areas 0 and 2 are level, about 233 units across, with a wall cell. `door_0001` (0, 3090, 4913) is just past it. The route check reaches #12 from arrival 0 but not from arrival 5, 872 units from it in the same room [NEEDS VERIFICATION in play] |
| 168 | area 3, chest `tbox_002`, arrival 12 | No exit in the world model leads to arrival 12, and no gap or spot joins area 3. A chest, not a story step |
| 169 | area 1, the upper floor (exit `w_2`, markers #21, #22) | Joined by the stair, whose top has a narrow hole that #2082 routes over with `field.routeCrossings`; the lift changes maps (#2057), so it is no step here. The report now names the holes. The route check built its planner without crossings, so it reached #21 and #22 only from the upper arrivals 1 and 2; since #2224 it goes over crossings and holes by the row's flags and reaches them, and rows 16 and 17's story guesses, from all 4 (step 5) |
| 171 | area 7 (246 cells), marker #23 (14720, 28) | A step 42 units up with a wall cell; #23 also has ground on area 0 within 160, and the route check reaches it from 4 of 4 arrivals |
| 176 | area 1, the last room (marker #25) | Handled by #2200: `e_2`'s question moves the party there; the story guess leads to `e_2` on row 17 (yes, 2 of 2) |
| 158, 159, 165, 167, 168 | islands joined by action spots | Listed with their joins, as for chapter 1; #2054's crossings |

**Door checks (11).** Whether a door can be shut isn't in the files (#2056, #2109); they stay for play.

Later (#2192): [the dungeon mechanisms](dungeon-mechanisms-static.md) name `in_1`'s landing beside 158's chest ledge as a likely join (`[NEEDS VERIFICATION]` in play), find
no mechanism for 159's area 8 or 168's area 3, and find one lock among the door checks (165's `door_0005`).

**Script facts behind the by-ear list (2026-12-20).** #2186's by-ear lists of 2026-12-19 held six questions the
scripts answer. Each was read with `--script-dump` (a function by instruction) and `--script-calls` (every call by
name and constant in the archive's 2,180 scripts), as Steps 5 to 7 give. A flag is `BitGet`'s value tested with `EQ`
against a constant, then `JZ`, which jumps when its register is false (the opcodes'
[meanings](../raw-sources/squirrel-3-opcodes-2026-12-05.md)). The gates are also in `data/fields/mechanisms.json`
as `opensWith`, run by the generator (below), and the guidance report's door line for 165's `door_0005` now says
what opens it.

| Map | Question | Answer, from the scripts |
|---|---|---|
| 165 | Is `door_0005` (to 167) locked before talking to `npc_D04_10_01`? | Yes. `door/door_0153_010` `door_0005`: while `0x2b32` is off it tests `0x2b30`; off, it calls `DNG_G_Doorlocked`, shows `MES_D04_04_WarehouseDoor_closed` and sets the lock state 1, and the map change is skipped; on, it sets the state 2 and calls `DNG_G_callfield_areachange_dooropen(15, 167, 0, 3)`. Once `0x2b32` is on (set only by 167's `post_fadein_init`, so after the first visit) it opens with no test. `0x2b30` is set only in `npc/npc_D04_10_01` `talk01`, and only on its menu's third choice (`MES_dng_npc_D04_10_npc01_talk02_sel`, index 2), after an item window for item `0x5095` and before a save. So talking isn't enough: the player must pick that choice. The person is `npc_010` at (11206, 162, -7837), area 7, whose lines are `dng_npc_D04_10_npc01` |
| 168 | `b2`, `down_003`, `down_004` after the colossus scene | The scene is `gather/gather_0153_013` `gather_pos_003` (`MES_D04_05_Colossus_*`). It sets `0x2b4d` at the start, then `0x2b55` on and `0x2b54` off, and calls `ResrcSetAnim` on `ford_zo`. The drops wait for their flag (an action spot prompts only when its flag is set, [action spots](field-action-spots-join-areas-static.md)): `down_003` and `down_004` (`0x2b55`) work only after the scene, and `down_001` and `down_002` (`0x2b54`, set by the gimmick script's `setup` on the first visit) stop working after it. No other script sets or clears either flag. The scene doesn't touch `b2`. `b2`'s own function only shows `MES_D04_05_Barrier_01` or `_02` (by `0x2b3b`). What brings the barrier down is `door/door_0153_013` `door_0002`: on its question's first choice it sets `0x2b3a` and `0x3c20`, calls `ResrcSetAnim` on `b2` with the constants 0 and 2, and starts battle 835. After the battle it sets `0x2b04` and story flag `0x1182`. `setup` makes the same call on `b2` whenever `0x2b04` is on. That this call is the barrier coming down is read from those two calls, not seen: `[NEEDS VERIFICATION]` |
| 168 | Does the lift work only after flag `0x2b3c`? | Yes. `gimmick/gimmick_0153_013` `gimmick_035`: with `0x2b3c` off it shows `MES_D04_05_Elevator_00` and ends. With it on and `0x2b3e` off, the first ride plays `sD04_13_05`, sets `0x2b3e` and changes to map 169 position 0. After that it calls `DNG_G_D4elevater`. `0x2b3c` is set only by `collision/f_0153_013` `c023`, with no flag test of its own. The lifts on 164 and 165 test `0x2b3c` the same way (`opensWith`); 169's needs nothing |
| 158 | `door_0016` and `door_0017` with quests 3 and 6 | `door/door_0153_003`: each opens (`DNG_G_Dooropen`) when `Quest_GetStatus(3) == 2` or `Quest_GetStatus(6) == 2`, else `DNG_G_Doorlocked(true)`. Status 2 is what the scripts' own debug helper `checkQuest_debugInfo` prints as "accepted", so they open while quest 3 or 6 is accepted. A later status (cleared) locks them again, as far as the test goes. Both quests are side quests ([quests](../../data/quests/quests.json): 3 from map 1, 6 from map 157), so neither door is on the story's way |
| 159 | Is arrival 5 ever used? | Not by a script. The only calls in the archive that name map 159 with a constant are `collision/f_0153_001` `w_2` (position 0) and `door/door_0153_001` `door_0002` (position 1). No door in the world model leads to position 5. Map 159's own position calls are `e_3`'s `FldPlayerSetPos(7)` and the quest-boss helpers' 1 and 2. After `door_0001`'s scene (`e04_017_101m`, `0x3c19`), `DNG_G_SetFormation` puts the party at (-1000, 3090, 3600). That point is inside area 0's bounds, not area 8's, and from area 0 the route check reaches marker #12 (above). Event files aren't read, so an event that places the player at arrival 5 isn't ruled out: `[NEEDS VERIFICATION]` |
| 168 | What brings the player to arrival 12 (area 3, `tbox_002`)? | Not a script with a constant, and not the lift. `DNG_G_D4elevater` lands on 169 position 0, 168 position 1, 165 position 10 and 164 position 5. The calls naming map 168 are the lift's first ride (169), 167's `door_0006` and 168's `door_0002` (position 0), and the rest room's `DNG_G_Saferoom(168, 2, …)`. How area 3 is reached stays for play |
| 156 to 172 | The by-ear doors (156 `door_0002`, 158 `door_0018`, 159 `door_0004`, 164 `door_0001`, 167 `door_0001` and `door_0006`, 168 `door_0007`, 171 `door_0001`, 172 `door_0001` and `door_0002`) | None of their functions calls a lock helper or tests a flag before opening: each calls `DNG_G_callfield_areachange(_dooropen)` or `DNG_G_Dooropen_and_runfront`, and the shared `DNG_G_callfield_areachange_dooropen` tests only its own arguments. 172's `door_0002` asks a yes/no question (`MES_D04_06_e02_001`) before the last room's fight. 165's `door_0005` is the one lock (above) |

Related: 164's draft waypoint at `collision_026` (row 16, after `0x3c1d`) is consistent with the script. `c026` turns
the party back while `0x2b21` is off. `0x2b21` is set only by 164's `door_0003`, which sets `0x3c1d` with it
(`--script-calls`). So the draft stands and its row window is right. Whether `O` reaches it is still a by-ear check.

**What opens a lock or a lift (`opensWith`).** `MechanismGate` runs a lock's or a lift's function once for every
on/off mix of the flags, items and quests it tests. It keeps the smallest mixes that reach an opening helper
(`DNG_G_Dooropen*`, `DNG_G_callfield*`, `DNG_G_D4elevater`). A flag is on when `BitGet` gives 1, an item when
`GetBagItem` gives 1, and a quest when `Quest_GetStatus` gives 2. Every other call gives nothing, read as 0 or false:
no enemy near, and a question answered with its first choice. So 168's `door_0002`, behind a question and battle 835,
reads `[[]]` (needs nothing); that a fight or a "no" is no gate is that assumption's, not the script's
`[NEEDS VERIFICATION]`. `null` means unread: a lock by side, a test held in the script's own lower-case function, more
than 8 needs, a run that loops, a `JCMP` or a test of a value an opcode it doesn't model wrote, or no mix reaching a
known opener. The last is why it never claims a door never opens: 212's `door4` opens through
`DNG_G_SlideDoor_mayadoor`, which the gate doesn't know. That `PREPCALLK` puts `this` in `arg3`, that a `CALL` with
`arg0` 255 keeps no result, and what `LOADBOOL`, `DLOAD` and `DMOVE` write are read from the scripts, as
`ScriptCallArgs` reads them, not from `sqvm.cpp`: `[NEEDS VERIFICATION]`. The gate agrees with the hand readings
above: 165 `door_0005` `[["0x2b30"], ["0x2b32"]]`, 158 `door_0016`/`_0017` `[["quest 3"], ["quest 6"]]`, the lifts on
164, 165 and 168 `[["0x2b3c"]]`. The mechanisms also list the flags a function turns off (`clears`), so
`gather_pos_003` now shows `0x2b54`.

**Large maps (#2035).** Since #2035 the route search closes up to every cell a navmesh file holds
(`PathFinder.DefaultMaxVisited`, 4,194,304), which is also the most a navmesh file can hold (`NavMeshFile.MaxCells`).
The largest world-model map, `f_0006_003`, has 2,151,229 cells and map 168 730,292. `large` now flags only a map past
that bound, so it is in effect retired: the parser can't read a bigger one. `GuidanceReportTests` holds both. The route check
on map 168 finds routes from 12 of its 14 arrivals for every dungeon row; the other two stand on islands 3 and 4.

## Steps

.NET SDK 9.0.319, 2026-12-18, from the repository root. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256
matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 9-18 f_0153_001
   f_0153_002 f_0153_003 f_0153_004 f_0153_009 f_0153_010 f_0153_011 f_0153_012 f_0153_013 f_0153_014 f_0153_016
   f_0153_017 f_0153_021 f_0001_001 f_0001_002 f_0001_003 --out routes.md` (about 4 minutes): the route check's lines
   quoted above. Which arrival fails was read with a local, uncommitted print of each arrival's answer in
   `ObjectiveRouteCheck.Check`, so the per-arrival claims (which arrival reaches what) don't reproduce from the
   committed tool alone [NEEDS VERIFICATION].
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` (about 5 minutes) writes `floor`
   and `floorTop` and the report.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` prints the lines and
   `chapter 2:` counts.
4. `dotnet test tests/Metaphor.Features.Field.Tests --filter "FieldMarkersTests|GuidanceReportTests"`.
5. 2026-12-20 (#2224), same SDK and build: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk
   --objective-routes 9-18 f_0153_014 --out <file>`: rows 16 and 17 and dungeon rows 21 and 22 route from 4 of 4
   arrivals; with the check's planner given no crossings (a local, uncommitted edit), 2 of 4.

2026-12-20 (the script facts), same SDK and build:

5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk door/door_0153_010
   door_0005`, and likewise `npc/npc_D04_10_01 talk01`, `gimmick/gimmick_0153_013 gimmick_035 b2 barrier setup
   DNG_G_D4elevater`, `gather/gather_0153_013 gather_pos_003`, `door/door_0153_013 door_0002`,
   `collision/f_0153_013 c023`, `door/door_0153_003 door_0016 door_0017 checkQuest_debugInfo`,
   `door/door_0153_004 door_0001 door_0004`, `collision/f_0153_009 c026`, `door/door_0156_002 door4`, and each
   by-ear door's function.
6. `... --script-calls base.cpk BitOn,BitOff 0x2b55,0x2b54,0x2b3c,0x2b30,0x2b32,0x2b04,0x2b3a,0x2b21` (each flag's
   only setters), and `... --script-calls base.cpk "*" 159,168` (every call naming map 159 or 168; about a minute each).
7. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --mechanisms base.cpk`, then `--guidance-report`;
   `dotnet test tests/Metaphor.Features.Field.Tests --filter
   "MechanismGateTests|ScriptDumpRunTests|DungeonMechanismsTests|GuidanceReportTests"`.
