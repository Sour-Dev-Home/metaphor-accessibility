# The mine's way runs through a rest menu and a boss door that moves the player, and its timed run ends at a camp bed

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline: field scripts disassembled with our Squirrel reader, and
  walks of the mod over our fake game (`tools/Metaphor.FieldWalk`). Nothing here was seen in the running game
- **Sources:** none, see Steps; builds on
  [`rest-area-menu-is-a-masked-talk-choice-static.md`](rest-area-menu-is-a-masked-talk-choice-static.md),
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md),
  [`field-action-spots-join-areas-static.md`](field-action-spots-join-areas-static.md) and
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md)
- **Functions:** none

For #627 and #1871. The scripts and the walk agree on one way through the mine, maps 139 to 147. Two steps on it have no
way on in `data/fields/maps/`: the rest area's menu, and map 144's boss door, whose script puts the player past it. A
walk that works in the fake game doesn't prove the way in the real one.

## Evidence

In story order. "Walk" is what the mod led the simulated player through.

| Map | Read in the scripts | Walk |
| --- | --- | --- |
| 139 | `day_06_hiru` loads it at position 1; `c007` leads to 140 | Works from arrival 0, where the story starts: the map's `.pos` file has no position 1, and on the first visit `fini_0151_001`'s `post_fadein_init` places the player at (0, -21, 0), facing -90, and walks them on |
| 140, 141, 58, 142 | Ways on by volume and door | Works. Guidance on 141 is part of the way unless `routeGapBridges` is on |
| 143, 144 | Jumps `in_1`, `in_5`; then `in_1`, `in_6` | Works with `routeCrossings`; with every setting at its default the walk stops at 144's `in_1` |
| 499, rest area | The menu's last row loads map 144, position 5 | The mod says "Use the rest menu"; the walk takes the way out without moving through the menu. The fake game stays in free roam here: whether O speaks while the real menu is open is `[NEEDS VERIFICATION]` |
| 144, `door_0001` | Asks first. Going on sets `0x2a03`, plays `e03_016_005`, battle 813 and `e03_016_007`, calls `FldSetPlayerPos(4)` and sets `0x1172` | Works; the fight and the choice aren't simulated |
| 145 | `e_1` sets `0x3c13` and leaves the player near (-11837, 518, -595); `e_4` (after battle 620) or `e_2` sets `0x3c14`; `e_2` loads map 146 | Works from `e_1`, from where its scene leaves the player and from `e_4` |
| 146, timed run | `e_20` sets `0x2a05`, plays `e03_016_003m` and calls the calendar | Works from arrival 0; the timer isn't simulated |
| 147, camp | `day_06_yoru` loads it at position 0; the `GoingtoBed` volume asks, then calls the calendar | The mod leads to the bed and a confirm there sets it off; the question isn't simulated |

So the boss fight at `door_0001` comes before map 145 and the timed run on 146.

**Map 145's `c_1` and `c_2` are walls that close the way back, not the way on.** Both `.gmk` records name model
`o_9901_433` (raw type `0x01b126ad`, read as in
[`world-model-objects-classified-static.md`](world-model-objects-classified-static.md)). Its model node and its collision
file (`.DCL`) are called `eventlock_col`: a box 100 thick, 1,000 tall and 1,000 wide. Its first motion holds the box 10,000
units below its place, its second at its place. The scripts play the second (`DNG_G_AnimChange(…, 1)`) after `e_1` and the
first after `e_4`'s battle, so the walls stand from the first scene until that battle is won.

- `c_1` stands at (-10959, 242, -796), turned 30°; `c_2` at (-11525, 325, -1269), turned 65°. Both are behind the place where
  `e_1` leaves the player, (-11837, 518, -595).
- The walk from `e_1` passes through `c_1`'s place before it comes by there, and through neither from there to map 146. So
  they can't block the way on. That the walls stop the player in the game, and what a save loaded between the two
  scenes does, is `[NEEDS VERIFICATION]`. The fake game has no such walls.

Not known: whether a prompt volume is taken before a person within reach, as the fake game has it `[NEEDS VERIFICATION]`.
The questions on the way are in [`mine-questions-and-prompts-static.md`](mine-questions-and-prompts-static.md).

**With door states (#2098).** The fake game now gives each door the state the mod reads (#2056), so with `shutDoors` on
the walk from map 140 (step 4, `0x3c12`) hears "Shut door ahead" some 900 units before `door_0001`. The walk from map 144's arrival 9, which
ran out of time in front of that door, gets through in 75 s (step 7) now that the player confirms again at the next bumps.

## Steps

.NET SDK 9.0, 2026-12-16. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` the mine's scripts under
   `COMMON/field/source/script/` (`collision/f_0151_00{1..9}.cnut`, `door/door_0151_006.cnut`, `init/fini_0151_*.cnut`) and
   `COMMON/scheduler/script/schedule_01_06.cnut`, output outside the repository.
2. Read the named functions' literals and calls in order with the reader in `src/Metaphor.Core` (a throwaway program).
3. Story events: [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md), steps 1 and 2.
4. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- flag 0x3c12 --events out/sf/story-events.json --field
   routeCrossings` (also `0x3c11`, `0x3c13`, and `--field ""` for the defaults).
5. Maps 145 from `e_1`'s scene and from `e_4`, 146 and 147 have no stage of their own: a throwaway program started
   `VirtualField` there in story row 7, with every dungeon flag from `0x3c0c` up to the one given and these flags set, all
   four of `routeCrossings`, `shutDoors`, `guidanceResume` and `routeGapBridges` on, then all off:

   | From | Dungeon flag | Also set | Goal |
   | --- | --- | --- | --- |
   | 145 (-11837, 518, -595) | `0x3c13` | `0x2a16`, `0x2903` | `0x3c14` |
   | 145 (-12556, 744, 1068) | `0x3c14` | `0x2a16`, `0x2a04` | `0x3c15` |
   | 146, arrival 0 | `0x3c15` | `0x2a16`, `0x2a04` | `0x2a05` |
   | 147, arrival 0 | `0x3c15` | `0x2a16`, `0x2a04`, `0x2a05` | `0x1909` |
6. `c_1` and `c_2`: extracted `layout/gimmick/f_0151_007.gmk`, `COMMON/model/field/object/o_9901_433_00.GMD` and
   `COMMON/model/field/collision/o_9901_433_00.DCL`, and read their names and floats with `xxd`. Then compared the
   positions of step 4's `0x3c13` walk (`--transcript`) with each box, widened by the body's 50 units.
7. Map 144, arrival 9: a throwaway program ran the `0x3c12` stage with `Start` set to `World.Arrivals(144)[9]`,
   `routeCrossings` and `shutDoors` on, before and after #2098.
