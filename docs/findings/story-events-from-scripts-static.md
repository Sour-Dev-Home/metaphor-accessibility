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
   objects no table here links: step 3's `.gmk` link is not done, as gimmick scripts' function names (`setup`,
   `zo_1`, ...) don't appear in the field's `.gmk` strings.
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
   later row flag some event sets (`later`: `0x118c`); whether play skips row 25 or something unread sets `0x118b` is
   `[NEEDS VERIFICATION]`. Rows 16 to 18 have 7 to 9 setters each, most of them shared library functions no table
   links. The setters need 9 flags: 8 that some event sets, and `0x118b`, which none does.
10. **Validation (a).** Across all events, 26 flags are tested (needed on or off) and set by none; the file lists
    them (`testedUnset`), and `RowSettersDataTests` checks every row has a setter or an explicit unknown and every
    flag a setter needs is set or listed. The tool builds those lists to agree, so that check guards hand edits; the
    test also pins the 26 and the one unset flag, so a regenerated file that drifts fails. Against `story-triggers.json`, every trigger that sets a row's ending flag
    is one of that row's setters, and they come in row order (part of validation (b)); the calendar rows have no
    trigger there.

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
7. Delete `extracted/` afterwards; nothing from it is committed.
