# Dungeon stages a gimmick, a battle, a count of talks or a stealth section ends are planned and walked

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline: field scripts read with our Squirrel reader
  (`tools/Metaphor.StoryFlags --events`, `tools/Metaphor.FieldGeometry --script-dump` and `--script-calls`), and walks
  of the mod over our fake game (`tools/Metaphor.FieldWalk`). Nothing here was seen in the running game
- **Sources:** none, see Steps; builds on
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md),
  [`dungeon-mechanisms-static.md`](dungeon-mechanisms-static.md),
  [`stealth-section-discover-script-static.md`](stealth-section-discover-script-static.md),
  [`chapter5-story-steps-static.md`](chapter5-story-steps-static.md) and
  [`chapter8-story-steps-static.md`](chapter8-story-steps-static.md)
- **Functions:** none

For #2397 (part of #1871). Of the 71 dungeon flags the sweep walks, 16 stages had no walk (71, less 53 with a field
walk and 2 that end on the arrival before them). Five of them end by a gimmick, a helper a gimmick calls, or an entry
script's battle, which the story events now place: two walk to a gimmick (`0x3c34`, `0x3c50`), one to its battle's map
(`0x3c4f`), one ends on the arrival before it (`0x3c3b`), and one battle waits for three levers (`0x3c3c`). Dungeon
flags reached went from 52 to 55 of 71, and stages with a field walk from 53 to 56. The capital's dungeon (D11, flags
`0x3c54` to `0x3c5f`, #2377) had none: its stages were all walked or reached on arrival before this change.

The follow-ups (still #2397) plan the stages whose ending event needs flags that other things set: a battle that waits
for three levers (`0x3c3c`), a count of four talks (`0x3c40`) and the warship's three stealth sections (maps 212, 215
and 217). Each is now planned as a walk to every setter in turn, then to the ending event; with them `0x3c42` gets a
start and a walk too. This is planning, not reaching: stages with a field walk went from 56 to 62, but dungeon flags
reached stayed at 55 of 71, as the mod's guidance leads to the row's marker, not to a lever, a person or an enemy, so
the follow-the-mod player stops on the way to the first of them. Only a by-hand run of the route player (step 9)
walks `0x3c3c` through to its battle; the sweep doesn't run it. `0x3c50` and `0x3c38` stay as below, with their
causes.

## Evidence

**What sets each stage's next flag.** A stage is the time its dungeon flag is the top one; it ends at the event that
sets the next (`StageWalks`). For each stage with no walk, `story-events.json` names what sets the next flag:

| Stage | Next flag | Set by | Now |
|---|---|---|---|
| `0x3c34` | `0x3c35` | `gimmick_0155_005`'s `suimencheck`, which levers `s_1` to `s_6` (map 187) call | walked to the nearest lever: reached |
| `0x3c38` | `0x3c39` | no script sets it with a constant | no walk |
| `0x3c3b` | `0x3c3c` | `entry_0155_007`'s `e_1`, a battle on map 189 | reached on the arrival at map 189 |
| `0x3c3c` | `0x3c3d` | `entry_0155_007`'s `e_end`, a battle that needs `0x2d30` to `0x2d32` (levers `s_3`, `s_2`, `s_6`) | no walk |
| `0x3c40` | `0x3c41` | `DNG_G_D7_NPC_TALKEDEVENT`, once the four `npc_D07_02_0<n>_2` talks have set `0x2e43` to `0x2e46` | no walk |
| `0x3c41`, `0x3c44`, `0x3c45` | `0x3c42`, `0x3c45`, `0x3c46` | `DNG_G_D7_<n>_EN_END` or `_H_END`, through `DNG_G_EnemyBreak_Sneak` once every enemy of the stealth section is stunned | no walk |
| `0x3c4f` | `0x3c50` | `entry_0157_006`'s `foe_hit_8`, a battle on map 208 | walked from map 207 to 208: reached |
| `0x3c50` | `0x3c51` | `gimmick_0157_005`'s `s_1`, a `.gmk` record on map 207 | walked: failed, see below |

