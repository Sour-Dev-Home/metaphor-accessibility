# Every script's flag blocks become 5,044 story events with a trigger; 354 flag call sites stay unknown

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md);
  [`squirrel-3-register-writes-2026-12-09.md`](../raw-sources/squirrel-3-register-writes-2026-12-09.md); builds on
  [`script-inventory-for-the-flag-graph-static.md`](script-inventory-for-the-flag-graph-static.md)
- **Functions:** none

Steps 1 to 5 of #1870. `story-flags --events` reads all 2,191 `.cnut` scripts into one record per event: a guarded
block of a function, with the flags it needs on and off, the flags it sets and clears, its scenes, whether it moves the
calendar (`SeqCallCalendar()`) or follows a choice (`MsgRequestSelect_Ex`, `MsgGetSelectedID`), and what sets it off
and where. Flags held in a register are followed through the function, and one hop into the script's helpers; a flag
call still unnamed is an "unknown setter" at its call site, never a guess.

## Evidence

1. **Events by trigger.** 5,044 events: `call` 1,155 (a function no table names), `calendar` 585, `battle` 422,
   `entry` 358, `tbox` 318, `gimmick` 315, `walk-in` 311, `menu` 279, `gather` 272, `talk` 250, `obj` 228, `gem` 227,
   `scene` 161, `interact` 145, `hour` 8, `mob` 7, `volume` 3. A `walk-in`, `interact` or `volume` event is a
   collision function a `.hittbl` row names (kind 1, kind 2, other; kind 1 as "walked into" is
   `[NEEDS VERIFICATION]`, see [`field-prompt-volumes-are-kind-2-rows.md`](field-prompt-volumes-are-kind-2-rows.md)),
   an `interact` door event is a door script function named as a `.doortbl` row, `talk` a talk function an `.npctbl`
   names, `entry` a field's `init`, `calendar` a scheduler slot function. Folder names (`tbox`, `gimmick`, ...) mark
   objects no table here links; a `gimmick` event whose function a `.gmk` record names is linked (item 11).
2. **Tables read.** 209 `.hittbl` (the 45 `COLLIS_TABLE` of the inventory stay unread), 151 `.doortbl` with
   `DoorTable`, 164 `.npctbl` with the new `NpcTable`.
3. **`.npctbl` talk names.** Its records aren't decoded whole. In `f_0001_001.npctbl`, `grep -abo` on the names
   gives `npc_0001_001_KING_01_01` at `0xbc`, `npc_0001_001_KING_01` at `0xdc` and `0xfc`, `talk01` at `0x11c`, `talk02`
   at `0x12c`; the next record's names start at `0x70c`, `0x72c`, `0x74c` and its ten talks at `0x76c`. A record
   naming a shared script holds it second: `npc_0001_002_KING_21_01`, `npc_NEWS`, `npc_0011_001_INN_03`, then `talk02`;
   `script/npc/npc_NEWS.cnut` has `talk02`. In `f_0186_002.npctbl` the third name is `0x44` on, not `0x40`. So the
   reader takes two NPC names `0x20` apart as a record's placed NPC and script, and the talk names after them as the
   script's, until the next record. 128 talk-named functions stay unlinked: 92 in `npc_QUEST_*` scripts no `.npctbl`
   names.
4. **Register tracking.** Only `LOADINT`, `MOVE` and `DMOVE` carry a value; every register any other instruction may
   write becomes unknown, a `CALL` clears every register from its base up (every register, in a function that makes a
   closure), and nothing is known in a trap's handler (the raw source lists the writes). Where paths meet, up to four
   constants are kept: a set or clear of one of them is recorded for each (the event may set any one), and a test of
   one of several guards nothing. Across all scripts, flag calls
   whose flag the tool can't name fell from 83,737 (the graph's count before, one per script holding the call) to
   28,519.
