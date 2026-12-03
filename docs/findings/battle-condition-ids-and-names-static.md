# A condition's id indexes the game's table of condition bits; that id less one is its name's position

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md),
  [`battle-results-rewards-static.md`](battle-results-rewards-static.md),
  [`battle-enemy-record-table-id-and-start-stun.md`](battle-enemy-record-table-id-and-start-stun.md),
  [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md) and
  [`placeholder-tags-name-file-positions.md`](placeholder-tags-name-file-positions.md)
- **Functions:**
  - ConditionBitTable | 0x17c5500 | .udata | Battle | known only | Our name: 15 dwords, a condition id's mask; id 0 is 0, ids 1 to 14 one bit each. | finding
  - AiEffectById | 0xc0e90 | .ecode | Battle | known only | Our name: a switch on an effect kind; kind 0x11 passes the table's mask for its id on. | finding
  - AiConditionTestById | 0xbf0a0 | .ecode | Battle | known only | Our name: a switch on a test kind; kinds 0x28 to 0x30 test the table's mask for their id. | finding

For #164. The game turns a condition id into its bit through one table: ids 1 to 14 are the masks `0x1`, `0x2`, `0x4`,
`0x8`, `0x10`, `0x20`, `0x1000`, `0x2000`, `0x4000`, `0x8000`, `0x10000`, `0x20000`, `0x80000`, `0x40000`. A
condition's name in `message/system/BadStatus_Message_1.msg` (14 messages) is at position id − 1. Confidence: high for
the table and its readers; medium for the position, which two named conditions fit and the rest
`[NEEDS VERIFICATION]` by ear.

## Evidence

- **The table.** `.udata` `0x17c5500` holds `0`, then the 14 masks above, then `0`. A scan of the whole exe for 14
  distinct single-bit dwords with `0x80000` 13th found only this one.
- **Its readers.** `global 0x17c5500` finds ten loads, all `[base + id*4 + 0x17c5500]`: nine in `0xbf0a0` (test kinds
  `0x28` to `0x30`, each passing the mask to a unit test) and one in `0xc0e90` (effect kind `0x11`). Both take the id
  as their third argument, so ids count from 1 and 0 is "none".
- **Id − 1 is the name's position.** Position 12 is KO (`battle-results-rewards-static.md`), and id 13 is `0x80000`,
  the knocked-out bit (`menu-values-party-unit-static.md`). The stun banner says `<CONDITION 13 2>`
  (`enemy-stun-break-and-battle-condition-static.md`), and id 14 is `0x40000`, the bit logged on enemies stunned as a
  battle starts (`battle-enemy-record-table-id-and-start-stun.md`). Id = position fails both: id 12 is `0x20000`. So
  the earlier lead that bit 13 (`0x2000`) is the stun read position 13 as a bit; `0x2000` is id 8, position 7.
- **Not checked.** Positions 0 to 2 are Poison, Malady and Paralysis by their descriptions; that those are bits
  `0x1`, `0x2` and `0x4` in play, and every other position's bit, is `[NEEDS VERIFICATION]` by ear (`battleConditions`
  says each new one). The code that turns the `<CONDITION>` tag's number into a message wasn't traced.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build` on
the build above, Windows 11 x64, 2026-12-03.

1. A byte scan of the exe (Python 3, reading the file only) for 14 consecutive dwords, each a distinct single bit, the
   13th `0x80000`, mapping file offsets to RVAs by the section table: one hit, `.udata` `0x17c5504`. Dump the dwords
   from `0x17c54fc` to `0x17c5540`.
2. `pwsh scripts/dev/ghidra.ps1 global 0x17c5500` (and `global 0x17c5504`, which finds none).
3. `decompile 0xc0e90`, `decompile 0xbf0a0`: the switch cases that load the table.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. No decompiled output is quoted.
