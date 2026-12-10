# Buffs and ailments wear off as a unit's turn comes round, each with a nameless situation banner

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
  (one session log)
- **Sources:** none, see Steps; builds on
  [`battle-unit-buffs-and-debuffs-static.md`](battle-unit-buffs-and-debuffs-static.md),
  [`battle-unit-condition-word-written-after-the-popup-static.md`](battle-unit-condition-word-written-after-the-popup-static.md)
  and [`battle-situation-banner-text-static.md`](battle-situation-banner-text-static.md)
- **Functions:**
  - btl::action::Participate::vf34 | 0x18dfa0 | .ecode | Battle | known only | At a unit's turn: calls 0x18cd70 when an effect is set with 0 turns left, else 0x1c3520 when the unit has any condition bit below 0x1000000. | finding; docs/findings/battle-unit-buffs-and-debuffs-static.md
  - BuffsWearOff | 0x18cd70 | .ecode | Battle | known only | Our name: clears each effect 0x199990 lists (0x3e4330) and queues its end banner. | finding
  - ExpiredEffects | 0x199990 | .ecode | Battle | known only | Our name: lists the effects 0 to 35 that are set (0x3e6fa0) with a turn byte of 0 (0x3e7030). | finding
  - EffectEndBanner | 0x3e6f60 | .ecode | Battle | known only | Our name: returns effect k's end banner, the u32 at 0x279c658 + k × 0xc. | finding
  - AilmentsWearOff | 0x1c3520 | .ecode | Battle | known only | Our name: counts each condition down in its own byte, and at 0 takes it off (0x3e4310) and queues banner 2, or 214 for 0x40000. | finding
  - JyokyoHelpQueue | 0x326d90 | .ecode | Battle | known only | Our name: appends a situation banner request (id, unit, condition) to btl::GUI::JyokyoHelp's list. | finding

For #164. A buff, debuff or ailment ends by itself in one place, `btl::action::Participate::vf34`, as the unit's turn
comes round: a buff stage whose turns reached 0 is cleared, and an ailment whose own count ran out is taken off. Each
end queues one of the game's situation banners ("Attack returned to normal!", "Recovered from …!"), which name no
unit. The mod already says those banners (`BattleBanners`), and already reads the stages and the condition word, so a
loss in the unit record next to such a banner says who lost what. Confidence: high that these functions clear the
effect and queue the banner; medium that `vf34` runs at the unit's turn (one session log, below); where the buff turn
byte counts down is still not found.

## Evidence

- **The turn check.** `vf34` loops `k` from 0 to 35 and calls `0x18cd70` when `0x3e6fa0` (the effect is set) is true
  and `0x3e7030` (its turn byte) is 0. Otherwise, when `0x3e4010(unit, 0xffffff)` finds a condition bit, it calls
  `0x1c3520`.
- **Buffs.** `0x18cd70` gets the list from `0x199990`, then for each effect clears it with `0x3e4330` (stage, turns and
  bit, as the earlier finding has it) and queues a banner through `0x326d90`: `0x45` when all four stages end
  together, else `0x3e6f60(unit, k)`. The table at `0x279c658` (12 bytes a row, first `u32` the banner) holds 63, 64,
  66 and 65 for stages 0 to 3, 68 for effect 4, and 138, 169, 180, 182 and 245 for effects 25, 31, 32, 33 and 35; the
  rest are -1. Banner 67 (`RESET_HIT_AVO`), which the log below shows, is in neither: which path queues it, a case in
  `0x18cd70` for hit and evasion together or another caller, is `[NEEDS VERIFICATION]`.
- **Ailments.** `0x1c3520` walks the unit's condition bits. For each it lowers a byte in the participant object
  (`+0x18f + i`) after a roll, or zeroes it, and at 0 takes the bit off with `0x3e4310`, then queues banner 2 with the
  bit as the request's condition, or banner `0xd6` (214) when the bit is `0x40000`.
- **The banners.** By label in the build's `jyokyo_help_Message.msg` (Steam build 18330018's English text, positions
  from 0): 2 `BAD_RECOVER`, 63 to 69 `RESET_ATK`, `RESET_DEF`, `RESET_HIT`, `RESET_AVO`, `RESET_HIT_AVO`, `RESET_CRI`
  and `RESET_STATUS`, 138 `HATE_OVER`, 169 `BAD_BLOCK_OVER`, 180 `CURE_AUTO_OVER`, 182 `REVIVAL_AUTO_OVER`, 214
  `KIZETSU_KAIFUKU` and 245 `ALL_BARRIER_OVER`. None has the `<V 0>` name slot; the two recoveries name the condition
  through a `<CONDITION …>` tag the mod says as "condition". Whether other code (a cure skill, say) shows any of these
  is `[NEEDS VERIFICATION]`: `0x326d90` has about 60 callers, not read.
- **In play.** Session 2026-11-22-c (Debug, game build above), dev-mode message log: after an enemy turn's last hit at
  1380064 ms, `kind=2 id=63` at 1382209 ms and `kind=2 id=67` at 1383214 ms, both with the player's side and three full
  icons, said as "Attack returned to normal!" and "Hit rate and evasion returned to normal!", then "Pass to next ally".
  `kind=2 id=2` came the same way at 1355988 ms ("Recovered from condition!"). So the ends come at the side's turn
  start, a second apart, before the first member acts. Whether each later member's ends come as the turn passes to
  them is `[NEEDS VERIFICATION]` by ear.
- **Not found.** The code that lowers a buff's turn byte. The ailment counts are in the participant object, not the
  unit record, so the mod can't say an ailment's turns left.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build`
on the build above, Windows 11 x64, 2026-12-09. Each step is a `pwsh scripts/dev/ghidra.ps1 batch` line.

1. `callers 0x3e8aa0`, `callers 0x3e7030`, `callers 0x3e4330`, `callers 0x3e4310`, `callers 0x3e8a90`.
2. `decompile 0x18dfa0`, `decompile 0x18cd70`, `decompile 0x199990`; `callers 0x18cd70`, `callers 0x199990`.
3. `decompile 0x3e6f60`, `global 0x279c658`, `decompile 0x326d90`, `vtable btl::GUI::JyokyoHelp`.
4. `decompile 0x1c3520`: the byte at `+0x18f + i`, the `0x3e4310` call and the two `0x326d90` calls.
5. The table: map RVA `0x279c658` to its file offset through the exe's section headers and read 36 rows of three
   `u32`s (a short local script, not kept).
6. Banner positions: count the `@` labels in the extracted `message/system/jyokyo_help_Message.msg`, from 0.
7. Log: in the session's `message-log.txt`, `grep -n "kind=2 id=\(2\|63\|67\) "`, and read the transcript around them.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. No decompiled output is quoted.
