# The camp menu's Skill, Party, Status and Tactics screens are six layout choices on the shared `ChoiceGetCursor`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory (the logged sessions in Sources, re-read)
- **Sources:** [`screen-class-session-2026-11-17.md`](../raw-sources/screen-class-session-2026-11-17.md),
  [`screen-class-link-2026-11-17.md`](../raw-sources/screen-class-link-2026-11-17.md),
  [`list-count-session6-2026-11-17.md`](../raw-sources/list-count-session6-2026-11-17.md),
  [`battle-order-menu-rows-static.md`](battle-order-menu-rows-static.md),
  [`archetype-tree-scene-and-choice-static.md`](archetype-tree-scene-and-choice-static.md)
- **Functions:**
  - SkillCharaSelChoice vtable | 0x21eeae8 | .udata | Menus | known only | Skill's character list; layout `CampSkillCharacterSelectLayout`. | finding; docs/raw-sources/screen-class-session-2026-11-17.md
  - SkillSelectChoice vtable | 0x21e3398 | .udata | Menus | known only | Skill's skill list; layout `CampSkillLayout`. | finding; docs/raw-sources/screen-class-session-2026-11-17.md
  - SkillTargetCharaSelChoice vtable | 0x21ef3b8 | .udata | Menus | known only | Skill's target list for a field skill; layout `CampSkillTargetSelectLayout`. | finding
  - StatusCharaSelChoice vtable | 0x21f0080 | .udata | Menus | known only | Party's member list, also seen for Status; layout `CampStatusCharacterSelectLayout`. | finding; docs/raw-sources/screen-class-session-2026-11-17.md
  - StatusMenuChoice vtable | 0x21e3b50 | .udata | Menus | known only | The Status page; layout `CampStatusLayout`. | finding; docs/raw-sources/screen-class-link-2026-11-17.md
  - TacticalChangeChoice vtable | 0x21e47f0 | .udata | Menus | known only | The Tactics list; layout `CampStatusTacticsListLayout`. | finding; docs/raw-sources/screen-class-session-2026-11-17.md
  - ChoiceGetCursor | 0xd4ab90 | .ecode | Menus | known only | Slot 11 of all six vtables: hands out the choice's cursor manager. | finding; docs/findings/battle-order-menu-rows-static.md
  - fclCampStatusMenu vtable | 0x17f4118 | .udata | Menus | known only | The camp controller for Party and Status; `vf9` returns its byte `+0x1c1`. | finding
  - fclCampSkillMenu vtable | 0x17f3db8 | .udata | Menus | known only | The camp controller for Skill; `vf9` asks protected code. | finding

For #215 and #218. Each of these screens is a choice class built on `SingleChoiceBase_WithLayout<layout>`, and all six
keep the shared `ChoiceGetCursor` (`0xd4ab90`) in slot 11. So the cursor route the mod already uses reports them by
class, as the logged sessions showed for five of them. The member arrays give the most rows each list can hold, and the
layouts name their parts. The controllers' state machines are mostly in `.text1`, and the Skill screen's
Archetype/Synthesis tab wasn't found, so those stay `[NEEDS VERIFICATION]`.

## Evidence

Class names are RTTI names with `@ope@ui@app` or `@ui@app` dropped; each vtable's class is the Ghidra project's
`vtable` answer. "Layout" is the class in the `SingleChoiceBase_WithLayout<…>` names the project gives to ten
inherited slots of each vtable (the RTTI list also has `.?AV?$SingleChoiceBase_WithLayout@V<layout>@ui@app@@@ope@ui@app@@`
for each). Capacities come from the `StaticArray<…, n>` member vtables set in the function that writes the class's own
vtable (constructor or destructor; which is `[NEEDS VERIFICATION]`, the sizes hold either way).

| Screen | Class (vtable) | Layout (vtable) | Member arrays | Logged |
|---|---|---|---|---|
| Skill, characters | `SkillCharaSelChoice` (`0x21eeae8`) | `CampSkillCharacterSelectLayout` (`0x2186cf0`) | 19 cursor items, 19 `datCharacterID` (`0xe20bf0`) | count 8 |
| Skill, skills | `SkillSelectChoice` (`0x21e3398`) | `CampSkillLayout` (`0x2186b00`) | 22 cursor items (`0xdf1f30`) | count 9 |
| Skill, target | `SkillTargetCharaSelChoice` (`0x21ef3b8`) | `CampSkillTargetSelectLayout` (`0x2186910`) | 19 cursor items, two 19-entry `datCharacterID` (`0xe20d20`) | not logged |
| Party (and Status) | `StatusCharaSelChoice` (`0x21f0080`) | `CampStatusCharacterSelectLayout` (`0x218a198`) | 8 list items, 19 and 4 `datCharacterID`, 19 cursor items (`0xe268d0`) | 12 inputs |
| Status page | `StatusMenuChoice` (`0x21e3b50`) | `CampStatusLayout` (`0x2189b90`) | not read | linked |
| Tactics | `TacticalChangeChoice` (`0x21e47f0`) | `CampStatusTacticsListLayout` (`0x2189d80`) | 7 cursor items, `StaticVector<datOperation,7>`, 6 `tactics::ListInfoItem` (`0xdf6160`) | 24 inputs |

"Logged" is from [`screen-class-session-2026-11-17.md`](../raw-sources/screen-class-session-2026-11-17.md) (owner class
and inputs per screen) and [`list-count-session6-2026-11-17.md`](../raw-sources/list-count-session6-2026-11-17.md)
(`CursorManager+0x58` count); "linked" is
[`screen-class-link-2026-11-17.md`](../raw-sources/screen-class-link-2026-11-17.md), which pairs Party and Status with
`StatusCharaSelChoice` and `StatusMenuChoice`.