5. **One hop into helpers.** A helper's sets and clears before its first jump or return happen at each call; a flag
   call on the helper's own parameter is named by each caller's constant argument, and `return BitGet(p)` makes the
   caller's use of the result a test. A helper the script never calls keeps its call as unknown. A helper is matched
   by name within its script, whatever object the call looks it up in.
6. **Unknown setters.** 354 distinct call sites (by function, its instructions and the call's instruction), 28,519
   across scripts: `BitOn` 126 (10,348 sites), `BitOff` 17 (1,344), `BitGet` 211 (16,827). Of those, 60 are a library
   helper's own parameter with no caller in the script, and 88 a helper's caller passing a value it can't name.
7. **Story steps.** 165 of the 168 `SNR_PROGRESS_*` flags have a setter, as the inventory found; `0x118b` still has
   none.
8. **The graph.** The chapter 1 story triggers the tool would now write differ from `data/objectives/story-triggers.json`
   in one set (`door_0153_009:door_0003` also sets `0x2b2a`, which play hasn't confirmed: `[NEEDS VERIFICATION]`)
   and one trigger's order; the data file is left as it is.
9. **Objective rows (step 4).** The objective shown is the row of the highest set flag in the field objective table
   (`MissionLine`, `MainMissionFlags.CurrentIndex`,
   [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md)), so a row ends when any
   later row's flag is set. `--rows` writes `data/objectives/row-setters.json`: for rows 1 to 28 (chapter 1, the
   released one), the next row's flag (`endedBy`) and every event that sets it, with trigger and place. All 28 rows
   have a setter. For row 24 (`0x118a`) no event sets the next flag, `0x118b`, so its setters are those of the first
   later row flag some event sets (`later`: `0x118c`); the calendar sets `0x118b` through a
   variable ([town steps](objective-town-steps-chapter-1-static.md)). Rows 16 to 18 have 7 to 9 setters each, most of them shared library functions no table
   links. The setters need 9 flags: 8 that some event sets, and `0x118b`, which none does.
10. **Validation (a).** Across all events, 26 flags are tested (needed on or off) and set by none; the file lists
    them (`testedUnset`), and `RowSettersDataTests` checks every row has a setter or an explicit unknown and every
    flag a setter needs is set or listed. The tool builds those lists to agree, so that check guards hand edits; the
    test also pins the 26 and the one unset flag, so a regenerated file that drifts fails. Against `story-triggers.json`, every trigger that sets a row's ending flag
    is one of that row's setters, and they come in row order (part of validation (b)); the calendar rows have no
    trigger there.
11. **Gimmicks by record name.** Of the 315 `gimmick` events, 230 are shared library functions (id `*:`, no field)
    and 85 belong to one field's script. A `.gmk` is the `0x10 + count × 0xa0` layout shape `LayoutRecords` reads,
    the name at a record's `+0x4` ([`world-model-objects-static.md`](world-model-objects-static.md)); for 40 of the 85
    (30 distinct field and function pairs, such as `s_1` to `s_7`, `boss`, `sekihi_1` to `sekihi_4`,
    `gimmick_002`) the field's `.gmk` has a record of the function's name, and the tool now links them (`object`
    `gimmick`, `key` the name). That the record runs that function is `[NEEDS VERIFICATION]` in game. The other 45
    stay unlinked: `setup` (6, a lifecycle name, like a field's `init`), `Break1` to `Break9` (a name every script of
    the field holds, so other scripts call it), and a few more (`endcheck`, `suimencheck`, `HAPPENING_FOLLOWER`). Of
    the 70 gimmick scripts 50 have a field `.gmk`; the one `.gmctbl` is the test field's, and
    `field/source/bin/gimmick_tbl.bin` holds only breakable kinds (`brk_*`), no function names.
12. **Quest people's talks.** The 92 talk functions of #1881 in `npc_QUEST_*` scripts stay unknown. Of the 32
    scripts, only `npc_QUEST_Arena` is a `.npctbl` script (`f_0013_010.npctbl`). The 29 numbered ones
    (`npc_QUEST_<quest>_<n>`) are named by no `.npctbl`, `.npc`, `.hourtbl` or other layout table, no field or mission
    `bin` table, and `event/Quest.dat` (which holds `eQUEST_<n>` labels); 6 of the names appear elsewhere only as a
    message file's name (`gMsgFileName`, `MsgOpen`'s argument) in `npc/hourNpcSample*.cnut` and two collision
    scripts. **Settled, 2026-12-09:** `COMMON/init/data/QuestNpcLayout.bin` (not in this item's search) names every
    quest script with its talks and map id, and the "bare `npc_`" was a pattern that stopped before digits; all 92
    talks are now linked ([`quest-npcs-from-quest-npc-layout-static.md`](quest-npcs-from-quest-npc-layout-static.md)).
13. **Old layouts.** `layout_old/` holds older copies of 30 fields' `.hittbl`, all different from `layout/`'s, and
    sorted after them they replaced the current tables. The tool now skips `layout_old`; on this build the events
    come out the same, as do `row-setters.json` and the counts above.
14. **Played order (validation (b), step 6).** `story-flags --played <trail.txt> <row-setters.json>` takes a dev
    trail's `story` lines (#1598: the flags set since the last snapshot, at each scene start and map change, with
    the field and objective row), finds the new game (from row 0 until the row falls, passes the rows, or a snapshot
    is cut short, as a load does), and says where each row's ending flag was first seen. On the maintainer's one
    chapter 1 new game with a trail (2026-12-05, kept locally only), rows 1 to 4 ended in the predicted order: row 1
    (`0x1168`) at `e02_001_001m` on `f_0150_004`, a setter's field; row 2 (`0x116a`) in a map-change snapshot whose
    field was `f_0001_001`, while its one setter is a walk-in volume on `f_0001_003`, which a snapshot that late
    can't place; rows 3 and 4 (`0x116c`, `0x116e`) by calendar setters, which name no field. Two other new-game starts
    on 2026-12-05 end at most row 1, and no trail goes past row 5, so the order past row 4 is untested. The trail holds
    game text, so it isn't committed; another new-game trail re-checks these rows with step 10.

