# The Graphics rows take their value words from fixed lists, picked by setting ID in one function

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory (the serial-to-label lines and the row presses)
- **Sources:** [`graphics-value-serials-own-capture-2026-12-01.md`](../raw-sources/graphics-value-serials-own-capture-2026-12-01.md),
  [`graphics-rows-presses-by-ear-2026-12-01.md`](../raw-sources/graphics-rows-presses-by-ear-2026-12-01.md)
- **Functions:**
  - unnamed, at 0xc18a90 | 0xc18a90 | .ecode | Settings | known only | Builds a settings row's value widget, switching on the setting ID to pick its list of value words. | finding
  - unnamed, at 0xc18910 | 0xc18910 | .ecode | Settings | known only | Sets a value widget from a list of message serials, selecting entry value modulo the list's length. | finding
  - unnamed, at 0xc18790 | 0xc18790 | .ecode | Settings | known only | Sets a value widget from a list of text pointers, selecting entry value modulo the list's length. | finding
  - unnamed, at 0xc1ab10 | 0xc1ab10 | .ecode | Settings | known only | Selects a value widget's entry and shows its left and right arrows unless at the first or last. | finding
  - unnamed, at 0x2198870 | 0x2198870 | .udata | Settings | known only | Graphics Quality's four value serials. | finding

On the Graphics page, Graphics Quality (setting 38) shows Custom, Low, Intermediate, High for values 0–3; Rendering
Scale (39) shows 50%, 75%, 100%, 125%, 150%, 175%, 200% for 0–6; and Anti-Aliasing (49) shows SMAA, FXAA, Off for
0–2. Texture Quality (41) shows Normal or High, and Ambient Occlusion (40) the shared on/off toggle, but which word goes
with 0 is `[NEEDS VERIFICATION]` for both.

## Evidence

**The switch is on the setting ID.** `0xc18a90` switches on its second argument and, for each case, builds a value
widget. Its cases match the IDs pinned by ear: 0, 1, 2 and `0x23` (35), Sound's four volumes, share one case; 3, 5, 6,
10 and the other System on/off rows share the toggle case; `0x1d` (29, Button Display) takes the five serials
11754–11758 (Auto and Type 1–4). The list lengths also match the choice counts that
`ConfigMenuChoicePcT<0x76>::vf85` (`0x805870`) gives ([`settings-screens-inventory-static.md`](settings-screens-inventory-static.md)):
5 for `0x1d`, 4 for `0x26`, 7 for `0x27` and `0x2a`, 3 for `0x2d` and `0x31`. Case `0x30` (48) has three entries where
`vf85` gives the shared count, so the match is not complete. The caller wasn't traced.

**Entry n is value n for 38, 39 and 49.** Both setters, `0xc18910` (serials) and `0xc18790` (text), pass value modulo
the list's length to `0xc1ab10`. That stores it as the selected entry and shows the left arrow only above 0 and the
right arrow only below the last entry.

| ID | Case | List, in order | Words (serials per the raw source) |
|---|---|---|---|
| 38 | `0x26` | 16 bytes from `0x2198870`: 11765, 11625, 11626, 11764 | `System_subject_name_PC_62` Custom, `System_select_name_PC_07` Low, `_08` Intermediate, `System_subject_name_PC_61` High |
| 39 | `0x27` | seven pointers to strings at `0x21982d0`–`0x21982f8` | "50%", "75%", "100%", "125%", "150%", "175%", "200%" |
| 40 | `0x28` | none: the toggle call the on/off rows share, given value ≠ 0 | in `.text1`, unread |
| 41 | `0x29` | two dwords as one qword `0x2d6b00002e10`, low dword first: 11792, 11627 | `System_tips_message_PC_73` Normal, `System_select_name_PC_09` High |
| 49 | `0x31` | three dwords 11795, 11796, 11628 | `System_tips_message_PC_75` SMAA, `_76` FXAA, `System_select_name_PC_10` Off |

**41 uses neither setter.** Case `0x29` stores its two serials in a member list at `+0x3d28` and passes value modulo
2 to `0xc1a960`, which only shows one set of the widget's parts for 0 and the other for any other value. Which part
draws which serial isn't read, so that 0 is Normal is `[NEEDS VERIFICATION]`. It fits the presses: raising the preset
from Intermediate to High moved 41 from 0 to 1.

**Cross-checks.** 38's value 0 is Custom by ear: changing Rendering Scale set 38 to 0
([`graphics-rows-presses-by-ear-2026-12-01.md`](../raw-sources/graphics-rows-presses-by-ear-2026-12-01.md)). The value
counts there (0–3, 0–6, 0–1, 0–1, 0–2) are the list lengths above. The serials are the value words the page resolved
in the 2026-11-21 log, and Rendering Scale resolved none, which fits text drawn from the exe's own strings.

Not settled: the words Ambient Occlusion's toggle draws, and Texture Quality's order, `[NEEDS VERIFICATION]`. Frame
Rate Limit (case `0x2a`: six strings "30" to "165" and a seventh entry not read) isn't tied to a row yet.

## Steps

1. Find where the value serials live: a throwaway Python 3.12 script scans the exe's sections, but `.text1`, `.xcode`
   and `.xtext`, for the little-endian dwords 11625–11628, 11764, 11765, 11792, 11795, 11796. They cluster in `.ecode`
   at `0xc18f4f`–`0xc196a9` and in `.udata` at `0x2198870`.
2. With the shared Ghidra project ([query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md),
   Ghidra 12.2), `pwsh scripts/dev/ghidra.ps1 batch` with `decompile 0xc18f4f`, `global 0x2198870`,
   `decompile 0xc18910`, `decompile 0xc18790`, `decompile 0xc1ab10`, `decompile 0xc1a960`: the first gives `0xc18a90`
   and its `switch`, the second its one reader there.
3. Read the 0x48 bytes at `0x21982b8` from the exe: the Frame Rate Limit strings, then the seven percentages.
4. Pair serials with labels from the raw source's lines.
