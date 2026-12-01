# The new-skill view's owner is ResultClassDetail, whose own cursor getter the screen-class hook never sees

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`new-skill-view-message-log-2026-12-01.md`](../raw-sources/new-skill-view-message-log-2026-12-01.md),
  [`screen-class-link-2026-11-17.md`](../raw-sources/screen-class-link-2026-11-17.md)
- **Functions:**
  - app::ui::ope::ResultClassDetail vtable | 0x21d32c8 | .udata | Menus | known only | The skill-learned details view after a battle; slot 11 is the tabbed getter below. | finding
  - ClassDetailBase<ResultSkillGetLayout>::vf11 | 0xd9e030 | .ecode | Menus | known only | The tabbed cursor getter: returns the manager at `+0x1740`, `+0x1750` or `+0x1760` by the kind at the tab index `+0x1738`. | finding

The view that opens after a battle when a member learns a skill is `app::ui::ope::ResultClassDetail`, a
`ClassDetailBase<ResultSkillGetLayout>`. Its vtable slot 11 is the details classes' tabbed getter, not the shared
`ChoiceGetCursor` (`0xd4ab90`) the screen-class hook patches, so its three tab managers reach the cursor hook with no
screen class (`screen=?`). The getter is byte-identical to the camp details' (`0xd976f0`), so no signature can single
it out; the mod names the view from its fetches instead (`SkillGetScreens`, #219).

## Evidence

- The exe's type names hold `ResultClassDetail@ope@ui@app`, `ResultClassDetail_Data@ope@ui@app`,
  `ClassDetailBase<ResultSkillGetLayout>`, `ResultSkillGetLayout@ui@app` and `UUIC_Battle_ResultSkillGet@ui@app`, beside
  the camp's `EquipClassDetailChoice`, `StatusMenuClassDetailChoice` and `AcademiaClassDetailChoice`.
- `vtable app::ui::ope::ResultClassDetail`: primary vtable `0x21d32c8`; slot 9 is the shared
  `SingleChoiceBase_WithLayout` function at `0xd49f00` (the shared cursor slot of the
  [calendar note](calendar-screen-and-quest-list-rows.md)), slot 11 `ClassDetailBase<ResultSkillGetLayout>::vf11` at
  `0xd9e030`, slot 17 that class's setup at `0xd9cd80`.
- `decompile 0xd9e030`: reads the tab index at `+0x1738`, looks up the kind in the array at `+0x1700`, and copies the
  shared pointer at `+0x1740` for kind 0, `+0x1760` for kind 1 and `+0x1750` for kind 2: the same shape as the camp
  getter in the [tabs note](archetype-details-tabs-static.md).
- The first 200 bytes at `0xd9e030` and at `0xd976f0`, read from the exe's file (section table, `.ecode`), are equal.
- The session of 2026-12-01 logged three managers, all of class `0x22045e8` with `screen=?`, with counts 6, 3 and 7
  as RB moved through the tabs, after the game fetched `MainMenu_Skill_06` "Archetype", `_08` "Inherited" and `_07`
  "Synthesis", in that order. That order matches the setup's kinds 0, 2, 1 if each label is `06` plus the kind, which is
  `[NEEDS VERIFICATION]`, as is whether a missing tab's label is still fetched.
- Which row is the skill just learned, and whether the camp details screens fetch the same labels, aren't known.

## Steps

1. `pwsh scripts/dev/ghidra.ps1 batch` with `vtable app::ui::ope::ResultClassDetail`, `decompile 0xd9e030` and
   `disasm 0xd9e030`, on the project of this build (2026-12-01).
2. PowerShell over the exe's bytes: map RVAs `0xd9e030` and `0xd976f0` to file offsets through the section table and
   compare 200 bytes, and find which section holds each; a text search of the exe for `ClassDetail`,
   `ResultSkillGet` and `Learn`.
3. The session log, as in the raw source above.
