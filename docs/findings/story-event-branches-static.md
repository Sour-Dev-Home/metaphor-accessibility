# Compiled `&&` tests guard story events, and each event keeps the branch its effects run on

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md)
- **Functions:** none

#2326. A story event is one block of a function, keyed by the flags it needs on and off. Two gaps let effects that
don't run together fall into one block, as if unguarded. First, the reader missed every `&&` of comparisons the game's
compiler writes, so those blocks needed nothing. Second, a condition that is no flag test (an answer, a day) wasn't
kept at all. The reader now reads the compiled `&&`, and `story-events.json` keeps, for each event, `branches`: groups
of its effects (`sets`, `clears`, `scenes`, `calendar`) that run on only some of the block's runs, plus
`calendarAlways`.

## Evidence

1. **The compiled `&&`.** In `door_0001_002.cnut:KING02_INN01` (`f_0001_002`), `if (BitGet(0x1175) == 1 &&
   BitGet(0x1176) == 0)` is instructions 40 to 52: the first comparison, `_OP_AND` (`0x2b`) skipping the rest when it
   is false, the second comparison into another register, then `_OP_MOVE` (`0x0a`, instruction 51) copying it into the
   register the `JZ` at 52 tests. The reader matched the jump only to the comparison's own register, so it took no
   guard. `fini_0156_009.cnut:post_fadein_init` has the same shape at 25 to 37 (`0x11b6` on, `0x2e20` off, `MOVE` at
   36), and `gallicaTalk.cnut` moves a result twice for a nested `&&` (1010 and 1011). The reader now follows the
   `MOVE`s. A test so joined to an `&&` isn't reversed for an `else`: the other side may be no flag test
   (`gallicaTalk.cnut` at 863 to 871 joins a non-flag comparison to `BitGet(0x1203) == 0`).
2. **The inn door.** Its calendar call, at the end of an `else if` chain (131 to 149, `0x11fb` on and `0x11fc` off),
   is now its own event, `KING02_INN01#2:calendar`. The one that sets `0x1176` and `0x17a` (`#1`) needs `0x1175` on and
   `0x1176` off and has `calendar: false`.
3. **The warship's init.** `fini_0156_009`'s `post_fadein_init#1` sets `0x3c49` and now needs `0x11b6` on and `0x2e20`
   off; it needed nothing before.
4. **Counts.** 5,618 events (5,044 before): `call` 1,294, `calendar` 585, `battle` 472, `entry` 418, `tbox` 369,
   `gimmick` 367, `menu` 321, `walk-in` 319, `gather` 313, `talk` 286, `obj` 271, `gem` 270, `scene` 161, `interact`
   154, `hour` 8, `mob` 7, `volume` 3. 704 have branches; 236 call the calendar, 78 of them on only some runs. Flags
   tested and set by no event: 34 (26 before). Six `f_0162_005` to `f_0162_010` `e_1` blocks need a flag both on and
   off: their hit row needs it off, and the script sets it before the `&&` that needs it on. Needs are read as of the
   function's start, as before.
5. **Generated files.** `data/objectives/row-setters.json`: 20 rows' setters change (9, 16 to 18, 23, 30, 34, 36, 41,
   54, 55, 60, 62, 64, 67, 69, 73, 75, 84, 85), needed flags set 50 (21 before). `data/scenes/scene-list.json`, 14
   scenes: eight change only how their chapter was found; three `e14` scenes get chapter 11; `f50_001_001` moves from
   chapter 3 to 7 (both Gallica talk blocks that play it now need `0x11c1`); `e08_044_001` and `e08_048_001` lose field
   `f_0157_004`. `tbox_0157_004.cnut`'s copy of `common_WorldMapOpen` read differently from the other scripts' copies,
   so it kept its field. It now reads the same and merges into the shared `*:` event, which has no field.
6. **The walk.** `RealWalks.StartedByCall` and the sweep's "an event that calls no calendar" take a calendar call only
   with the flags set on the branches it runs with, in place of an allowlist of `f_0001_003:Col_e05_002_001m`.
   `CalendarCalls` still takes any call the event may make while the row is current. The walk refuses a
   `story-events.json` from before this change (a calendar event with no `calendarAlways`). The sweep changes on two
   rows: row 49 is reached in simulation (`dungeon clear`): the arrival at map 219 no longer sets `0x3c49` (item 3),
   so the warship's last stage, `0x3c48`, is walked (47.5 s). Row 87 ends by a walk to map 2's calendar call, the
   inn door's `#2` (item 2), instead of by passing time.

## Steps

.NET SDK 9.0, 2026-12-20; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash from the repository root:

1. Extract as step 1 of [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md#steps), into
   `extracted/2326` (4,557 files), plus `COMMON/mission/source/bin/Mission_Field_Data.bin`.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/2326 --out out/sf --rows
   data/objectives/row-setters.json` prints `events 5618 (call 1294, ...)`, `tested flags no event sets: 34` and
   `rows 95: 94 with a setter, 1 unknown, 84 proven; needed flags 50 set, 1 unset`.
3. `jq` over `out/sf/story-events.json` for items 2 to 4, such as `select(.key=="KING02_INN01")`,
   `[.events[]|select(.branches|length>0)]|length` (704) and `select(.calendar and (.calendarAlways|not))` (78).
4. Items 1 to 3's instructions: `ScriptSteps.Read` over the function from `SquirrelScript.Read`, printed with each
   instruction's opcode and constant, in a throwaway program outside the repository.
5. `scene-list` and `scene-coverage` as in
   [build the script table](../contributors/how-to/build-the-script-table.md#the-whole-game-scene-list), then the
   sweep, `dotnet run --project tools/Metaphor.FieldWalk -c Release -v q -- sweep --events out/sf/story-events.json`,
   each diffed with the committed file.
6. Delete `extracted/2326` afterwards; nothing from it is committed.
