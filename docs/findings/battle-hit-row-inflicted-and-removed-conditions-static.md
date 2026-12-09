# A hit's row holds the conditions it inflicts at +0x8 and the ones it removes at +0xC

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md),
  [`battle-condition-bits-on-hits-logged.md`](battle-condition-bits-on-hits-logged.md) and
  [`battle-condition-ids-and-names-static.md`](battle-condition-ids-and-names-static.md)
- **Functions:**
  - ActionResultCalc | 0x3d28f0 | .ecode | Battle | known only | Our name: fills an action's result, one 0x20-byte row per hit, with the kind at +0x304 and the sub-kind at +0x306. | finding
  - UnitHasCondition | 0x3e4010 | .ecode | Battle | known only | Our name: true when the unit record's +0x1c word has any of the given bits. | finding
  - BattleHitResult | 0x3231a0 | .ecode | Battle | hooked | Sends a hit's popup; tags it from the row's +0xC, never reads +0x8; the hook reads both masks. | docs/findings/battle-hit-result-hp-left-static.md; finding; src/Metaphor.Hooks/BattleHooks.cs
  - btl::action::Participate::vf37 | 0x15eb20 | .ecode | Battle | known only | Calls 0x3d28f0. | finding
  - unnamed, at 0x3ab8d90 | 0x3ab8d90 | .text1 | Battle | known only | Reached through an .ecode stub; returns the mask stored at row +0x8. Body not read. | finding
  - unnamed, at 0x3ab9050 | 0x3ab9050 | .text1 | Battle | known only | Reached through an .ecode stub; returns the mask stored at row +0xC. Body not read. | finding

For #164. Each 0x20-byte row of an action's result (`result + index × 0x20`, the row `BattleHitResult` turns into a
popup) holds two condition masks, both written before the popup is made: `+0x8`, the conditions the hit inflicts, and
`+0xC`, the conditions it removes. The mod's `cond=` log, and so every Poison Stinger hit logged so far, read `+0xC`,
the removed mask, which a poisoning hit leaves at 0. Confidence: high that `+0xC` is "removed"; medium that `+0x8` is
"inflicted", since the function that computes it is in `.text1` and wasn't read.

## Evidence

- **Both masks come from two calls, then go into the row.** `0x3d28f0` (called from
  `btl::action::Participate::vf37`, `0x15eb20`) calls two `.ecode` stubs that jump into `.text1` (`0x3ab8d90` and
  `0x3ab9050`) with the skill id, the user, the target and the kind. It clears a new row, then stores the first
  result at row `+0x8` and the second at row `+0xC`. Neither `.text1` body was read.
- **`+0xC` is removed, not inflicted.** After a hit that deals damage, `0x3d28f0` ORs into row `+0xC`: `0x8000` when
  the target has `0x8000` (`0x3e4010` tests the unit record's `+0x1c`); `0x20000` when the target has `0x20000` and
  is not the user; `0x40000` on the action's last hit when the target has `0x40000`, on a roll of 100 below 20. Each bit is one the target
  already has, so the row marks conditions the hit takes off. That fits the logged start stun: the hit with
  `cond=0x40000` was the one after which the enemy's word lost the bit (`battle-condition-bits-on-hits-logged.md`).
  So that finding's other row, a party member's `cond=0x20000` with `unitCond=0x20000`, was most likely a hit
  clearing `0x20000`, not giving it.
- **`+0x8` is inflicted.** In `0x3d28f0`, bit `0x80000` (knocked out, id 13) of the first result counts as the
  target going down, unless the second result has `0x80000`, which keeps it up (a revive). For a skill whose table
  entry has `0x80000` set, a flag from `0x3842d0` is cleared when the first result lacks `0x80000`. Other branches
  test the first result against `0x7f000` (bits `0x1000` to `0x40000`). Which bit a poisoning hit sets is
  `[NEEDS VERIFICATION]`: `battle-condition-ids-and-names-static.md` puts Poison at id 1, bit `0x1`.
- **The popup shows only removals.** `BattleHitResult` (`0x3231a0`) reads row `+0xC` (tag 11 when it is exactly
  `0x80000`, tag 8 for any of the low 19 bits), unless `0x3e7ea0` is true for the unit. It doesn't read row `+0x8`.
  That fits the maintainer's 2026-12-01 run: a poisoning hit shows no text, only a sound and particles (#164).
- **When the unit's word gets the bit wasn't found.** Nothing in `0x3d28f0` writes the unit's `+0x1c`, and `offset
  0x1c` over all analysed code stops at 500 matches before any OR into it. So whether a new condition is in the
  unit's word by the time `BattleHitResult` runs is `[NEEDS VERIFICATION]`. Both 2026-12-01 Poison Stinger hits
  logged `unitCond=0x0`, so either they missed or the bit comes later. Likewise, where a condition wears off on its
  own (a turn count) wasn't found. A change in the unit's word shows only the next time the unit is read.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build`
on the build above, Windows 11 x64, 2026-12-09.

1. `pwsh scripts/dev/ghidra.ps1 offset 0x306`: the writers of the result's sub-kind include `0x3d28f0`.
2. `decompile 0x3d28f0`: the row is cleared, the two stub results are stored at row `+0x8` and `+0xC`, then the ORs
   into `+0xC` above. `callers 0x3d28f0`.
3. `decompile 0x3e4010`: one line, `+0x1c` ANDed with the mask.
4. `decompile 0x3231a0`: the row `+0xC` tests before tags 11 and 8 go out through `0xf1ab10`; no read of row `+0x8`.
5. The exe's section table, read from its PE headers: `.text1` starts at rva `0x36c5000`, so both stub targets are in
   it.
6. `offset 0x1c` (capped at 500 matches) and `decompile` of `0x3e3d50` and `0x3e4050` (`0x3e4010`'s neighbours): no
   writer of a unit's condition word found.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. No decompiled output is quoted.
