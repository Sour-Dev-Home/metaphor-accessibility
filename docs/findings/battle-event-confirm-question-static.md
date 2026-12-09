# A battle event's yes/no asks its own `CommandBattle_GALICAText_NN` question, which no line request carries

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable; our own Reloaded-II mod reading the running game's memory and hooking its functions
  (the maintainer's local Debug logs, grep only)
- **Sources:** none, see Steps; builds on
  [`yes-no-dialog-labels-2026-11-20.md`](../raw-sources/yes-no-dialog-labels-2026-11-20.md) and
  [`squirrel-script-functions-2026-11-16.md`](../raw-sources/squirrel-script-functions-2026-11-16.md)
- **Functions:**
  - MsgSystemConfirm | 0x90cc70 | .ecode | Messages and Text | known only | Squirrel function: passes its first argument, the question label, and `System_Choice_YESNO` on to `0xf98170`. | finding; docs/raw-sources/squirrel-script-functions-2026-11-16.md
  - unnamed, at 0xf98170 | 0xf98170 | .ecode | Messages and Text | known only | Puts a question label and a choice label in a block and hands it to `0xf97ef0`. | finding

Battle events whose companion asks to step in (Gallica, in events 0602, 0606, 0616, 0628 and 0635) open their yes/no
with the script function `MsgSystemConfirm`, whose argument is a question label in
`EN/message/system/CommandBattle_Message.msg`. The lines shown before it (`MES_BE_<event>_*`) are the companion's
spoken lines, not the question, and the question goes through no route the mod logs as a line request (#1578).

## Evidence

- **The question is the confirm's argument.** In `COMMON/battle/event/script/enc0602.cnut`, the string literals run
  `MES_BE_0602_004_000`, `MES_BE_0602_005_000`, `MsgSystemConfirm`, `CommandBattle_GALICAText_02`,
  `MsgSystemConfirmCheckEnd`, `MsgSystemConfirmGetSelectedID`, then the two answers' lines `MES_BE_0602_007_000` and
  `MES_BE_0602_006_000`. `CommandBattle_GALICAText_02` is a two-line yes/no question about having the companion act
  (short snippet: "Have Gallica knock down apples ..."); `MES_BE_0602_005_000` is her voiced request, and `_006_`
  and `_007_` her replies to No and Yes.
- **Every battle event confirm.** Of the 82 scripts in `COMMON/battle/event/script/`, five name `MsgSystemConfirm`, each
  followed by one `CommandBattle_` label:

  | Script | Lines before the confirm | Question label |
  |---|---|---|
  | `enc0602.cnut` | `MES_BE_0602_004_000`, `_005_000` | `CommandBattle_GALICAText_02` |
  | `enc0606.cnut` | `MES_BE_0606_011_000`, `_013_000`, `_012_000` | `CommandBattle_GALICAText_03` |
  | `enc0616.cnut` | `MES_BE_0616_004_000` to `_006_000` | `CommandBattle_GALICAText_04` |
  | `enc0628.cnut` | `MES_BE_0628_009_000`, `_010_000`, `_014_000` | `CommandBattle_GALICAText_05` |
  | `enc0635.cnut` | `MES_BE_0635_004_000` | `CommandBattle_GALICAText_02` |

  Literal order is compile order, not run order, so which line shows last before each confirm is not established from
  the scripts; the mod keys on the event's label prefix for that reason.
- **The route.** `MsgSystemConfirm` (`0x90cc70`) calls `0xf98170(context, question label, "System_Choice_YESNO", its
  second argument, 1)`, which puts the two labels in a block and hands it to `0xf97ef0` (what that does with it is
  `[NEEDS VERIFICATION]`). It doesn't reach
  `MsgRequestByName` (`0x9f8d70`) or the select builder `0x9ee5e0`, so the mod sees neither a line request nor a choice.
- **The run.** The 2026-12-08 run 2 message log (Debug mod, build 548ddc95) compiles `CommandBattle_Message.msg` at
  11980 ms, then logs `MsgRequestByName` and `MsgWindowShowLine` kind 0 for `MES_BE_0602_004_000` (2757772 ms) and
  `MES_BE_0602_005_000` (2759456 ms), the `YesNoChoiceSample` cursor at 2760787 ms and `msgwindow current=0x0` at
  2760896 ms. No record carries `CommandBattle_GALICAText_02` or its MD5 (`6D9F8B7F9F9CFF2990EF56505FBCC3F3`). The
  2026-12-09 release replay logged the same two requests before its yes/no (#1578).
- That the confirm shows `CommandBattle_GALICAText_02`'s text on screen, and that the field scripts' many
  `MsgSystemConfirm` calls work the same way, are `[NEEDS VERIFICATION]`, by ear or on screen.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk` (.NET SDK 9.0.319, the repository
   at the commit adding this note), filtered for `0602` and for `.cnut`.
2. `extract base.cpk EN/message/battle/event/BE_0602.msg EN/message/system/CommandBattle_Message.msg --out
   extracted/be0602`, and every `.cnut` path from the list into `extracted/cnut1578`.
3. `grep -rla MsgSystemConfirm extracted/cnut1578`, then for each battle event script, its printable strings
   (`grep -aoE "[[:print:]]{3,}"`) around `MsgSystemConfirm`.
4. `scripts/dev/ghidra.ps1 decompile 0x90cc70` and `decompile 0xf98170` (Ghidra 12.2, JDK 25). Their section is the
   exe's section table read from its PE headers: `.ecode` runs from RVA `0x1000` to `0x17c0000`.
5. In the run's `message-log.txt`, grep for `MES_BE_0602`, `CommandBattle_Message`, `GALICAText_02` and the label's MD5,
   and read the records between 2757000 and 2761000 ms.
