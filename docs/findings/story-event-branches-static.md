# The inn door's calendar call is on another branch than its story sets; 84 of 235 calendar events call it on a branch

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md)
- **Functions:** none

#2326. A story event is one block of a function, keyed by the flags it needs on and off; effects under a condition
that isn't a flag test this reader names (an answer, a day, an `&&` of comparisons) fell into one block as if they ran
together. `story-events.json` now keeps, for each event, `branches`: groups of its effects (`sets`, `clears`,
`scenes`, `calendar`) that run on only some of the block's runs. An effect in no group runs every time the block does.

## Evidence

1. **The inn door.** `door_0001_002.cnut:KING02_INN01` (`f_0001_002`): an `if` on a register the function sets from
   the date and an answer (instruction 39), then `if (BitGet(0x1175) == 1 && BitGet(0x1176) == 0)` (40 to 52) holds
   `BitOn(0x1176)`, `BitOff(0x1914)`, `e04_002_001`, `e04_003_001` and `BitOn(0x17a)`; its `else if` chain ends in
   `if (BitGet(0x11fb) == 1 && BitGet(0x11fc) == 0) { SeqCallCalendar(); }` (131 to 149). Neither `&&` is read as a
   guard: after `_OP_AND` (`0x2b`) the second comparison's result is copied by `_OP_MOVE` (`0x0a`, instructions 51
   and 142) into the register the `JZ` tests, and the reader matches the jump only to the comparison's own register.
   So all its effects are one event with no needs. Now its `branches` are
   `[{sets 0x1176 0x17a, clears 0x1914, both scenes}, {calendar}]`: the call never runs with the set.
2. **Counts.** 5,052 events (5,044 before): 835 have branches; 235 call the calendar, 84 of them on a branch. The 8
   new events come from blocks of one shared function (merged as id `*:`) that are the same in several scripts but
   whose branches aren't, so they stay apart: `ARRIVE_CAMP` (5), `GAMEOVER_DAY`, `HEAL` (`*:HEAL` became two scripts'
   own) and `f_0011_001`'s `Select_Sleep`. None is a volume, door or entry, so the walk reads none of them.
3. **The walk.** `RealWalks.StartedByCall` and the sweep's "an event that calls no calendar" now take a calendar call
   only with the flags set on its branch, in place of an allowlist of `f_0001_003:Col_e05_002_001m`. The sweep's
   table is byte for byte the same as before.

## Steps

.NET SDK 9.0, 2026-12-20; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root:

1. Extract as step 1 of [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md#steps), into
   `extracted/2326` (4,557 files).
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/2326 --out out/sf` prints
   `scripts 2191, unreadable 0; events 5052 (call 1158, calendar 585, battle 423, ...)`.
3. `jq -c '.events[] | select(.key=="KING02_INN01") | .branches' out/sf/story-events.json` for item 1;
   `jq '[.events[]|select(.branches|length>0)]|length'` (835) and
   `jq '[.events[]|select(.calendar and any(.branches[]; .calendar))]|length'` (84) for item 2.
4. Item 1's instructions: `ScriptSteps.Read` over the function from `SquirrelScript.Read`, printed with each
   instruction's opcode and constant, in a throwaway program outside the repository.
5. `dotnet run --project tools/Metaphor.FieldWalk -c Release -v q -- sweep --events out/sf/story-events.json --out
   <file>`, before and after the change, then `diff` the two (item 3).
6. Delete `extracted/2326` afterwards; nothing from it is committed.
