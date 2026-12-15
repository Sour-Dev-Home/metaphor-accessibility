# A battle unit's buffs are four signed stages at +0x40 with their turns at +0x44

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md) and
  [`battle-party-units-static.md`](battle-party-units-static.md)
- **Functions:**
  - UnitBuffReset | 0x3e4370 | .ecode | Battle | known only | Our name: a stub into 0x462b650 that zeroes the four stages, the 36 turn bytes and the effect bits. | finding; docs/findings/menu-values-party-unit-static.md
  - UnitBuffGet | 0x3e6fa0 | .ecode | Battle | known only | Our name: effect `k` below 4 returns stage byte `+0x40 + k`; from 4 on, bit `k` of the mask at `+0x30`. | finding
  - UnitBuffTurns | 0x3e7030 | .ecode | Battle | known only | Our name: returns turn byte `+0x44 + k`. | finding
  - UnitBuffSetStage | 0x3e8a90 | .ecode | Battle | known only | Our name: writes stage byte `+0x40 + k`. | finding
  - UnitBuffSetTurns | 0x3e8aa0 | .ecode | Battle | known only | Our name: writes turn byte `+0x44 + k`, capped at 3. | finding
  - UnitBuffClear | 0x3e4330 | .ecode | Battle | known only | Our name: clears one effect's stage, turns and bit. | finding
  - UnitEffectUsed | 0x3e43d0 | .ecode | Battle | known only | Our name: sets bit `k` of the mask at `+0x38` when a one-use effect is spent. | finding
  - unnamed, at 0x385200 | 0x385200 | .ecode | Battle | known only | Damage: scales by the user's stage 0 and the target's stage 1. | finding
  - unnamed, at 0x3844a0 | 0x3844a0 | .ecode | Battle | known only | Hit rate: scales by the user's stage 3 and the target's stage 2. | finding
  - unnamed, at 0xf26f60 | 0xf26f60 | .ecode | Battle | known only | Turns stages 0, 1 and 3 into icon numbers 1 to 6, each with its turns. | finding
  - unnamed, at 0x2b9f50 | 0x2b9f50 | .ecode | Battle | known only | Writes a saved unit state back; sets stages 2 and 3 from one value. | finding

For #1734. In the unit record (the party unit at `G+0x228 + n × 0x16A8`, which the hits read as the battle record),
the byte at `+0x40 + k` is a signed stage from -3 to 3 and the byte at `+0x44 + k` its turns left, for `k` = 0 attack,
1 defence, 2 evasion and 3 hit. Confidence: high for the stages and their kinds; medium for "turns left", since the
code that counts them down wasn't found.

## Evidence

- **The layout.** `0x3e4370` (a stub into `0x462b650`, which Ghidra decompiled through) loops `k` from 0 to 35:
  it zeroes `+0x40 + k` for `k` below 4 and `+0x44 + k` for all 36, and clears bit `k` of the two words at `+0x30`. It
  then copies 16 bytes from `0x17d6c20` to `+0x84` (meaning `[NEEDS VERIFICATION]`). `0x3e82f0` does the same plus the
  knock-out reset. `0x3e4330` clears one `k` the same way. So there are 36 effects: the first four have a value byte
  and all have a turn byte. Effects 4 to 35 are flags (`0x3e6fa0` returns their bit), not read here.
- **The stages are signed, -3 to 3.** Callers cast `0x3e6fa0`'s byte to `char`. `0xf26f60` switches on stages 0, 1 and
  3: values 1, 2, 3 give icon numbers 4, 5, 6 and `0xff`, `0xfe`, `0xfd` give 3, 2, 1. The damage and hit-rate code
  indexes a 7-byte table at `3 + stage` for the user and `3 − stage` for the target, so a stage past 3 would read past
  its row.
- **The kinds.** In `0x385200`, for both damaging skill kinds (the skill's `+0x3` is 1 or 2; which is physical and
  which magic `[NEEDS VERIFICATION]`), the user's power is scaled by table byte `3 + stage 0` (`0x3e0fa0(0)`, offset
  3, or 10 when `0x3e7ea0` says the unit's kind at `+0x4` is 2) and the target's defence by `3 − stage 1` of the same
  table. In `0x3844a0`, the user's hit is scaled by `3 + stage 3` and the target's by `3 − stage 2` from table
  `0x3e0fa0(1)`. So 0 is attack, 1 defence, 2 evasion, 3 hit. That a positive stage is "up" is inferred from the
  icons above and the opposite index for the target; the tables' bytes weren't read `[NEEDS VERIFICATION]`.
- **Hit and evasion move together.** `0x2b9f50` writes stage 2 and then stage 3 from the same saved value; the save,
  `0x2ba800`, keeps stages 0, 1 and 2 only. `0xf26f60` shows icons for 0, 1 and 3 only. So the game treats hit and
  evasion as one buff; the mod says them as one when stage and turns match, and apart otherwise.
