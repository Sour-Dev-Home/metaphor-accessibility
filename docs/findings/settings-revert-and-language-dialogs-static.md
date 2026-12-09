# The graphics revert countdown follows a page's save question; the text-language warning opens through the select window call

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`settings-screens-inventory-static.md`](settings-screens-inventory-static.md),
  [`yes-no-dialog-text-2026-11-20.md`](../raw-sources/yes-no-dialog-text-2026-11-20.md),
  [`settings-confirm-dialogs-session-2026-11-21.md`](../raw-sources/settings-confirm-dialogs-session-2026-11-21.md),
  [`graphics-rows-presses-by-ear-2026-12-01.md`](../raw-sources/graphics-rows-presses-by-ear-2026-12-01.md)
- **Functions:**
  - ConfigRevertDialogOpen | 0x80a2e0 | .ecode | Settings | known only | Opens the revert countdown dialog with `System_tips_message_PC_47`; `0x80a570`, `0x80a800` and `0x80aa90` are the copies for the other three pages. | finding
  - ConfigMenuChoicePcT<118>::vf97 | 0x803e50 | .ecode | Settings | known only | Opens the revert countdown at once, or marks it for later, when a revert-checked setting changed. | finding
  - ConfigMenuChoicePcT<118>::vf48 | 0x8093c0 | .ecode | Settings | known only | Opens the revert countdown marked for later (`+0x971`). | finding
  - ConfigRevertChecked | 0x7e6fa0 | .ecode | Settings | known only | True when any of the eight revert-checked settings differs from its kept value. | finding
  - ConfigRevertCheckedIds | 0x181e5b8 | .udata | Settings | known only | The eight revert-checked setting IDs. | finding
  - fclSystemConfigMenuPc language step | 0x7dccc0 | .ecode | Settings | known only | The text-language list's steps: opens the list, then the name warning through `SelectWindowRequest`. | finding
  - SelectWindowRequest | 0x9ee5e0 | .ecode | Menus | hooked | Opens a select window from a prompt label and a choice label. | docs/raw-sources/yes-no-dialog-text-2026-11-20.md; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/DialogueHooks.cs

Two Settings dialogs #562 left: each page opens a revert countdown (`System_tips_message_PC_47`, a yes/no that puts the
settings back when its `<V 0>` seconds run out) after its save question, when one of eight Graphics or Display settings
changed; and the text-language list asks its name warning (`System_Option_99` or `_107`) through `SelectWindowRequest`
(`0x9ee5e0`), which the mod already hooks, so that question is spoken as the dialog opens. Neither dialog has been seen
in a session log.

## Evidence

Addresses are RVAs. Class and slot names are the shared Ghidra project's (`ConfigMenuChoicePcT<118>` is the first of the
four page classes by vtable address; `118` to `121` are `0x76` to `0x79`, the System, Sound, Graphics and Display pages,
per [`settings-screens-inventory-static.md`](settings-screens-inventory-static.md)).

### The revert countdown

- **Where the label is used.** The string `System_tips_message_PC_47` (at `0x1823958`) is loaded by four functions only:
  `0x80a2e0`, `0x80a570`, `0x80a800` and `0x80aa90`. Each is called only from its page class's `vf97` (`0x803e50`,
  `0x803ec0`, `0x803f30`, `0x803fa0`) and `vf48` (`0x8093c0`, `0x8093f0`, `0x809420`, `0x809450`).