The other six stages with no walk end at a calendar step or where no way on leads (`0x3c0d`, `0x3c10`, `0x3c15`,
`0x3c19`: a row no field event ends comes first; `0x3c24` and `0x3c42`: no way on the world model places), as before.

**Gimmicks.** A gimmick script's function named as a `.gmk` record of its field was already an event (`object`
`gimmick`, [story events, item 11](story-events-from-scripts-static.md)). The walk now places it on that record: the
world model's `objects` with `source` `.gmk` are gimmicks, used by a confirm within 300 units, after any door or person
in reach. That the game takes the record's function on a confirm there, and at what distance, is `[NEEDS VERIFICATION]`.

**Helpers the gimmicks call.** `suimencheck` counts the flags `0x2d41` to `0x2d46` it reads with `BitGet`; at two, four
and six it sets `0x2d58`, `0x2d59`, then `0x2d5a` with `0x3c35`. Each lever sets its own flag through
`FldGmcGetExcelData_Flag` (a value the reader can't follow) and calls `suimencheck` (`--script-calls ... suimencheck`:
`s_1` to `s_6`). The reader now places a gimmick script's helper on every gimmick record of the same script that calls it
(`names`, as a volume's collision names). The walk takes the nearest lever as setting `0x3c35`: the five others are
assumed, as an event's needs are assumed at a stage's start.

**Battles.** `fini_0155_007` registers `e_1` with `FldEntryEnemyCheckScript_Register` and adds enemy table numbers 1174
to 1176 (`FldEntryEnemyCheckScript_AddEnemyTableNo`); `fini_0157_006` passes `FldEnemyGetUidByTableNo(1564)` with
`foe_hit_8`. Which spawns those table numbers are is `[NEEDS VERIFICATION]`
([stealth sections](stealth-section-discover-script-static.md)), so only the map places a battle. A function of a field's
`entry/entry_*` script that sets a dungeon flag is a `battle` record: three on this build (`e_1`, `e_end`, `foe_hit_8`).
The fake game takes it as fought and won on arrival at its map, and the walk goes there. Its other functions (the
stealth sections' `Hakken<n>` and `Break<n>`) set no dungeon flag and stay out: a walk avoids a fight it needn't win.

**Battles that wait for gimmicks.** `e_end` needs the three levers' flags. A stage's walk now goes, in legs, to each
thing (a walk-in or a confirm) that sets a flag its ending event needs and its start hasn't, each time the nearest left
(fewest map crossings, then the straight distance on the map), then to the ending event. A need nothing placed sets is
taken as set, as before. On map 189 that is `s_2`, `s_6`, then `s_3` from the arrival, then `e_end`, taken as won on
the arrival its last leg starts with. Each leg starts where the one before stopped, with the flags it left; the
stage's time and presses are the legs' sum.

**Battles the levers start.** Each lever sets `0x2d4a` and won't run while it is set (`needsOff`), and registers a
battle with `FldEntryEnemyCheckScript_Register`: `s_3` `e_2`, `s_2` `e_3`, `s_6` `e_4`, whose blocks clear `0x2d4a`
(`clears`). `post_fadein_init` sets `0x2d4a` too, and `e_1` clears it. The reader now reads a call's first argument
when it is a string, and story events carry the battles a block's function registers (`registers`). The walk takes a
registered battle as fought and won right after the event that registers it, applies a won battle's clears (only a
battle's: other blocks' clears are not applied, as before), and fights a battle on arrival after the map's entry
scripts. Which enemies start it and whether the player can slip past are `[NEEDS VERIFICATION]`.

**Counted talks.** `DNG_G_D7_NPC_TALKEDEVENT` sets the flag its talk passes (`0x2e43` to `0x2e46`), then, once all four
are set, sets counter `0xeb` to 3, `0x2e62` and `0x3c41`: its block needs the four flags. Each of the four
`npc_D07_02_0<n>_2` scripts' `talk01` calls it. The reader now places an NPC script's helper that its talk calls on
that talk, as it does a gimmick script's (`calledBy`), and the walk takes a talk as a confirm on the person the world
model places by the talk's NPC names (`npc_000` to `npc_003` on map 212). A helper runs after the function that calls
it, so the fourth talk sets its own flag and then finds all four. The stage's legs are the three other people,
nearest first; the ending event is the fourth.

**Stealth sections.** A sneak section's start registers each enemy with `DNG_G_EnemySetUp_Sneak(Hakken<n>,
Break<n>, <table no>)` and sets counter `0xeb` to their number; an enemy's `Break<n>`, in the field's entry script,
calls `DNG_G_EnemyBreak_Sneak(<table no>, <flag>, ...)`, which sets that flag and counts down; at zero the section's
`EN_END` sets its end flags ([stealth sections](stealth-section-discover-script-static.md)). `--stealth` now adds each
section's `count` and `enemies` to `data/fields/stealth-sections.json`: 3, 7 and 8, each count the number of enemies
its start registers. The walk places each enemy at its spawn (`field-enemies.json`), takes a confirm within a person's
reach while the section is under way as a stun that sets the enemy's flag, and the stun that completes the count sets
the section's end flags. That the enemy stands at its spawn, and is stunned from any side, is `[NEEDS VERIFICATION]`:
the game has the player stun it from behind. Map 215's `e_2` volume swaps two enemies (`Hakken7`, `Hakken8` for `5`,
`6`) and map 217's one (`Hakken4` for `9`, the same spawn); the walk visits the start's.

**The warship's stage order moved.** With the stuns placed, the stages follow the order the walk meets their events:
map 216's `post_fadein_init` sets `0x3c47` before map 217's section, whose last stun sets `0x3c46`. So `0x3c45`'s stage
now ends at map 216's entry, `0x3c47`'s walks map 217's section, and `0x3c46`'s goes on to map 220's `e_1` (`0x3c48`).
Which of `0x3c46` and `0x3c47` the game sets first is `[NEEDS VERIFICATION]`.

**Enemy table numbers are placement rows.** A script's enemy table number reads as the index of a row of
`f_0000_000.enmtbl` ([field enemies](field-enemies-static.md)): every number these scripts register names a row of
the registering field. The three sections' 21 registrations (`0x521` to `0x53c`) land on `f_0156_002`, `_005` and
`_007`; map 189's battles' (`0x496` to `0x498`, `0x49e` to `0x4a2`, `0x4a5`, `0x4a6`, `0x4a8`) on `f_0155_007`;
`foe_hit_8`'s 1564 on `f_0157_006`'s spawn 8. The section's numbers skip the rows between them, which are other
fields' (`0x522` is `f_0155_007`'s, `0x525` to `0x527` `f_0156_000`'s). That the game reads the number so is
`[NEEDS VERIFICATION]`, since nothing here watched it.

**One event, several flags.** Map 187's `e_1` sets `0x3c32` to `0x3c34` together, and map 186's lever `s_1` sets
`0x3c33` as well, once its own `0x2d1b` is clear. With gimmicks placed, `0x3c33`'s stage chose the lever (its needs met,
where `e_1`'s own `0x2d1e` was already set) and the stages fell out of order. A stage now ends at the event that ended
the one before when that event sets the next flag too.

**Not walked, and why.** The coverage table's reason names the next flag's setters when no map's thing runs them, or
says no script sets it with a constant. A walked stage that fails on a leg says which: `on the way to s_2 (0x2d31)`.

**`0x3c50`: the walk starts in a pocket of map 208.** Map 207's lift `ele_1` calls `DNG_G_SlideDoorWarp_ele_D8(0x42,
0xd0, 0x5, 0x2fb3)`, whose `DNG_G_callfield_eventend` loads map 208 at position 5. The world model reads a position as
the field's arrival of that index, so the stage before ends at arrival 5, (11904, 5, -957), in area 5, which
`data/fields/guidance-report.json` already lists as an island ("areas 5 (10565 cells, arrivals 5): 1 exits; joined by
none found"); its one way on, `w_7`, leads to map 210. From there the mod's guidance says "No full path found, guiding
part of the way" toward map 208's lift at z -12325, across the break, and the player bumps at its edge (z -3350) until
it gives up. So the cause is where the walk puts the player, not the guidance: the battle's enemy (table 1564,
spawn 8 at (9350, -12325)) and map 208's own `ele_1` stand in area 3, by arrival 3, so the lift likely lands there,
and the position read as an arrival index is `[NEEDS VERIFICATION]` for these lifts. From arrival 5 a way round may
exist (`w_7` to map 210, whose lift `ele_1` leads to 207; whether the one reaches the other on 210 wasn't checked);
that the guidance doesn't look for one is a second-order question, not filed.

**`0x3c38`: no script sets `0x3c39`.** No field or event file holds `0x3c39` as a 32-bit constant (a byte search of the
4,558 extracted files finds it only in `ItemConsumable.TBL`), and map 187's computed sets name other flags: `e_4`'s
loop sets `0x2d70` to `0x2d80` (`0x2d6f` plus 1 to 17), and `obj_0155_005`'s `breakthrough` `0x2d6f` plus its
argument. `e_4` then loads map 188, whose entry sets `0x3c3a`: the dungeon seems to skip `0x3c39`, and the stage after
(`0x3c39`, walked 187 to 188) covers that way.

**The objective key follows the needs (#2410, testing `field.objectiveNeeds`).** `Metaphor.FieldWalk needs` writes
`data/fields/stage-needs.json` from the walk's own plans (levers and talks: the legs, and the ending talk) and from
`stealth-sections.json` (sneak enemies, at their spawns). Each row is a map, the flags that bound it and the things with
the flag each sets: a stage's dungeon flag and the next for levers and talks, the section's own flags for sneak enemies,
whose bounds don't rest on the warship's uncertain stage order. O leads to the nearest thing whose flag is clear, by
straight ground distance, and counts the clear flags, so it needs no read of counter `0xeb`. That each flag reads set in
game once its thing is done, and that a patrolling enemy stays near its spawn, is `[NEEDS VERIFICATION]`. Map 189 has
`0x3c3c`'s three levers; map 212 `0x3c40`'s four people and the first section's three enemies; maps 215 and 217 the
other sections' seven and eight.

**Decks no route joins (#2413).** On maps 212, 215 and 217 the arrivals and the stealth sections' enemies stand on
different decks (y 0 to 191 against -381 or -574), and `GroundRoute` over the walk graph finds no route from the arrival
to an enemy (`flag 0x3c41` and `0x3c44 --player route`, and from (0, 0, 0) on map 217). Control: the same search from
map 212's lower floor, at (-662, -381, 688), finds a route to each of its three enemies. On map 212 the three doors
that load it land on arrivals 0 to 2 (area 1); every `gaps` row from area 1 to area 2 in `f_0156_002.json` is
`crossable: false` and rises 384, and none of its `doors`, `volumes` or `crossings` (two, both inside area 2) has one end
on each (no ladder there, [ladders](ladders-join-the-warship-decks-static.md)). `--script-dump base.cpk
door/door_0156_002 door4` calls `DNG_G_SlideDoor_mayadoor` and no warp; `door1` and `door3` of that script, the control,
call `DNG_G_SlideDoorWarp_mayadoor`. So neither the mod nor the route player has a way down from the arrival. How the
player gets down in game is `[NEEDS VERIFICATION]`.

**`0x3c41`'s walk starts off the floor.** It starts where the talk stage ended, the walk's approach point for `npc_000`
(y -288, the walkable cell nearest a person standing at -380). `GroundRoute` finds routes to that point from the lower
floor and none from it, so the walk can't leave. The needs table therefore places a person where they stand, not at the
approach point.

**Sweep with the needs guidance (#2410).** Same command as step 9, with `objectiveNeeds` now among the sweep's settings:
dungeon flags reached 55 then 56 of 71, with a field walk 52 then 53 of 62; rows reached by a walk 31 of 94, in
simulation 59 of 60, and ways on 295 of 314, unchanged. `0x3c3c` is reached (40.3 s, 3 presses of O). `0x3c40` stops on
the way to `npc_002` (the deck split, #2413), `0x3c41` on the way to `enemy_003` (the walk's start, above) and `0x3c44`
on the way to `enemy_002` (the deck split).

## Steps

.NET SDK 9.0, 2026-12-20. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. Extract the scripts and tables as [story events](story-events-from-scripts-static.md) step 1 does, into
   `extracted/1870`, then `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/1870
   --out out/sf`: `events 5633`.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
   gimmick/gimmick_0155_005 suimencheck s_1` (also `entry/entry_0155_007 e_1 e_end`, `entry/entry_0157_006 foe_hit_8`,
   `init/fini_0155_007 post_fadein_init`, `init/fini_0157_006 init`), and `--script-calls base.cpk
   suimencheck,DNG_G_D7_NPC_TALKEDEVENT,DNG_G_EnemyBreak_Sneak`. Output stays on the console.
