# Dungeon stages a gimmick or a battle ends are walked; the warship's stealth stages stay unwalked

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

**Battles that wait for gimmicks.** `e_end` needs the three levers' flags. When the battle's map is where the stage
before arrives and its needs aren't already set, the stage has no walk and says which events set them: walking several
gimmicks in one stage is not modelled. A battle on another map is walked to that map with its needs assumed, as any
stage's ending event's are; none of this build's three is.

**One event, several flags.** Map 187's `e_1` sets `0x3c32` to `0x3c34` together, and map 186's lever `s_1` sets
`0x3c33` as well, once its own `0x2d1b` is clear. With gimmicks placed, `0x3c33`'s stage chose the lever (its needs met,
where `e_1`'s own `0x2d1e` was already set) and the stages fell out of order. A stage now ends at the event that ended
the one before when that event sets the next flag too.

**Not walked, and why.** The coverage table's reason names the next flag's setters when no map's thing runs them
(`no map's thing or entry runs what sets 0x3c41: DNG_G_D7_NPC_TALKEDEVENT`), or says no script sets it with a constant.
`0x3c50`'s walk starts at map 208's arrival from 207, as the battle is placed on the map, not at the enemy, and the mod's
guidance finds no full path from there toward row 63's marker; it fails after 40 confirms.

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
