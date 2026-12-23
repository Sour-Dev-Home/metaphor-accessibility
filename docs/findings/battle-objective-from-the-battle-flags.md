# A battle's own objective is the highest set flag's row in the battle mission table, while the mission kind is 3

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tools
- **Sources:** none, see Steps; follows
  [`mission-title-from-the-mission-table.md`](mission-title-from-the-mission-table.md),
  [`mission-box-text-source-static.md`](mission-box-text-source-static.md) and
  [`field-map-and-objective-tables-static.md`](field-map-and-objective-tables-static.md); the flag write is from
  [`chapter3-story-steps-static.md`](chapter3-story-steps-static.md)
- **Functions:**
  - CurrentMissionRow | 0x7241e0 | .ecode | Battle | read | The picker: the mission kind's flag range, its highest set flag, that flag's row. | finding; src/Metaphor.Hooks/MissionKindRead.cs
  - BattleLoadPhase | 0x239ea0 | .ecode | Battle | known only | `btl::phase::Load::vf1`: also clears every battle objective flag as a battle loads. | finding; docs/findings/battle-enemy-list-order-and-update-hook-static.md
  - UUIC_Battle_Mission open | 0xf19a40 | .ecode | Battle | known only | Opens the battle's objective box unless the picker gives no row. | finding
  - UUIC_Battle_Mission::vf13 | 0xf19ab0 | .ecode | Battle | known only | The box's update: refreshes its text when the picked row changes. | finding
  - BattleMissionUI_Open | 0x9038c0 | .ecode | Battle | known only | Script function that opens the box. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - BattleMissionUI_Close | 0x903860 | .ecode | Battle | known only | Script function that closes the box. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