15. **Played order across sessions (validation (b), 2026-12-18).** No one trail plays a chapter from a new game, so
    `story-flags --played-pairs <row-setters.json> <first>-<last> <trail.txt>...` orders each pair of neighbouring rows
    by the trails' live stretches. It reads the `storyflag` lines (#1889) when a trail has them, else its `story` lines.
    A load (a line with `last` `load` and no `row`: `last` stays `load` until the next interaction, and the log adds
    `row` only to a live set of a row's flag), a clear of a row's flag, a falling row or a snapshot that sets more than
    three rows' flags at once ends a stretch and counts for nothing. The three: trails before #1923 tag a load with the
    last scene, and `door_0153_004`'s `door_0004` ends rows 11 to 13 at once; that no script ends more is `[NEEDS
    VERIFICATION]`, and in such old trails a load one to three rows ahead still reads as live. Over the maintainer's 8
    local trails of 2026-12-05 to 2026-12-17 (not committed: they hold game text), chapter 1 (rows 1 to 8): 4 of 7 pairs
    in order (1 to 2, 2 to 3, 3 to 4, 7 to 8), 0 out of order; 4 to 5, 5 to 6 and 6 to 7 were never seen live: the
    2026-12-15 and 2026-12-17 sessions' loads already set `0x116f` and `0x1170`, and the earlier trails stop sooner.
    Chapter 2 (rows 9 to 18): no pair seen, and 8 to 9 neither; no trail plays it live. The rows the calendar ends (3 to
    8, 10, 14, 15, 19, 21, 22, 24, 25, 27, 28) end in calendar order (day, then slot in `schedule_01_06`'s file order,
    [story order](story-order-from-scripts-static.md)); the field test `RowsTheCalendarEndsEndInCalendarOrder` holds it,
    beside the existing check against `story-triggers.json` (`EveryStoryTriggerEndingARowIsOneOfItsSettersInRowOrder`,
    rows 1 to 28). So the unplayed chapter 1 pairs are ordered statically only, by calendar slot; the next new-game
    session with the playthrough probes on closes them.

## Steps

.NET SDK 9.0, 2026-12-09; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root, with
`cpk='dotnet run --project tools/Metaphor.CpkExtract -c Release -v q --'`:

1. `$cpk list base.cpk > list.txt`, then `cut -f2 list.txt | grep -iE
   '\.(cnut|evt|mps|inc|npc|act|gmk|ght|[a-z]*tbl)$|^COMMON/event/.*\.(dat|xml)$' | xargs -d '\n' -n 300 $cpk extract
   base.cpk --out extracted/1870` extracts 4,557 files.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/1870 --out out/sf` prints
   `scripts 2191, unreadable 0; events 5044 (call 1155, ...); unknown setters 354 distinct, 28519 call sites` and
   writes `out/sf/story-events.json` (events, unknown setters, counts, and the `Flags.dat` names of the flags used,
   so it stays in `out/`).