3. `jq '.events[] | select(.sets | index("0x3c39"))' out/sf/story-events.json` gives nothing; the same for the other
   next flags gives the table's setters.
4. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json --out
   docs/contributors/reference/field-walk-coverage.md`, before and after the change: rows reached by a walk 31 of 94,
   in simulation 59 of 60, and ways on 295 of 314, both times; dungeon flags reached 52 then 55 of 71, with a field
   walk 50 of 53 then 52 of 56.
5. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- flag 0x3c50 --events out/sf/story-events.json
   --transcript` shows the guidance's "No full path found" on map 208.

The follow-ups, 2026-12-20, same build and SDK:

6. Step 1 again, then step 1's `--events` with the reader's `calledBy` and `registers`: `events 5737`. The same
   `--script-calls` for `DNG_G_EnemySetUp_Sneak,DNG_G_EnemyBreak_Sneak,FldEntryEnemyDiscoverScript_Register` and
   `--script-calls base.cpk '*'` (kept outside the repository) give the registrations and counter values above;
   `--script-dump base.cpk door/door_0157_005 DNG_G_SlideDoorWarp_ele_D8`, `collision/f_0155_005 e_4` and
   `obj/obj_0155_005 breakthrough` the lift's call and the computed sets.
7. Each table number's row: Python 3.12, a throwaway script outside the repository that reads
   `extracted/1870/COMMON/field/source/layout/enemy/f_0000_000.enmtbl` row `n` at `0x10 + n * 0x28` (field major and
   minor at `+0x8`, `+0xa`, spawn at `+0xc`); and a byte search of `extracted/1870` for `0x3c39` and `0x3c38` as
   little-endian 32-bit integers.
8. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --stealth base.cpk` writes the sections' counts and
   enemies.
9. Step 4's sweep, before and after: rows reached by a walk 31 of 94, in simulation 59 of 60, ways on 295 of 314, both
   times (rows 24 and 31 are reached in simulation by another way: a talk's calendar call, now that talks are placed);
   dungeon flags reached 55 of 71 both times; stages with a field walk 56 then 62, of which 52 reached both times.
   `flag 0x3c3c --player route` reaches it through its three legs; `flag 0x3c40 --player route` finds no route over
   map 212's ground to the first person, and the follow-the-mod player stops on the first leg of every new walk.
