# A side-dungeon quest with no boss door of its own ends at a floor volume, chest, gather point or enemy count, and its turn-in is a follower's rank-up or none

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry`
  over `base.cpk`), joined with the repository's generated world model and people files
- **Sources:** [`squirrel-3-set-and-get-2026-12-21.md`](../raw-sources/squirrel-3-set-and-get-2026-12-21.md) (the
  `_OP_SET` opcode the rank table uses); builds on
  [`side-dungeon-entrances-and-ends-static.md`](side-dungeon-entrances-and-ends-static.md) (the boss doors),
  [`side-quests-static.md`](side-quests-static.md) (starts and ends) and
  [`optional-side-dungeons-static.md`](optional-side-dungeons-static.md) (the quest loops)
- **Functions:** none

`field-geometry --quests` now writes three more lists into `data/quests/quests.json` (#2434, #2435): `floorEnds`, where
9 quests with no boss door of their own end on their floor; `turnIns`, how 10 quests with no turn-in talk end; and
`clerks`, the 2 people whose talk opens the bounty board.

## Evidence

All of it is read from the scripts' calls and constants; none of it has been seen in the game.

**Floor ends (#2434).** A floor is a field of the quest's dungeon other than its entrance (same group, same tens). On 9
floors the scripts name a quest of that dungeon beside an end event, in four ways. "Things" are the world model's
placed things the end stands at (`floorEnds[].things`):

| Floor | Quest | Kind | Read from | Things |
|---|---|---|---|---|
| `f_0170_022` | 16 | spawns | `init/fini_0170_022 pre_fadein_init`: after `Quest_GetStatus(0x10)`, six `FldSaveEntryEnemyCheckScript_Register(0xb…0x10, 6…1)`, each followed by `addEnemy_quest_16`, which adds enemy rows 2734 to 2781 | 8 enemy spawns |
| `f_0171_002` | 60 | gather | after `Quest_GetStatus(0x3c)`, `FldSaveEntryGimmickDestination_Register(5, 0x1e8…0x1ee)`; `gather/gather_0171_002 gather_pos_001…007` each pass one row to `GetKeyItem_Quest060`, which calls `GetBagItem(0x5014)`, an event and `DNG_G_callbattle(0x20c)` | 7 gather points |
| `f_0172_002` | 112 | spawns | as 16's, entries 0x15 to 0x17, `addEnemy_quest_112` | 4 enemy spawns |
| `f_0177_002` | 99 | volume | `collision/f_0177_002 c000` calls `QuestDungeonBossDragon` with the 6-cell array `[99, …, 623, …]` | `collision_000` |
| `f_0178_012` | 98 | volume | the same, `[98, …, 622, …]` | `collision_000` |
| `f_0178_042` | 97 | volume | the same, `[97, …, 621, …]` | `collision_000` |
| `f_0179_012` | 134 | spawns | as 16's, entries 0x1f to 0x21, `addEnemy_quest_134` | 5 enemy spawns |
| `f_0182_032` | 18 | chest | after `Quest_GetStatus(0x12)`, `BitOn(0x337e)` and `FldSaveEntryGimmickDestination_Register(2, 0x85)`: chest row 133, the floor's `tbox_015`, whose function calls `callEvent_tbox(…, q12_004_004, 0x134, 0x85)` | `tbox_015` |
| `f_0186_002` | 120 | chest | after `Quest_GetStatus(0x78)`, `Register(2, 0x97)`: chest row 151, `tbox_003`, whose `callEvent_tbox` passes battle 344 and row 0x97 | `tbox_003` |

- **Spawns:** in `entry/entry_<floor>`, the entry with the largest count (`entry_11`, `entry_21`, `entry_31`) calls
  `callBossBattle` (`FldEnemyKillWithinTargetRange`, `SeqCallEvent`, `DNG_G_callbattle`); the others print progress.
  So the bounty's battle comes after a count of the added enemies; that the count is kills, and which spawn the battle
  starts at, is [NEEDS VERIFICATION].
- **Volumes:** each floor's init turns on the volume's `requires` flag (`0x3300`, `0x3301`, `0x3302`) when
  `Quest_GetStatus` of its quest is 2. The floor's boss door fights quests 40, 41 and 42's battles, so 97 to 99 end at
  this volume instead. Control: `--script-calls base.cpk QuestDungeonBossDragon` finds only these 3 functions.
- **Quest 18:** `tbox_019` on the same floor asks a question, runs `scriptEvent_q12_004_002` and
  `DNG_G_callbattle(0x1fb)`, then `q12_004_003`; the init reads its use state. So the end is likely `tbox_019`'s battle
  first, then `tbox_015`'s event; the generator records only the registered chest, and the order is
  [NEEDS VERIFICATION].
- **Quest 120:** `tbox_003` stands on an island of the walk data (side-quests note, #2426); the sweep's walk to it
  fails (below).

`QuestFloorEnds` (`tools/Metaphor.FieldGeometry`) keeps, in each floor's `init/` functions, the last constant
`Quest_GetStatus` before each call: a register of kind 2 is a chest row (`ChestTable`), of kind 5 a gather row, and a
call to a function of the same script that adds enemy rows (`FldSaveEntryEnemyCheckScript_AddEnemyTableNo`) gives the
spawns (`EnemyPlacementTable`). Quests 8, 88, 89 and 113's floors have a boss door of their own and no other end.

**Turn-ins (#2435).**

- **Follower quests 8, 18, 27, 88, 89 and 113.** The follower scripts (first `npc/00_Follower_Status`) hold
  `followerStatusGetRankParamArray(follower, rank)`: for each pair of constants it compares, it sets slot 0 of its array
  (opcode 13, `_OP_SET`, raw source) to a quest. Follower 14 rank 0 is quest 8, 12/0 is 18, 2/5 is 27, 5/0 is 88, 7/0
  is 89 and 7/6 is 113; these match the quests' `giver.follower` (27 isn't a side dungeon's). Each `f<n>_RankUp_Check`
  reads that quest's state and tests it against 2. No script calls `Quest_SetState_Completed`, `REPORT_QUEST` or
  `Quest_Clear` with these quests. So the quest is the follower's rank requirement and ends at the rank-up talk; that the
  rank-up completes it is [NEEDS VERIFICATION].
- **Quests 97 to 100 (type 6).** `COMMON/event/script/event_quest.cnut` `TOWER_RtoD_*` set them ready; no script reports
  them, and their `quests.json` rows carry no money or reward (read from `QuestID.bin`; what type 6 means is
[NEEDS VERIFICATION]). Recorded as `event`: nothing takes them in
  [NEEDS VERIFICATION]. `npc/npc_NEWS` reads 97's state.

**The bounty clerk (#2435).** `data/people/placements.json` runs `npc_BARRACK`'s `talk01` for two people:
`npc_0011_007_BARRACK_01` (`f_0011_007`, the capital's, in `data/fields/released-fields.txt`) and
`npc_0015_007_BARRACK_01_01` (`f_0015_007`, map 55, not in that list). `talk01` ends at `barrack_ui_open()` on every path but one; its map-id branches (26
and 5) change only messages, and its npc-id branch only the shop camera. At a story stop it clears bounties 10, 16, 21,
63, 14, 134, 112, 46 and 80 in state 3 directly. No script calls `barrack_01` to `barrack_10`, so the board is likely to
call them by name [NEEDS VERIFICATION]. So either clerk opens the same board; the walk keeps the capital's.

**Guide and walk.** With `objectiveSideDungeons` on and the quest accepted, `SideDungeonGuide` leads on these floors to
the end's thing nearest the player, after the floor's own boss door. It reads no opened-chest, gathered or defeated
state, so a used thing stays the nearest [NEEDS VERIFICATION by ear]. The walk tool's quest loops walk the end leg to
the nearest thing from the leg's start: the volume with its `requires` dropped (the fixture's quest is accepted), else a
stand-in to confirm by (a gimmick at a chest or gather point, an enemy to stun at a spawn). A follower's or event's
turn-in is skipped with its reason.

The sweep (Steps 5): the floor's end is reached for 16, 60, 112, 134, 18, 97, 98 and 99, not for 120 (O pressed 40
times without arriving); loops 18 and 89 go round. Legs reached went from 48 of 100 to 56 of 92: the 8 skipped turn-ins
no longer count as legs.

## Steps

.NET SDK 9.0, 2026-12-21; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --quests base.cpk` writes `floorEnds`, `turnIns`
   and `clerks` into `data/quests/quests.json`.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-calls base.cpk '*' > out/q/allcalls.txt`
   (console only, game code), then `grep -E '^(init/fini_0170_022|entry/entry_0170_022|gather/gather_0171_002|tbox/tbox_0182_032|init/fini_0182_032|collision/f_0178_042) '
   out/q/allcalls.txt` and the same for the other floors.
3. `--script-calls base.cpk QuestDungeonBossDragon` (the control), `--script-calls base.cpk
   Quest_SetState_Completed,REPORT_QUEST,Quest_Clear,Quest_SetState_ReadyToDebrief`, and `--script-dump base.cpk
   npc/00_Follower_Status followerStatusGetRankParamArray` (opcode 2 loads, 15 compares, 13 sets).
4. `--script-dump base.cpk npc/npc_BARRACK talk01`; the clerks are the `people` rows of `data/people/placements.json`
   whose `talkScript` is `npc_BARRACK`; `grep -E 'f_00(11|15)_007' data/fields/released-fields.txt` shows which is
   released. The type-6 rows: `jq '.quests[] | select(.type == 6) | {id, rewards}' data/quests/quests.json`.
5. Walks: `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/1870 --out out/sf`, then
   `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json --out
   docs/contributors/reference/field-walk-coverage.md`.