3. Counts by call: `jq -r '.unknownSetters | group_by(.call)[] | "\(.[0].call) \(length) \(map(.scripts)|add)"'
   out/sf/story-events.json`.
4. Talk names: `LC_ALL=C grep -abo -E 'npc_[A-Za-z0-9_]+|talk[0-9]+'
   extracted/1870/COMMON/field/source/layout/npc/f_0001_001.npctbl`.
5. Rows: add `COMMON/mission/source/bin/Mission_Field_Data.bin` to step 1's paths, then `... --events extracted/1870
   --rows data/objectives/row-setters.json` also prints `tested flags no event sets: 26` and `rows 28: 28 with a
   setter, 0 unknown; needed flags 8 set, 1 unset`.
6. The graph: `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- extracted/1870/COMMON --objectives
   out/sf/story-triggers.json`, then compare its triggers with the data file's.
7. Gimmicks (item 11): the events with `jq -r '.events[] | select(.trigger=="gimmick") | .object'
   out/sf/story-events.json | sort | uniq -c` (40 `gimmick`); a record's names with `LC_ALL=C grep -aoE
   '[A-Za-z][A-Za-z0-9_]+' extracted/1870/COMMON/field/source/layout/gimmick/f_0155_002.gmk`.
8. Quest people (item 12): for each `npc_QUEST_*.cnut`, `LC_ALL=C grep -rlaw <name> extracted/` over step 1's files
   and every `COMMON/field/source/bin/*`, `COMMON/mission/source/bin/*` and `COMMON/event/Quest.dat`; then
   `LC_ALL=C grep -aoE 'npc_[A-Za-z%]{0,12}' METAPHOR.exe | sort | uniq -c`.
9. Old layouts (item 13): `cmp` each `layout_old/*/f_*` with its `layout/` copy.
10. Played order (item 14): `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --played <session
    folder>/trail.txt data/objectives/row-setters.json` prints a line per row and `rows ended 4 of 28; in predicted
    order: yes; at a setter's field 1, elsewhere 1, unplaced 2; snapshots cut short 1`.
11. Played pairs (item 15): `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --played-pairs
    data/objectives/row-setters.json 1-8 <trail.txt>...`, and `9-18`, with every `trail.txt` under the sessions
    folder's `2026-12-05`, `2026-12-09`, `2026-12-15` and `2026-12-17` session logs (8 trails; `2026-12-17 scenes`
    holds the same story lines as `14.59.17` and is left out). Prints `rows 1 to 8: pairs in order 4, out of order 0,
    together 0, not seen 3` and `rows 9 to 18: pairs in order 0, out of order 0, together 0, not seen 9`.
12. Delete `extracted/` afterwards; nothing from it is committed.