- **The turns.** `0x3e8aa0(unit, k, n)` writes `min(n, 3)` to `+0x44 + k`; `0x2b9f50` calls it after setting a stage
  that isn't 0, with the save's turn value, which `0x2ba800` sets to 3. `0xf26f60` pairs each stage with
  `0x3e7030`'s byte for the same `k`. `btl::action::Participate::vf34` (`0x18dfa0`) loops over all 36 effects and
  branches away on one that is set (`0x3e6fa0`) with a turn byte of 0 (`0x3e7030`). That reads as turns left, capped
  at 3; the countdown itself wasn't found in readable code `[NEEDS VERIFICATION]`.
- **Effect flags, a lead.** `0x385200` multiplies the damage of skill kind 1 when flag `0x11` is set and of kind 2
  when `0x12` is set, then marks it spent in `+0x38` (`0x3e43d0`); `0x383b10` checks flags 5 to 14 and `0x1a` per
  element. Their in-game names `[NEEDS VERIFICATION]`; the mod doesn't say them.
- **When a boost lands (logged).** In the 2026-12-15 by-ear session (below) an enemy's defence boost was a hit with no
  number on its target at 834051 ms, the situation banner `kind=2 id=38` (`DEFUP`) at 834052, and stage 1 at 1 with 3
  turns at the first read after both, 834171 ms. Reads came every 200 ms and a recording keeps only changed values, so the
  stage was still 0 at the read before. The banner was heard at 837092 only because it waited behind the action's line.
- **The stat banners.** By label in the build's `jyokyo_help_Message.msg` (English text, positions from 0), each names
  its stats, then `UP` or `DOWN`: `ATK`, `DEF`, `HIT`, `AVO`, `HIT_AVO`, `ATK_DEF`, or `STATUS` for all four, at 36 to 45,
  48, 51 to 60, 106, 107, 111, 112, 116, 119 and 120. `_ALL` at the end is the whole side. A `BIG_` prefix (85 to 104,
  108, 109, 113, 114, 117, 118, 121, 122) is a sharp change, `MIRYOU_` (6 to 10) the charmed unit's, with its name, and
  `ADD_STATUS_UP` and `ADD_STATUS_DOWN` (49, 61) a longer duration. 46 and 47 (`CRIUP`) are the critical rate, which has
  no stage. Which skills show which is `[NEEDS VERIFICATION]`.
- **Not found: which skills set them.** No readable caller of `0x3e8aa0` applies a skill (`0x3e8a90`'s callers weren't
  listed); the skill
  effect that sets a stage is in code not read (`.text1` or unanalysed). Which chapter 1 skills buff or debuff is
  `[NEEDS VERIFICATION]` by ear.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build` on
the build above, Windows 11 x64, 2026-12-09. Each line is one `pwsh scripts/dev/ghidra.ps1` query, run as batches.

1. `decompile 0x3e4370`, `disasm 0x3e4370` (one `JMP 0x14462b650`), `callers 0x3e4370`, `decompile 0x3e82f0`,
   `global 0x17d6c20`.
2. `decompile 0x3d28f0` and `callees 0x3d28f0`; `decompile 0x3844a0`, `0x383b10`, `0x385200`, `0x387090`, `0x387b70`.
3. `decompile` and `disasm 0x3e43d0`, `0x3e6fa0`; `callers 0x3e43d0`, `callers 0x3e6fa0`.
4. `decompile 0x2b9f50`, `0x2ba800`, `0xf26f60`; `decompile` and `disasm 0x3e8a90`, `0x3e8aa0`, `0x3e7030`;
   `decompile 0x3e4330`; `callers 0x3e8aa0`, `callers 0x3e7030`, `callers 0x2b9f50`, `callers 0x2ba800`;
   `decompile 0x18dfa0` (the turn check).

The stat banners: count the `@` labels in the extracted `message/system/jyokyo_help_Message.msg`, from 0.

The logged boost: our mod in dev mode (main 9476d690, the build above), recording with `battleWearOffs` on; F8 after the
enemy's skill wrote the recording. `BattleUnits.Buffs`, `Port.BattleHits.Observe` and `Port.BattleBanners.Shown` were read
from it, and the banner's id from the message log. Both logs stay outside the repository.

No `.text1` body was followed beyond what Ghidra's decompiler showed through `0x3e4370`'s jump. The function names
marked "our name" are ours; no game text is quoted.

## By ear

With `speech.battlePartyBuffs` on (testing, so a by-ear session has it) and `speech.battlePartyDetail` at "ailments
only":

1. In a chapter 1 battle, have a member cast a skill that raises a stat on an ally (Tarukaja, if the Seeker has it:
   [`new-skill-view-message-log-2026-12-01.md`](../raw-sources/new-skill-view-message-log-2026-12-01.md) lists it).
   Hold that ally's slot key. Expect "Attack up, 3 turns" or whichever stat the skill raises; note the turns said.
2. Hold the key again on each of the next turns. Expect the turns to drop by 1 and the line to go after the last.
3. If an enemy lowers a stat, or a member's skill raises hit and evasion, hold the key: expect "Defence down…" or "Hit
   and evasion up…". Note any skill whose line doesn't match the game's icons.
