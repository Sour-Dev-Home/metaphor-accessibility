# Battle's archetype change is the camp's details view; its Move screen's rows aren't in analysed code

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`archetype-details-tabs-static.md`](archetype-details-tabs-static.md) and
  [`result-class-detail-owner-static.md`](result-class-detail-owner-static.md)
- **Functions:**
  - BTL_ClassChange vtable | 0x21cac48 | .udata | Battle | known only | Battle's archetype change; a `ClassDetailBase<CampArchetypeDetailLayout>` with the camp details' getter and setup. | finding
  - unnamed, at 0xd74f70 | 0xd74f70 | .ecode | Battle | known only | `BTL_ClassChange`'s constructor: the details base, then its vtables and the state at `+0x1790`. | finding
  - BTL_ClassChange::vf72 | 0xd964f0 | .ecode | Battle | known only | Returns the `int` at `+0x1858`, handed to the tab-row builder as the view's first value. | finding
  - unnamed, at 0xd849b0 | 0xd849b0 | .ecode | Battle | known only | Builds the shown tab's rows from the `int` array of its kind: kind 0 `+0x1310`, kind 1 `+0x13e0`, kind 2 `+0x1378`. | finding
  - BTL_OrderMove vtable | 0x21cd700 | .udata | Battle | known only | Battle's Move screen, a `SingleChoiceBase_WithNoNextLayout<CommandBattleMoveLayout>` with the shared cursor getter. | finding
  - unnamed, at 0xd753e0 | 0xd753e0 | .ecode | Battle | known only | `BTL_OrderMove`'s constructor: zeroes `+0x3d8`, `+0x3e0` and the two bytes at `+0x3e8`. | finding

For the screen census (#1917). `BTL_ClassChange@ope@ui@app` hands out its cursor managers through the camp details'
tabbed getter (`0xd976f0`), so its cursor reaches the mod with no screen class, as the camp's details views and the
new-skill view do, and the mod's `details:skills` naming (`SkillGetScreens`) applies to it if it fetches what they do
`[NEEDS VERIFICATION]`. `BTL_OrderMove@ope@ui@app` keeps the shared `ChoiceGetCursor` (`0xd4ab90`), so its cursor
comes with its own class; what its rows are wasn't found.

## Evidence

### BTL_ClassChange

- **One of the details classes.** `vtable app::ui::ope::BTL_ClassChange` (primary `0x21cac48`): slot 11 is
  `ClassDetailBase<CampArchetypeDetailLayout>::vf11` (`0xd976f0`), slots 14, 16 and 17 that class's `vf14`
  (`0xd91470`), `vf16` (`0xd8f740`) and `vf17` (`0xd926e0`), the setup the
  [tabs note](archetype-details-tabs-static.md) read, which builds the tab kinds 0, 2, 1. Its own slots are 0 to 2, 44,
  72 to 75 and 86 to 89. Slot 9 of the second vtable (`0x21caf20`) returns `0x3a`.
- **Built where.** `global 0x21cac48` finds only the constructor `0xd74f70` and the destructor (`vf2`, `0xd7ed30`);
  `callers 0xd74f70` gives `0xd51e20` and data. So, as for the camp details, no static path reaches the object.
- **The archetype shown.** `vf72` returns the `int` at `+0x1858`; `vf73` (`0xd96500`) passes `+0x1858` to
  `0xf2a720`, which hands its value to `0x3b1cc50` (not followed). `vf74` and `vf86` both call `0xd849b0` with
  (`vf72`'s value, `vf73`'s), which stores them as the first two fields of the state at `+0x1790`. That `+0x1858` is
  the archetype's class ID is `[NEEDS VERIFICATION]`; nothing in the mod reads it.
- **The tab rows.** `0xd849b0` looks up the kind at the tab index `+0x1738` in the kinds at `+0x1700`, then copies the
  `int` array for that kind into the state: kind 0 from `+0x1310` (count `+0x1318`), kind 1 from `+0x13e0` (count
  `+0x13e8`), kind 2 from `+0x1378` (count `+0x1380`). What the `int`s are (skill IDs, as the tabs' names suggest) is
  `[NEEDS VERIFICATION]`.
- **Drawn rows.** `vf88` (`0xd94d50`) and `vf89` (`0xd95cb0`) pass the layout at `+0x3d8`, the state at `+0x1790` and
  the focused manager's `+0x60` and `+0x64` to `0xba65f0` and `0xbab650`. Not followed.
- **Rank, HP and MP.** No field or fetch found here carries the archetype's rank or the HP and MP a change would give
  `[NEEDS VERIFICATION]`.

### BTL_OrderMove

- **Object.** The factory case `0xd52120` (of `0xd5c6b0`) allocates `0x3f0` bytes and calls the constructor
  `0xd753e0`, which zeroes the qwords at `+0x3d8` and `+0x3e0` and the two bytes at `+0x3e8`.
- **Cursor.** Slot 11 is `ChoiceGetCursor` (`0xd4ab90`), so the screen-class hook sees its owner.
- **Rows.** `vf14` (`0xd92270`) only copies the byte at `+0x3e8` to `+0x3e9`. `vf16` of its second vtable (`0xd87160`)
  passes `+0x3e1` to `0xb192a0` and the byte at `+0x3e0` to `0xb05840`; both, and the layout's own `vf16` (`0xb1b3e0`),
  are empty functions in the analysed code. `offset 0x3e1` finds no other reader of it in this class. So what each row
  is (a member, a place, front or back row) isn't in analysed code `[NEEDS VERIFICATION]`. `vf44` (`0xd830f0`), shared
  in shape with `BTL_ClassChange::vf44`, tests the byte at `+0xbc` of the object `0xdc730` returns.
- **Opened from.** Not traced. Nothing names the row that opens it `[NEEDS VERIFICATION]`.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`,
[query-the-ghidra-project.md](../contributors/how-to/query-the-ghidra-project.md)), build above, 2026-12-10.

1. `vtable app::ui::ope::BTL_ClassChange`, `vtable app::ui::ope::BTL_OrderMove`, `global 0x21cac48`,
   `global 0x21cd700`.
2. `decompile` `0xd74f70`, `0xd83080`, `0xd91420`, `0xd90d40`, `0xd94d50`, `0xd95cb0`, `0xd964f0`, `0xd96500`,
   `0xd96530`, `0xd8e150`, `0xd86d10`, `0xd849b0`, `0xf2a720`; `callers 0xd74f70`.
3. `decompile` `0xd753e0`, `0xd52120`, `0xd92270`, `0xd87160`, `0xd830f0`, `0xb1b3e0`, `0xb192a0`, `0xb05840`;
   `callers 0xd753e0`; `offset 0x3e1`, `offset 0x3e9`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled; `0x3b1cc50` was not followed.

## By ear

In a battle, with `archetypeSwitch` and `battleMoveScreen` on (a session's `opt-in-testing.txt`):

1. On the command wheel, press Y (Archetype). Expect the archetype, the protagonist's name, the tab and the first skill,
   as the camp's details view says them. Move to another archetype as the screen allows: expect its name. Note what
   the screen shows beside it (rank, HP and MP) for a later read.
2. Find the screen that opens `BTL_OrderMove` (the Order menu's Party row, or the D-pad's formation). Expect "Move,
   1 of n". Note what each row shows by eye.