- **What it opens.** `0x80a2e0` sets a float `10.4` (`0x41266666`) and a callback (`0x7e7dd0`) in a block at the page's
  `+0x688`, looks the label up, and hands the block to `0x14dfe8360` (in `.text1`, which isn't read; ADR 0010) with the
  value `0x36`. The callback, given a time at or below zero, writes the kept values back to the settings: the revert.
  The save question opens the same way: `ConfigMenuBaseChoice<…ConfigPcConfigMisc>::vf89` (`0x8067b0`) looks up
  `System_button_message_PC_05` through `0x9e81e0` and hands its block to `0x14dfe8360` at `+0x198` with `0x36` too, and
  that dialog logs as a `YesNoChoiceSample` ([`settings-confirm-dialogs-session-2026-11-21.md`](../raw-sources/settings-confirm-dialogs-session-2026-11-21.md)).
  So the countdown is very likely one as well; that, and that `10.4` is the countdown in seconds, are
  `[NEEDS VERIFICATION]` (by ear).
- **A side note on the save question's label.** `vf89` names `System_button_message_PC_05`, and `vf90` (`0x804e90`)
  names `System_tips_message_PC_74` for Restore Defaults, where `SettingsConfirmQuestion` says `System_Option_63` and
  `_64`. The wording differs by a few words; switching is left to a follow-up.
- **When.** `vf97` calls `0x7e6fa0` on the page's settings (`+0x4c8`). If that is true, it opens the countdown at once
  when its argument is set, or sets `+0x970` and `+0x971` when it isn't; `vf48` opens it when `+0x971` is set and clears
  it. `0x7e6fa0` compares each of the eight IDs at `0x181e5b8` (`0x2e`, `0x2d`, `0x2c`, `0x26`, `0x28`, `0x31`, `0x27`,
  `0x2a`: 46, 45, 44, 38, 40, 49, 39, 42) with its kept value and is true on the first that differs. 38, 39, 40 and 49 are
  Graphics rows 1–5's settings and 44 and 45 Display row 1's
  ([`graphics-rows-presses-by-ear-2026-12-01.md`](../raw-sources/graphics-rows-presses-by-ear-2026-12-01.md),
  `SettingsPageRows`); 42 and 46 are `[NEEDS VERIFICATION]`. Who calls `vf97` and with what, and so which press or answer
  leads to the countdown, wasn't traced (a virtual slot); that it follows the save question answered Yes is
  `[NEEDS VERIFICATION]` (by ear).
- **The mod's reading.** The save question is the only dialog a page opens on leaving
  ([`settings-confirm-dialogs-session-2026-11-21.md`](../raw-sources/settings-confirm-dialogs-session-2026-11-21.md)),
  so `SettingsConfirmQuestion` takes the next yes/no after it, before any screen but a page takes the focus, as the
  countdown, behind the testing setting `revertQuestion`. Two cases it would miss are `[NEEDS VERIFICATION]`: a
  countdown after Restore Defaults puts a checked setting back, and a countdown that isn't a `YesNoChoiceSample` (or opens
  with no fresh cursor record). In the 2026-11-21 run, A on Graphics' OK went straight to the category list after Yes
  (row A 202639); which settings had changed then wasn't logged.

### The text-language warning

- **Where the labels are used.** `System_Option_99` (`0x181d760`) and `_107` (`0x181d778`) are loaded only by `0x7dccc0`,
  which `fclSystemConfigMenuPc::vf10` (`0x7de320`) calls. `0x7dccc0` steps on a state at `+0x84`: state 2 opens
  `UUIC_Common_CampLanguageSelect`; state 3, once the list closes with a language other than the current one, calls
  `0x9ee5e0(1, "System_Option_107" or "System_Option_99", "System_Choice_YESNO", 1, …)`, choosing by a test at
  `0x3b0b80`. `System_Option_100` has no string in the exe.
- **Already spoken.** `0x9ee5e0` is `SelectWindowRequest`, hooked in Release
  ([`yes-no-dialog-text-2026-11-20.md`](../raw-sources/yes-no-dialog-text-2026-11-20.md), `SelectWindowHook`), and
  `YesNoDialogFocus` says a `System_Choice_YESNO` select window's prompt when the next yes/no opens. That this dialog is
  a `YesNoChoiceSample`, so the question is heard, is `[NEEDS VERIFICATION]` (by ear).
- **The notices after it.** States `0xe` and `0xf` show `System_Option_101` or `_105`, and `_108` or `_109` (the new
  name), through `0x9ec320`, which the mod doesn't hook. Whether they are spoken is `[NEEDS VERIFICATION]` (by ear).

## In-game checks

From the title menu's Settings, with `revertQuestion` on:

1. Graphics: change Graphics Quality, leave with B and answer Yes. Expect the countdown's question before Yes and No.
   Wait without answering: note whether the setting goes back and after how long.
2. Display: change Resolution, leave with A on OK, answer Yes. Expect the same question.
3. Sound: change BGM Volume, leave, answer Yes: no countdown question, straight to the category list.
4. System, Language Selection: choose another language and confirm. Expect the name warning's question before Yes and
   No; answer No so the language stays.

## Steps

1. String RVAs: a Python 3.12 script (standard library only), run outside the repository, finding each label's
   zero-terminated ASCII bytes in `METAPHOR.exe` and mapping the file offset through the section table. It also read the
   eight dwords at `0x181e5b8` and the section of each address above.
2. Ghidra 12.2, the shared project ([`query-the-ghidra-project.md`](../contributors/how-to/query-the-ghidra-project.md)):
   `global 0x1823958`, `global 0x181d760`, `global 0x181d778`; `decompile 0x80a2e0`, `0x7dccc0`, `0x803e50`,
   `0x8093c0`, `0x7e6fa0`, `0x7e7dd0`, `0x8067b0`; `global 0x1821110`, `global 0x1821230`; `callers 0x80a2e0`, `0x80a570`, `0x80a800`, `0x80aa90`, `0x7dccc0`;
   `offset 0x971`; `vtable 0x18235a0`.
3. The labels' English text was read from `EN/message/system/System_Message.msg` and `System_Message_PC.msg`, extracted
   as in [`settings-screens-inventory-static.md`](settings-screens-inventory-static.md); not committed (rule 4).
4. Every session log under the maintainer's session folder (2026-11-20 to 2026-12-08), grepped for
   `label=System_tips_message_PC_47`, `label=System_Option_99` and `label=System_Option_107`: no hit, so neither dialog
   opened in a logged session.