- **Row reads.** The logged counts (8 characters, 9 skills) fit inside the capacities. The cursor manager's count at
  `+0x58` and index are read the same way as on the other screens. The 4-entry `datCharacterID` array on
  `StatusCharaSelChoice` fits the active party of four, and its 8-entry list matches the layout's parts below.
  Which array holds the row order is `[NEEDS VERIFICATION]`.
- **Tactics has six options.** The 6-entry `ListInfoItem` array on `TacticalChangeChoice` and the six layout parts
  `parts_camp_party_tactics_loop_1` to `_6` bound in `layout::Tactics::vf17` (`0xc25780`) agree with #218's
  "`<n>` of 6". The class also keeps a `StaticVector<datOperation,7>`; whether that holds the options is
  `[NEEDS VERIFICATION]`, as are their labels' message serials.
- **Layout part names** (strings bound in each `vf17`): `CampStatusCharacterSelectLayout::vf17` (`0xba3b90`) binds
  `(tmp)_chara_list`, `parts_camp_party_face_1` to `_4`, `parts_camp_party_formation_2` to `_4`,
  `font_rect_C3_question` and `cursor_priority`. `CampStatusLayout::vf17` (`0xba4050`) binds `chara_body` and
  `chara_face`. `layout::Tactics::vf17` binds `font_rect_C4_title`, `font_rect_C4_current`, `font_rect_C5_tactics`, the
  six tactics parts and `cursor_priority`. `CampSkillLayout::vf17` (`0xb96200`) is empty, so the skill list's parts are
  bound elsewhere `[NEEDS VERIFICATION]`.
- **Own slots** (of the first 72 slots listed). Every class overrides slots 0–2, 14, 16 and 17. Beyond those:
  `SkillCharaSelChoice` 18 and 66; `SkillSelectChoice` 19 and 56; `StatusMenuChoice` 9, 19 and 56;
  `SkillTargetCharaSelChoice` and `TacticalChangeChoice` 15 and 41; `StatusCharaSelChoice` 4, 5, 18, 27, 34–36, 50,
  56, 64 and 66. `SkillSelectChoice::vf16` (`0xdf3e30`) gets the cursor through slot 11, sets bit `0x20` of the
  cursor's `+0xac`, then calls its own slot 19. What slots 14–17 do is `[NEEDS VERIFICATION]`.
- **Controllers.** `fclCampSkillMenu` (`0x17f3db8`) and `fclCampStatusMenu` (`0x17f4118`) take most slots from
  `fclCampCalendarMenu`, as `fclCampRootMenu` (`0x17f3cf8`) does. `fclCampSkillMenu::vf9` (`0x4bb9f0`) returns the
  negation of a `.text1` stub's answer (`0xa6cb260`); `vf10` returns 0. `fclCampStatusMenu::vf9` (`0x4bf4c0`) returns its
  byte `+0x1c1`, and `vf10` (`0x4bf5e0`) clears it when slot 9 of the object `0x414be0` returns answers true. What
  those mean is `[NEEDS VERIFICATION]`.
- **Sound hooks.** Two `GeneralSE_ID` lambdas, `0xe17c70` and `0xe291b0`, return sound IDs 3, 4 or −1; only data refers
  to them (`0x21ec870`, `0x21f0420`). Not needed for speech.
- **The Skill tab.** No RTTI or string for the Archetype/Synthesis tab was found in these classes. The skill list
  might be rebuilt in place (same class, new count) or swapped for another class. `[NEEDS VERIFICATION]`.

## In-game checks

Game session #497's stops 1 and 2 settle these, with the screen-class and cursor logging on:

1. Skill: open, move through characters, switch the tab with the shoulder buttons, move through skills. Does
   `SkillSelectChoice` stay the owner across the tab switch, and does its count change?
2. Party: does `StatusCharaSelChoice`'s count equal the members shown? Press X (Tactics) and Y (Status): is the owner
   `TacticalChangeChoice` with count 6, then `StatusMenuChoice`? Switching character on Status: which event fires?
3. Read the 4- and 19-entry `datCharacterID` arrays on `StatusCharaSelChoice` against the members shown, to find the
   row order.

## Steps

1. Game exe SHA-256 checked against the build above (PowerShell `Get-FileHash`); the shared Ghidra project used is
   the only one in `out/ghidra/`, the folder named after that hash.
2. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`, JDK 25.0.5): `vtable` of `0x17f3db8`, `0x17f4118`,
   `0x17f3cf8`, `0x21eeae8`, `0x21e3398`, `0x21ef3b8`, `0x21f0080`, `0x21e3b50`, `0x21e47f0`, `0x2186b00`,
   `0x2186cf0`, `0x2186910`, `0x218a198`, `0x2189b90`, `0x2189d80`; `global` of the six choice vtables; `decompile` of
   `0xe20bf0`, `0xe20d20`, `0xdf1f30`, `0xe268d0`, `0xdf6060`, `0xdf6160`, `0xdf3e30`, `0xb96200`, `0xba3b90`,
   `0xba4050`, `0xc25780`, `0x4bb9f0`, `0x4bba10`, `0x4bf4c0`, `0x4bf5e0`, `0xe17c70`, `0xe291b0`; `callers` of
   `0xe17c70` and `0xe291b0`.
3. The RTTI type descriptors listed with a Python 3 standard-library script over the exe file: each `.?AV` name, its
   complete object locator and vtable. Every vtable quoted above was then confirmed with the project's `vtable` query.
