# The rest area menu is an ordinary talk choice, and the mine's hides two of its six rows

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`choice-routes-2026-12-11.md`](../raw-sources/choice-routes-2026-12-11.md),
  [`dialogue-window-flag-2026-11-16.md`](../raw-sources/dialogue-window-flag-2026-11-16.md)
- **Functions:**
  - SafeRoomMenuUI_Open | 0x90ee60 | .ecode | Menus | known only | Passes its file, two labels and a hide mask to `0xfcbba0`. | finding
  - unnamed, at 0xfcbba0 | 0xfcbba0 | .ecode | Menus | known only | Opens the menu: `MsgRequestSelectByName`, then `0x9ef2c0` with the mask. | finding
  - UUIC_Field_SafeRoomMenu::vf13 | 0xfcbc80 | .ecode | Menus | known only | Each frame: takes the picked line as the result, or opens the main menu and then the choice again. | finding
  - unnamed, at 0x9ef2c0 | 0x9ef2c0 | .ecode | Messages and Text | known only | Keeps a choice's hide mask by its label, bit *n* for line *n*; also what `MsgSetSelectMask` calls. | finding
  - unnamed, at 0x9e8a60 | 0x9e8a60 | .ecode | Messages and Text | known only | Fills an array of 15 with 1 for each line shown, 0 for each the mask hides. | finding
  - CommonTalkChoice::vf14 | 0xd66770 | .ecode | Messages and Text | known only | Makes one row per shown line and keeps each row's line in the `int` array at `+0x4f0`. | finding

For #2041. `SafeRoomMenuUI_*` has no screen of its own: the controller `UUIC_Field_SafeRoomMenu` asks a question in the
dialogue window, whose choice is `CommonTalkChoice@ope@ui@app`, as every scripted talk choice's is
([choice routes](../raw-sources/choice-routes-2026-12-11.md)). So the mod's choice hook sees it, and its rows' names are
the choice message's lines. But the mine's script hides two lines, and the mod named a row by its place, so the fourth
and last row, which leaves, would have been said as the fourth line, another way out that isn't shown.

## The rows

`DNG_G_Saferoom` (in `fini_3020_001.cnut`, and in every script that includes it) opens the menu with the prompt
`MES_dng_global_safe_intro_000` and the choice `MES_dng_global_safe_select_000` (`_001` in dungeon `D07`), both in
`col_dng_globalmessage.msg`, and branches on `SafeRoomMenuUI_GetResult`:

