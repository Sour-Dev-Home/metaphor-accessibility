# Key Configuration keeps its bindings in a 20-row array at +0x3e8, its device tab at +0x8ec, and waits for a key in mode 2

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`key-config-capture-session-2026-11-21.md`](../raw-sources/key-config-capture-session-2026-11-21.md),
  [`key-config-actions-session-2026-11-21.md`](../raw-sources/key-config-actions-session-2026-11-21.md); the by-ear
  walk of 2026-11-30 (#589's comments of that evening); builds on
  [`settings-screens-inventory-static.md`](settings-screens-inventory-static.md)
- **Functions:**
  - unnamed, at 0x7fe0b0 | 0x7fe0b0 | .ecode | Settings | known only | `ConfigMenuChoiceKeyConfig::vf27`'s body: runs the rebind states 2 (waiting), 3 (clash dialog) and 4 (leaving dialog). | finding
  - unnamed, at 0x7fc2e0 | 0x7fc2e0 | .ecode | Settings | known only | Starts or ends a rebind: sets the mode, the cell being rebound and the prompt's serial. | finding
  - unnamed, at 0x7f4140 | 0x7f4140 | .ecode | Settings | known only | The confirm press on the page: starts a rebind on a cell, or the unassigned-keys question on the OK button. | finding
  - unnamed, at 0x7f8af0 | 0x7f8af0 | .ecode | Settings | known only | Sets the sub-tab at `+0x8f0`, resets the same cursor and rebuilds the rows. | finding
  - unnamed, at 0x7f8d70 | 0x7f8d70 | .ecode | Settings | known only | Sets the device tab at `+0x8ec`, resets the same cursor and rebuilds the rows. | finding
  - fw::StaticArray<app::ui::KeyConfigListInfo,2>::vf2 | 0x800c60 | .ecode | Settings | known only | Returns the row's cells, `this + 0x10`. | finding

For #589 and #564, #558's check 7. `ConfigMenuChoiceKeyConfig`'s choice keeps the shown sub-tab's cells in an array of
20 rows of 2 at `+0x3e8`, each cell an action and one binding per device. `+0x8ec` is the device tab (0 keyboard, 1
mouse, 2 controller) and `+0x8f0` the sub-tab; switching either keeps the same cursor manager and rebuilds the array.
A rebind sets the mode at `+0x914` to 2, the cell being rebound at `+0x918`, and the prompt's serial at `+0x860`; the
game then runs no cursor input until it ends. By ear on 2026-11-30, the `+0x8f0` numbers 0 to 4 are Common, Event,
Field, Dungeon and Battle, and a controller binding is a pad button bit mask, six of its bits pinned (below).

## Evidence

Addresses are RVAs. Offsets are from the choice (`ConfigMenuChoiceKeyConfig`, vtable `0x1820e28`). The functions are
in `.ecode` (`0x1000`–`0x17c0000` in the section table, as
[`battle-enemy-list-order-and-update-hook-static.md`](battle-enemy-list-order-and-update-hook-static.md) reads it); the calls they make above `0xd000000` (`thunk_FUN_14d…`, `thunk_FUN_14e…`) go into
`.text1` and weren't read.

- **The rows.** The confirm press (`0x7f4140`) reads the grid cursor's column (`+0xec`) and line (`+0xf0`) and adds a
  scroll from its event to get the row; the cell's index is `column + row × 2`, refused past `+0x8e8` (the cell count).
  It then finds the cell: the array object at `+0x3e8` (its data slot called through its vtable), bounded by its count
  `u32 +0x3f0`, row stride `0x38`; in the row, bounded by `u32 row+0x8`, cell stride `0x14`. A cell whose byte
  `+0x10` is 0 can't be rebound (the press returns 3). The row array's vtable is `0x181ff68`,
  `fw::StaticArray<app::ui::KeyConfigListInfo,2>`; its slot 2 (`0x800c60`) is `lea rax,[rcx+0x10]; ret`, so a row's
  cells start at `row+0x10` and `0x10 + 2 × 0x14 = 0x38` is the stride. The outer array's slot wasn't read; its rows
  are taken to start at `+0x3f8` the same way, as the type name (`StaticArray<StaticArray<KeyConfigListInfo,2>,0x14>`,
  inventory) and two other `StaticArray`s' `this + 0x10` slots (`battle-item-list-rows-hold-item-ids-static.md`,
  `battle-order-menu-rows-static.md`) suggest `[NEEDS VERIFICATION]` (the Debug cell dump checks it).
