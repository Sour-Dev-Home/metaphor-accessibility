# Archetype details with one tab fetches no tab names, and the Akademeia's change confirm is a question or a notice by its text

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do (the
  message log of one play session, read only)
- **Sources:** none, see Steps; builds on [`archetype-details-tabs-static.md`](archetype-details-tabs-static.md) and
  [`archetype-details-open-and-tab-switch-logged.md`](archetype-details-open-and-tab-switch-logged.md)
- **Functions:**
  - ClassEquipLayout::vf41 | 0xbc56a0 | .ecode | Menus | known only | Draws the archetype change: its two choices, then a question or a notice by two bytes of its data. | finding
  - unnamed, at 0xbca4e0 | 0xbca4e0 | .ecode | Menus | known only | Draws the notice after the question. | finding
  - unnamed, at 0xe4c1d0 | 0xe4c1d0 | .ecode | Menus | known only | Fills the choice's bytes at +0x418 and +0x41a, which pick the text. | finding
  - AcademiaClassChangeConfirm::vf17 | 0xe4a5b0 | .ecode | Menus | known only | Acts on the choice by the byte at +0x418. | finding

For #1973, from the session of 2026-12-15 (chapter 1).

## Archetype details

The page was opened twice from the Archetype Tree. Each time the game fetched, in one batch (1130865 to 1130893 ms, and
1172670 to 1172696 ms):

| Serial | Flags | What |
|---|---|---|
| 1484 to 1488 | 8 | the five stats' names |
| 1235 | | `System_Guide_94` |
| 1908 | 8 | `System_Class_Detail` |
| five pairs | 7, 9 | each skill's description, then its name |
| 19 | 9 | the member's name; not fetched for the protagonist |
| 1085 | 9 | the archetype's class name |
| 9442 | 7 | its line's name |

The cursor came next, with no screen class, of the shared cursor class (`0x22045e8`), with five rows.

- **No tab names.** `MainMenu_Skill_06` to `_08` were not fetched. The [tabs note](archetype-details-tabs-static.md)
  gives the second and third tabs a flag each, so a page with the first tab alone fits. The mod named the page by
  `MainMenu_Skill_06`, so it gave the page no name and said nothing.
- **How the mod knows it.** `System_Class_Detail` and a skill's name, both fetched since the last cursor input, and then
  an input with no screen class. Either alone isn't enough.
- **Which class.** `AcademiaClassDetailChoice` (vtable `0x21f42f8`, getter `0xd976f0`) or
  `AcademiaClassDetailLearnChoice` (`0x21f4fd8`, getter `0xe4df10`): the getters' code is byte-identical. Only the
  second holds its cursor, which tells them apart ([the study page](study-page-holds-its-skill-cursor.md)).
- **Not read.** The page shows the stats' values and bonuses; only their names are fetched, and no source for the values
  is known.

## The archetype change

`AcademiaClassChangeConfirm` (vtable `0x21f6860`) has a layout derived from `ClassEquipLayout`. `0xbc56a0` takes both
choices from serial 1288, `System_Choice_YESNO`, and picks the text by two bytes of its data:

| Byte `+8` | Byte `+9` | Serial | Label | What |
|---|---|---|---|---|
| 0 | 0 | 1877 | `MainMenu_Equip_Archetype` | asks to take the archetype, with a `<CLASS 65535 0>` tag for its name |
| 0 | set | 1477 | `MainMenu_Equip_24` | asks to change the equipment |
| set | | 1468 | `MainMenu_Equip_15` | tells that the equipment changed |

`0xbca4e0` draws 1468 too, after the question.

In the session the screen opened once (1163429 ms), and only the notice was drawn: 1085 (flags 9), four equipment
names 2501, 2996, 3184 and 3382 (flags 8), then 1468 (flags 8). The cursor had two rows.

- That either question is drawn in play, and that its fetches reach the mod before the screen's first input, is
  `[NEEDS VERIFICATION]`.
- After Yes on a question the notice may be drawn with no new cursor input, so the mod says a new text as it is fetched
  while the screen is open. That the game does draw it there is `[NEEDS VERIFICATION]`.

## Steps

1. Game: in the session's `message-log.txt` (the mod's message log, dev mode), read the `resolve` and `cursor` lines at
   the times above. Labels are the compiled files' at those serials' positions.
2. With Ghidra 12.2, through `scripts/dev/ghidra.ps1 batch`: `decompile 0xbc56a0`, `decompile 0xbca4e0`,
   `decompile 0xe4c1d0`, `decompile 0xe34dd0` (which uses the bytes) and `decompile 0xe4a5b0`.