| Result, the message's line | What the script does | Mine |
|---|---|---|
| 0 | `Savedata_SaveStart`, then the menu again | shown, row 1 |
| 1 | `DNG_G_Saferoom_TalkChoice` (the party's lines), then the menu again | shown, row 2 |
| 2 | Keeps the current map in counter 25, then `MAP_CHANGE` to map 58, the Akademeia ([map table](field-map-and-objective-tables-static.md)) | shown, row 3 |
| 3 | Asks `MES_dng_global_safe_select_002`; its first option loads the dungeon's entrance (`D02`: map 140) | hidden |
| 4 | `MapOpen`; on a shortcut, loads that map | hidden |
| 5 | A line, then loads the map and position the script was given (the mine: map 144, position 5) | shown, row 4, the way out |

The mine's `post_fadein_init` calls it with `(144, 5, "D02", "e01")`, and for `D02` the script passes the mask
`(1 << 3) | (1 << 4)`. Results 1000, 10001 and 6 are the main menu's ways out (a map change, a return, an end).

## Evidence

- **A talk choice.** `0xfcbba0` calls `0x9f8d70` (`MsgRequestSelectByName`) with kind 0, the two labels and 5, when the
  main menu is closed. `0x9f8d70` is what `DialogueChoiceHook` hooks. `SafeRoomMenuUI_Start` opens the message file
  through `0x9f7c50`, as `MsgOpen` does ([window flag note](../raw-sources/dialogue-window-flag-2026-11-16.md)), so the
  library knows the labels.
- **Result.** `vf13` stores what `0x9e89f0` (the mod's dev-only `MsgSelectedId` hook's caller) returns at the
  controller's `+0x38`; `SafeRoomMenuUI_IsClosed` is true at state (`+0x34`) 0.
- **Hidden rows.** `CommonTalkChoice::vf14` gets the shown lines from `0x9e8a60` and, for each, makes a row, appends
  the line's number to the array at `+0x4f0` (count `+0x4f8`) and adds 1 to the shown count at `+0x3f0`, which `vf16`
  (`0xd651b0`) gives the cursor as its row count. `0x9e29d0`, which gives the window its text, skips the same lines.
  So the cursor's index counts shown rows only, and the result is the line. The elements start at `+0x500`: the
  array's data accessor (`0x9f1c20`) returns the object plus `0x10`. That this array's type uses that accessor, and the
  values in memory, are `[NEEDS VERIFICATION]`: no session has shown a masked choice. In the maintainer's 40 local
  message logs the cursor's count equals the message's option count on all 142 talk choices.
- **Cancel.** The choice allows cancel (the 5 isn't -1), so `0x9eb890` sets the message's last line as the cancel line
  and `vf14` turns it into its row (`+0x3f4`). The cancel button's handler (`0xd59d10`) sets the cursor to that row;
  it makes no choice. So here cancel goes to the way out, and confirm then leaves. `[NEEDS VERIFICATION]` by ear.
- **Main menu.** On the menu button `vf13` closes the choice, opens the main menu, and once it closes asks the choice
  again through `0x9f8d70`, so the mod hears each opening.

## What the mod does

`ChoiceFocus` names a talk choice's row by its line (`ChoiceIdRows.TalkChoice`, the cursor hook's generic row read) when
the screen shows fewer rows than the message has. A line that can't fit, or an unknown message, leaves the position
alone; with no count read, the line still names the row and no total is said. `RestMenu` (testing: `restMenu`) says the menu's name and marks line 5. With the Choice delay setting off, the
count is said before the rows are known, so it still counts hidden ones.

## To check in the game

Dev mode logs `CommonTalkChoice`'s fields on each choice (`OwnerStates.TalkChoice`), with the `cursor` and `selected`
records, and a recording keeps each cursor input with its row's line. On the mine's rest area:

1. The array at `+0x4f0` should read count 4, then 0, 1, 2, 5 from `+0x500`.
2. Each row should say its name, the last "leaves the rest area, 4 of 4", and confirming it should load map 144.
3. `selected` should log 5 for that row.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, .NET SDK 9.0, 2026-12-16.

1. `decompile` `0x90ee00`, `0x90ee10`, `0x90ee30`, `0x90ee50`, `0x90ee60`, `0x90ee90`, `0xfcba30`, `0xfcbba0`.
2. `vtable 0x2259670` (the controller's), then `decompile` `0xfcbc80`, `0x9ef220`, `0x9ef2c0`, `0x9e8a60`, `0x9e29d0`,
   `0x9eb890`, `0x9f8d70`.
3. `vtable app::ui::ope::CommonTalkChoice`, then `decompile` and `disasm 0xd66770`, `decompile` `0xd651b0` and
   `0xd59d10`; `disasm 0x9f1c20`.
4. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/field/source/script/init/fini_3020_001.cnut EN/message/field/col_dng_globalmessage.msg --out
   extracted/2041`; the functions `post_fadein_init` and `DNG_G_Saferoom` read with Squirrel 3's opcodes
   (`SquirrelScript`'s layout; `BITW`'s fourth argument 4 is a left shift and 2 an or, from upstream's `sqopcodes.h`
   at the raw source's commit).
5. Logs: the first `cursor` record on `CommonTalkChoice` after each `select` or `select-window` of kind 0, its `count=`
   against the choice's options in `data/choices/choices.json`.
