# The mine's questions are ordinary talk choices, but the menu after a lost battle is a system choice with hidden rows

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`mine-walk-stage-by-stage-static.md`](mine-walk-stage-by-stage-static.md),
  [`rest-area-menu-is-a-masked-talk-choice-static.md`](rest-area-menu-is-a-masked-talk-choice-static.md),
  [`reply-choice-routes-static.md`](reply-choice-routes-static.md) and
  [`game-over-component-and-input-device-static.md`](game-over-component-and-input-device-static.md)
- **Functions:**
  - btl::phase::Annihilation::vf1 | 0x232b80 | .ecode | Battle | known only | After a lost battle: opens the game-over screen, then the menu, with the mask that hides its rows. | finding
  - YesNoChoiceBase<SystemChoiceLayout>::vf14 | 0xd67cd0 | .ecode | Menus | known only | Makes one row per shown line and keeps each row's line in the `int` array at `+0x4f0`. | finding
  - YesNoChoiceBase<SystemChoiceLayout>::vf16 | 0xd65410 | .ecode | Menus | known only | Gives the cursor the shown row count, `+0x3f0`. | finding

For #627 and #2098: every question, notice and prompt between maps 139 and 147, and whether the mod says it. All come
from the scripts; nothing here was seen in the running game unless the table says so, from the message logs of saved
play sessions (step 4; kept outside the repository).

## On the mine's way

A script's question goes through `MsgRequestSelect`, so `DialogueChoiceHook` sees it: `DialogueLines` says its text,
`DialogueChoices` "Choice, N options", `ChoiceFocus` each option and "n of total". An event's own choice reaches only
the select window, and `SelectWindowChoices` passes it on to the same three. "Script" and "event" below mean these.

| Map | What is asked or shown (message labels) | Options | Route |
| --- | --- | --- | --- |
| 139 | `c004`: `MES_D02_01_e03_007`, then `_015` | 2, 3 | Script; opened in one session |
| 139 | Tutorials 49 to 53 | | `TutorialPopups` |
| 140 | `e_2`, on to 141 or stay: `MES_D02_02_e02_05` first, `_07` later | 2 | Script; the first answered in the 2026-12-15 session |
| 141 | After battle 603: `MES_e03_016_001_018`, `MES_e03_016_009_007`, `_021` | 3, 2, 2 | Event |
| 142 | `MES_D02_04_e01_002`, `MES_D02_04_e02_002`; tutorials 55, 64 | 2, 2 | Script; `TutorialPopups` |
| 143 | Tutorial 57; `e_2` autosaves | | `TutorialPopups`; "Autosaving" |
| 144 | `door_0001`, the boss: `MES_D02_06_e03_005` first, `_011` later. The first option goes on, and the first time autosaves | 2 | Script |
| 499 | The rest menu: save, the party's talk, the Akademeia, leave. Saving and talking open it again; leaving says a line and loads map 144, position 5 | 4 of 6 lines | Script; the setting `restMenu` names it |
| 145 | No question. After battle 620, an autosave | | |
| 146 | No question. A failed run: below | | |
| 147 | `GoingtoBed`: `MEScol_D02_001_F01_01_001`, to sleep or not. The walls back say a line and turn the player round | 2 | Script |

Saving from the rest menu opens the save slots, spoken by `SaveSlotFocus`, and the overwrite question, a yes/no that
`YesNoDialogFocus` says. The calendar script asks nothing on the mine's day (`day_06_hiru`, `day_06_yoru`); the event
`e03_017_001` before the camp has one choice of 3, an event's.

**A failed timed run** (`check_player`, such as after a fall). `Gameover_Open(1)` shows a `MES_GAMEOVER_001_` line, the kind-2 line `GameOverScreen` says
with "Press … to continue". On confirm the script loads map 146 again, and `TimedRun` (setting, testing) says the retry.

**Being seen on 145.** After `e_1`, enemies 249 to 252 noticing the player runs `EnemyHakken`: a short scene, then the
player is back at (-11837, 518, -595). Nothing is asked.

## After a lost battle

`0x232b80` opens, after the game-over screen, the select window (`0x9ee5e0`) of kind 1 with the question
`System_GameOver_01` and the choice `System_GameOver_common`, ten lines of which the mask (`0x9ef2c0`, bit *n* for line
*n*) hides most. For the mine's battles (562, 603, 620, 813):

- flag `0x3906` unset and `GetDifficulty()` 0, taken for the easiest level `[NEEDS VERIFICATION]`: mask `0x1fc`, so the
  rows are lines 0, 1 and 9: start from the autosave, revive now, back to the title;
- otherwise the mask is `0x1fe`, which would leave lines 0 and 9. The function compares the mask with that very value and
  then opens no menu: the autosave loads by itself.

A kind 1 window shows on `YesNoChoiceSample`, as every one the sessions logged did, though all 223 of those were the
yes/no `[NEEDS VERIFICATION]`. `YesNoDialogFocus` named any row there from the yes/no's two lines. It would have said
"Yes, 1 of 2", "No, 2 of 2" and nothing for the third, and not the question. `0xd67cd0` keeps the rows as a talk choice does
(`+0x4f0`, count `+0x4f8`); the first element at `+0x500` is by analogy `[NEEDS VERIFICATION]`. The mod now reads the
row's line there and says that line, or the position alone when it can't be so.

Any other kind 1 window now says its question and its own rows too. The scripts' own game-over choices
(`System_GameOver_common_2`, 15 lines) and `System_GameOver_battle_choice` are among them; the mine uses neither.

## Steps

.NET SDK 9.0, 2026-12-16. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` the scripts of the mine-walk note's
   step 1, plus `entry/entry_0151_007.cnut` and the `script/gimmick` and `init` files of fields `f_0151_*` and
   `f_3020_001`.
2. Read every function's calls and string literals with `SquirrelScript.Read` (a throwaway program), listing the calls
   to `MsgRequestSelect`, `TutorialWindowOpen`, `Savedata_*` and `Gameover_*`.
3. [Query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md) for the functions above and the
   references to `System_GameOver_common`.
4. Count the windows: `grep -rhoE 'select-window kind=[0-9]+ .*' <sessions>` over the saved message logs.
