# A battle's own objective is the highest set flag's row in the battle mission table, while the mission kind is 3

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; follows
  [`mission-title-from-the-mission-table.md`](mission-title-from-the-mission-table.md),
  [`mission-box-text-source-static.md`](mission-box-text-source-static.md) and
  [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md)
- **Functions:**
  - CurrentMissionRow | 0x7241e0 | .ecode | Battle | read | The picker: the mission kind's flag range, its highest set flag, that flag's row. | finding; src/Metaphor.Hooks/MissionKindRead.cs
  - UUIC_Battle_Mission open | 0xf19a40 | .ecode | Battle | known only | Opens the battle's objective box unless the picker gives no row. | finding
  - UUIC_Battle_Mission::vf13 | 0xf19ab0 | .ecode | Battle | known only | The box's update: refreshes its text when the picked row changes. | finding
  - BattleMissionUI_Open | 0x9038c0 | .ecode | Battle | known only | Script function that opens the box. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - BattleMissionUI_Close | 0x903860 | .ecode | Battle | known only | Script function that closes the box. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

The objective box of a battle (#2024) is `app::ui::UUIC_Battle_Mission`. It shows the row `0x7241e0` picks. With mission
kind 3 that is the row of the highest set story flag from `0x3b0c` to `0x3b48`, and flag `0x3b0b + n` has
`MissionText_Battle_n`. Both are readable without a hook.

## Evidence

- **The picker.** `0x7241e0` takes no arguments. It loads the global `0x2ee79e8` at `+0x14`, then the pointer at
  `+0x48`, then the `int` there, the mission kind. The kinds and their flag ranges: 1, `0x1165` to `0x120a` (the field's
  flags); 2, `0x3c0c` to `0x3c98` (the dungeon's); 3, `0x3b0c` to `0x3b48`; 5 or any other, no row (`0xffff`). It tests
  flags from the top with the flag test `0x3b0ab0`, then finds the first set one's row with `0x3c5c80`, passing the kind
  as the table's index.
- **The box.** `0xf19a40` opens it and does nothing when the picker returns `0xffff`. Its callers are `BattleMissionUI_Open`
  and two helpers the battle's phases call (`0xfd6d90`, `0xfd6dd0`). The helpers also need the box's component to be in
  the UI registry (`0xfd45a0`, type descriptor `0x2bb9118`), which the mod doesn't check. Its update `0xf19ab0` asks the picker again and redraws when the row changed.
  On showing, `0xf19c40` marks the row seen under kind 3. The text itself is made behind a thunk (`0xefc380`) that wasn't
  followed.
- **The table.** `Mission_Battle_Data.bin` (`MSN_B`, count 61) has `0x14`-byte rows from `+0x10`: a label's MD5, then the
  flag as a `u16` at `+0x10`. Row `i` is flag `0x3b0c + i` and the MD5 of `MissionText_Battle_(i+1)`, for all 61.
- **In play.** In the boss battle on map 141 (session log of 2026-12-15 21.22.13), `capture data +0x233bc 262>33030` at
  124019 ms sets bit 15 of that word, flag `0x3b0f`; no other of its battle flags (`0x3b0c` to `0x3b1f`) was set. `MissionText_Battle_04` was first
  logged on screen at 126563 ms. The player's turn had started at 122169 ms, so the objective came mid-turn. In the
  session of 16.42.48 the trail's story diff across the same battle also sets `0x3b0f`.
- **The flag outlives the battle.** Bit 15 was still set in the last change of that word, at 673652 ms, after the battle
  ended. So a set flag alone doesn't mean a battle has an objective; the mission kind has to say so.
- Not checked: the mission kind in memory, and what sets it (no analysed code writes it) [NEEDS VERIFICATION]. Nor
  whether it is 3 in an ordinary battle after such a flag was set [NEEDS VERIFICATION]; the game's box would then show
  the old objective if its component is registered, and the mod would say it either way.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`,
[how-to](../contributors/how-to/query-the-ghidra-project.md)), on the exe of the build above:

1. `decompile 0x9038c0`, `0xf19a40`, `0x7241e0`, `0x3c5c80`, `0x3b0ab0`, `0xfd6d90`, `0xfd6dd0`; `callers 0xf19a40` and
   `0x7241e0`; `vtable app::ui::UUIC_Battle_Mission`; `decompile 0xf19ab0`, `0xf19c40`; `global 0x2ee79e8`.
2. `CpkArchive.ReadFile` from PowerShell for `COMMON/mission/source/bin/Mission_Battle_Data.bin`, and a Python 3.12 script
   matching each row's MD5 with the `@MissionText_…` labels of a session log's `compile` records.
3. `tools/Metaphor.SignatureCheck --bytes <exe> 0x7241e0 0x60` for the signature; `bash scripts/check.sh signatures` finds
   it once.
4. `+0x233bc` in a log's `capture data` lines: flag `n` is bit `n & 31` of the `int` at `0x22c5c + (n >> 5) × 4`.

## What the next session must check

With `battleObjective` on, a dev-mode log has `field mission kind …` on each change. It should read 3 in the boss battle
on map 141, where the mod says `Objective:` and the words on screen, and not 3 in an ordinary battle after it.