- **The device tab.** In the waiting state (`0x7fe0b0`), `+0x8ec` picks the capture call: 0 passes a lambda typed
  `bool(KeyboardID)` to `0x7f10d0`, 1 a `bool(MouseID)` to `0x7f14a0`, 2 a `bool(PadID)` to `0x7f1870`. The prompt's
  serial is picked by the same number (`0x7fc2e0`): `0x2d4a`, `0x2e1d`, `0x2e1e`. In the 2026-11-21 session every
  rebind was a pad press and fetched serial 11806 (`0x2e1e`, `System_message_PC_39`, the controller's prompt). The
  labels `System_mid_subject_name_key_PC_15`–`_17` read Keyboard, Mouse and Controller (raw source).
- **A cell's bindings.** When an overwrite clears the clashing actions, the device picks the field: keyboard
  `cell+0xc` set to 10000, mouse `cell+0x8` set to 0, controller `cell+0x4` set to 0; `cell+0x0` is matched against the
  clashing actions' IDs. The new binding waits at `+0x96c` (controller, mouse) and `+0x974` (keyboard), and is copied
  whole into `cell+0x4`–`cell+0xb` and `cell+0xc` of the cell at `+0x918` (row `>> 1`, column `& 1`).
- **A key binding is a virtual-key code.** The waiting state first tests the keyboard binding `0x1b` (Esc's code)
  through `0x7b2550`, and the prompt tells the player that Esc returns. The key images are named by virtual-key code
  (inventory). That the stored keyboard and mouse bindings are those codes is that reading `[NEEDS VERIFICATION]`
  (the Debug cell dump and the by-ear check settle it); that 10000 and 0 show as unassigned is `[NEEDS VERIFICATION]`.
- **The rebind state, `u32 +0x914`.** `0x7fc2e0(choice, start, cell)` sets `+0x914` to `start × 2` and `+0x918` to the
  cell; the confirm press calls it with 1 and the cell's index, so 2 is waiting. On start it sets `+0x860` to the
  device's prompt serial; on end, `0x7fc2e0(choice, 0, -1)`, `+0x860` to -1 and `+0x91c` to 0. The waiting state
  (`0x7fe0b0`, run from `vf27` at `0x7fe8d0`) first lets Esc's code end the rebind, then checks for a press; a clash
  picks its yes/no question from a table holding `System_message_PC_41`–`_44` by how many actions clash (the session
  showed `_40`, which the exe also names) and sets 3; an input refused for the device sets `+0x860` to `0x2de7`,
  `0x2de8` or `0x2de9` by device.
  In state 3, when the dialog closes, any answer but the first sets 2 again; the first writes the binding, sets 2 and
  `+0x91c` to 1, and the next update counts `+0x91c` down to 0 and ends the rebind. On the OK button (state 1) with an
  action left unassigned, the press asks `System_message_PC_22` and sets 4. 1 is the OK button
  (`key-config-actions-session-2026-11-21.md`).
- **No cursor input while waiting.** In the session, no `cursor` or `keyconfig-state` record comes between the
  prompt's fetch and the clash dialog, though the menu cursor hook logs every change at `+0x900`–`+0x91f`; the page's
  next cursor input after a rebind is `cmd=0x1`, 6 to 14 ms later (raw source).
- **A tab switch keeps the cursor manager.** `0x7f8af0` (sub-tab) and `0x7f8d70` (device) each store the new number
  if it differs, get the choice's cursor through its getter, reset it (cursor `+0x64` to 0), rebuild the rows
  (`0x7fa750`, which also counts `+0x8e8`) and copy the sub-tab to `+0x858`. The session's manager address stays the
  same across every sub-tab switch of a visit (raw source).

## Steps

Ghidra 12.2, the shared project ([`query-the-ghidra-project.md`](../contributors/how-to/query-the-ghidra-project.md)),
in batch files:

1. `vtable 0x1820e28`; `decompile 0x7fb690`, `0x7feca0`; `offset 0x908`, `0x910`, `0x914`, `0x918` (the hits in
   `0x7f0000`–`0x801000` are the page's).
2. `decompile 0x7fe0b0`, `0x7f4140`, `0x7f69f0`, `0x7fc2e0`, `0x7f9210`; `callers 0x7fe0b0`, `0x7fc2e0`, `0x7f4140`,
   `0x7f69f0`, `0x7f46d0`.
3. `vtable fw::StaticArray<app::ui::KeyConfigListInfo,2>` (in a batch file, where `<` is no redirect);
   `offset 0x8f0`, `0x8e8`, `0x8ec`, `0x860`, `0x96c`.
4. `disasm 0x800c60`; `decompile 0x7f8af0`, `0x7f8c20`, `0x7f8d70`, `0x7f8ea0`.

The decompiled output stayed in `out/ghidra/` (rule 4).

## By ear, 2026-11-30

The maintainer's Debug session on game build `548ddc95…` (Steam build 18330018), main `53c3c73b`, `keyConfigBindings`
on, default bindings; tables from #589's comments of 2026-11-30 evening, with the `keyconfig-state` lines
they quote. On the Keyboard tab each cell's key was said as drawn (W, S, Num 4, a rebind to K), so a key binding is the
virtual-key code.

Sub-tabs, cycled with RT, one F8 mark each (`at=+0x8e8` dwords: cell count, device tab, sub-tab):

| Sub-tab | `+0x8f0` | Cells |
| --- | --- | --- |
| Common | 0 | 23 |
| Event | 1 | 3 |
| Field | 2 | 14 |
| Dungeon | 3 | 14 |
| Battle | 4 | 12 |

The session's own log ties the 14-cell action lists of
[`key-config-actions-session-2026-11-21.md`](../raw-sources/key-config-actions-session-2026-11-21.md) to the numbers:
the last `at=+0x8e8` line before `System_Keybind_name_PC_93` (the `_04` list's first) resolves at 5534429 ms reads
`0e000000 00000000 03000000` (5532297 ms), so the `_04` list is Dungeon's (3) and `_03` Field's (2); the labels
`System_mid_subject_name_key_PC_03` and `_04` resolve as "Field" and "Dungeon" (5329360 ms).

Controller bindings (the cell's `+0x4`) against the default button the maintainer named, or the mod's pad log:

| Button | `+0x4` | Seen on |
| --- | --- | --- |
| A | `0x4000` | Common's Confirm, 17 of 23 (the pad's confirm press logs `buttons=0x4000`, #1089) |
| X | `0x8000` | the X attack in the #1154 capture's pad log |
| Y | `0x1000` | Event's Auto Advance (`5616600 ms at=+0x408 bytes=17000000 00100000 …`) |
| LT | `0x0100` | Common's Switch Page / List 2 (Left), 15 of 23 |
| Menu | `0x0008` | Event's Skip / Fast Forward (`5629285 ms at=+0x41c`) |
| R3 | `0x0004` | Event's Memorandum (`5631796 ms at=+0x440`) |

All six agree with the pad read's mask
([`pad-and-keyboard-state-2026-11-16.md`](../raw-sources/pad-and-keyboard-state-2026-11-16.md)). The other ten bits
follow it too, pinned by ear on 2026-12-01 (game build 548ddc95…, Steam 18330018): View `0x0001`, L3 `0x0002`, D-pad
Up `0x0010`, Right `0x0020`, Down `0x0040`, Left `0x0080`, RT `0x0200`, LB `0x0400`, RB `0x0800`, B `0x2000`
([`key-config-pad-mask-by-ear-2026-12-01.md`](../raw-sources/key-config-pad-mask-by-ear-2026-12-01.md)). A negative
value is not a bit set: **-3** (`0xfffffffd`) is the right stick (every camera rotation cell); other negative values
(for example -2 on keyboard-only cells) are sentinels of unknown meaning `[NEEDS VERIFICATION]`, so the mod says
nothing for them.

## What a session settles

The Debug build logs, on each cursor input on the page, `keyconfig-state … at=+0x8e8` (cell count, device tab,
sub-tab) and `at=+0x<cell>` (the focused cell's 20 bytes), and from the capture poll a `capture keyconfig` line with
the mode, prompt serial, cell being rebound, device, sub-tab and staged binding. The steps are on #589.