The objective box of a battle (#2024) is `app::ui::UUIC_Battle_Mission`. It shows the row `0x7241e0` picks. With mission
kind 3 that is the row of the highest set story flag from `0x3b0c` to `0x3b48`, and flag `0x3b0b + n` has
`MissionText_Battle_n`. Both are readable without a hook. The kind is 3 in every battle logged, so the flags decide:
each battle clears them as it loads and its own script sets its row's. The mine boss (encounter 813) sets none, so the
game has no objective for it to show (#2130).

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
- **The flag outlives the battle, until the next one loads.** Bit 15 was still set in the last change of that word, at
  673652 ms, after the battle ended. The battle load phase (`0x239ea0`) clears it: from `0x23a0a4` it writes 0 to every
  flag from `0x3b0b` to `0x3c0a` with `0x3b3cc0`, the write `BitOn` and `BitOff` share. Then, for encounters `0x228` to
  `0x22d`, it sets one of `0x3b46` to `0x3b48` itself. In the session log of 2026-12-17 14.59.17, a save loaded with
  `0x3b0f` set lost it at 339203 ms (`+0x233bc 34054>1286`), as an ordinary battle loaded (the battle scene first read
  at 340209 ms).
- **The kind is 3 in an ordinary battle too.** Dev-mode logs of 2026-12-17: 3 in the captain's battle (439785 ms,
  11.09.50), in that ordinary battle (343851 ms, 14.59.17) and in the mine boss's (918335 ms, 14.59.17). What sets it wasn't found
  (no analysed code writes it) [NEEDS VERIFICATION].

### The mine boss has no objective

- **Which battle.** `door/door_0151_006`'s `door_0001` plays `e03_016_005`, calls `DNG_G_callbattle(813)`, then plays
  `e03_016_007`. The 14.59.17 session has both scenes on map 144, at 897655 and 1299166 ms, around the boss's battle.
- **Its script sets no objective.** `BattleStart` of `battle/event/script/enc0813.cnut` has one flag call, `BitOn(0x8c)`
  (`BTL_BOSS_DEADVOICE_OFF`), logged at 918685 ms (`+0x22c6c 2>4098`). Of all 2,191 scripts, those that set a flag from
  `0x3b0c` to `0x3b48` are 52 `enc` scripts, not 813's, and the AI scripts `EC_ai0516` and `EC_ai0561`, which set
  `0x3b19` and clear `0x3b1a`, encounter 606's pair. Control: the same search gives `enc0603`, the captain's, `0x3b0f`.
- **Native code sets none that a constant shows.** Searching `.ecode` for `mov ecx, <0x3b0c to 0x3b48>` hits only the load
  phase's three (`0x23a0ea` to `0x23a0f8`, the control), for other encounters. `0x3b3cc0` has many other native callers,
  and a flag number computed or read from a table wouldn't show [NEEDS VERIFICATION]; 601 and 562 rest on this and the
  scripts alone.
- **None was set in play.** The load phase cleared the range as the battle loaded. From 897552 ms to 1299084 ms no `capture
  data` line changes `+0x233bc`, `+0x233c0` or `+0x233c4`, the words that hold it, and the last value of the first has no
  objective bit. Control: the same search of the 11.09.50 log finds `0x3b0f` set at 440022 ms, 259 ms before the mod
  asked for `MissionText_Battle_04`. That control covers only the first word: the other two never appear in either log.
- So the picker gives no row, the box doesn't open, and the mod rightly says nothing.

### Chapter 1's battles

Every `DNG_G_callbattle` with a constant encounter in the scripts of fields `f_0150_*` and `f_0151_*`, chapter 1's two
dungeons, bar the shared helpers each script carries a copy of. "Said" is with `battleObjective` on, from the flags;
only 603's was heard. Of the other fields' constant
calls, 573 in `Col_e04_008_001` comes after `0x1174`, chapter 2's start, and 669, in the enemy-contact helper of
`entry_0195_001`, has no `enc` script, so no script gives it an objective; whether chapter 1 can reach it is
[NEEDS VERIFICATION].

| Encounter | Started by | Objective rows (`MissionText_Battle_n`) | Said |
|---|---|---|---|
| 601 | `door/door_0150_002` `door_0013` | none | nothing |
| 602 | the same door, straight after 601 | 05, 08, 06, 07, 08 (below) | each that lasts to a look |
| 562 | `collision/f_0151_001` `c007` | none | nothing |
| 603, the captain | `collision/f_0151_003` `w_2` | 04 | yes, logged |
| 813, the mine boss | `door/door_0151_006` `door_0001` | none | nothing |
| 620, optional | `collision/f_0151_007` `e_4` | 09 | yes |

- Encounter 602 changes its objective as it goes: `BattleStart` sets 05, the first `ActionEnd` 08, `AIStart` clears 08 and
  sets 06, later clears it again and sets 07, and `ActionEnd` sets 08 once flags `0xc` to `0xe` are all set (`Event5` sets
  it too). The mod first looks 3.5 s into the player's turn, so 05 is said only if no action ends before that.
- Encounter 620 is optional: `e_2` on the same map sets the same done flag (`0x2a04`) with no battle, and the 14.59.17
  session went on to map 146 without one.
- The enemies placed in those fields have encounters 0 to 39, of which only 0, 1, 4 and 10 have a script, and none
  sets an objective flag. One spawn at the mine boss's door (`enemy_022` on `f_0151_006`, table row 258) has encounter
  702, whose script does (`0x3b3c`, row 49, naming a rival candidate). `door_0001` removes that enemy before it starts
  813, so 702 looks like a placeholder; whether striking the enemy first starts it is [NEEDS VERIFICATION].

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
5. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk <paths> --out extracted/2130` for
   every `.cnut`, `.hittbl`, `.doortbl`, `.npctbl`, `.gmk` and `COMMON/event/Flags.dat`, then `dotnet run --project
   tools/Metaphor.StoryFlags -c Release -- --events extracted/2130 --out out/ev`; filter the `sets` and `clears` of
   `story-events.json` for `0x3b0c` to `0x3b48`.
6. The battles' starts and `enc` calls: a Python script (not committed) reading each script's calls with their integer
   arguments, as `tools/Metaphor.StoryFlags/ScriptCalls.cs` does.
7. `disasm 0x239ea0` for the clear at `0x23a0a4`. It and the native search come from a byte search of `.ecode` on disk (not
   committed) for the constants `0x3b0b` to `0x3b48`.
8. In the logs named above: `grep` for `mission kind`, `via=BattleObjective`, and `+0x233bc`, `+0x233c0` and `+0x233c4`
   in `capture data` lines.

## What the next session must check

With `battleObjective` on: encounter 602 says an objective on the first turn (row 05 or 08) and another when it changes
(06, 07, 08), and 620's is said once.
