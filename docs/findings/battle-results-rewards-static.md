# The results screen and Analyse fill their numbers through protected code; money and MAG are read from the purse

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** see Steps, and
  [`battle-exp-capture-by-ear-2026-12-01.md`](../raw-sources/battle-exp-capture-by-ear-2026-12-01.md) for the EXP and
  [`battle-results-screen-timing-by-ear-2026-12-01c.md`](../raw-sources/battle-results-screen-timing-by-ear-2026-12-01c.md)
  for when it lands; builds on
  [`money-follower-rank-and-shop-static.md`](money-follower-rank-and-shop-static.md),
  [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md) and
  [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md)
- **Functions:**
  - BattleResultDataDelete | 0x20b060 | .ecode | Battle | known only | `app::btl::ResultData::vf0`, frees a 0x18-byte object. | finding
  - BattleResultUpdate | 0xf1ee00 | .ecode | Battle | known only | `UUIC_Battle_Result::vf13`, the results component's state machine. | finding
  - AffinityTableParts | 0xbde390 | .ecode | Battle | known only | `AffinityTable::vf17`, binds the nine `parts_resist_table_status_n` parts. | finding

For #166, #164 and #255, a static spike: no `.ecode` code was found that holds a battle's EXP, money or spoils, or an
enemy's affinities, in a field the mod could read. So the mod reads the party's money and MAG at the battle's start and
after "Victory" and says the rise (`speech.battleRewards`, testing); EXP, spoils, affinities and Analyse wait for a live
read. Static only.

## Evidence

- **Results.** `app::btl::ResultData` (vtable `0x17d7240`) is 0x18 bytes (its deleting destructor `0x20b060` frees
  0x18), and nothing in analysed code but that destructor names the vtable, so it is built in protected code and is too
  small to hold the rewards itself `[NEEDS VERIFICATION]`. The results component `UUIC_Battle_Result` (vtable
  `0x224f938`) runs a state machine in `vf13` (`0xf1ee00`) whose data calls go through other objects' vtables; the
  related layouts are `ResultLayout`, `ResultBgLayout`, `ResultLevelUpLayout`, `ResultGrowParamLayout`,
  `ResultSkillGetLayout` and `RewardLine@result@layout@ui@app` (RTTI names in the exe). The 2026-11-23 review on #166
  found no text pane for the numbers either.
- **The purse.** Money is the game data block's `int` at `+0x22c58` (`GetMoney`, checked against the shop in session 5)
  and MAG the `int` at `+0x233fc`; both notes rate them high. Whether the game adds a battle's money before the results
  screen or as it closes is `[NEEDS VERIFICATION]`: the mod watches for 60 s after "Victory" either way.
- **Affinities.** `AffinityTable@common@layout@ui@app`'s `vf17` binds nine parts, `parts_resist_table_status_1` to `_9`,
  one per affinity, as the spec's nine. Its `vf16` and `AnalyzeInfoLayout`'s `vf16` and `vf20` (`0xb01bd0`, `0xae9e60`)
  pass the values on through calls into protected code (`0x153b69960`, `0x14acaae60`) or through vtables, so where
  an enemy's affinities and the player's knowledge of them live wasn't found `[NEEDS VERIFICATION]`. `AnalyzeInfoLayout`
  `vf20` hands ids `0xb41` to `0xb61` to `0xa700a0`; what they name is `[NEEDS VERIFICATION]`.
- **Conditions.** A hit row's `+0xC` and a unit's `+0x1c` share the condition bit space (the stun note), but
  `BadStatus_Message_1.msg`'s positions don't follow the bits: position 12 is KO, which is bit 19. Which bit is which
  condition is `[NEEDS VERIFICATION]`.

## 2026-12-01: by ear, and a second static look

- **By ear** (#1092, Debug on main `7b8e0dda`, build above): the enemy tables' sums said 495 EXP, 180 archetype EXP,
  355 money and 1039 MAG; the screen showed 1067, 467, 444 and 1559. The purse rose by 444 money and 1559 MAG as the
  results closed, so the purse's line is right and the tables' sums aren't what the game awards. The mod no longer says
  them; the awarded EXP stays unread.
- **By ear** (#255): the Analyse page showed affinities the mod's this-battle list hadn't found (a second weakness,
  immunities), so the game keeps its own record of known affinities: found through this probe, at `G+0x237f4`
  ([`analyse-known-affinities-static.md`](analyse-known-affinities-static.md)).
- **Static**: `UUIC_Battle_Analyze::vf13` (`0xf04ab0`), `UUIC_Common_BattleResult::vf13` (`0xf44a20`, an empty
  return), `result::RewardLine::vf16`, `vf42`, `vf43` (`0xb26a20`, `0xb243a0`, `0xb229e0`) and `Affinity::vf16`
  (`0xbf2af0`) only bind parts through `0x153b69960` (protected) or call through vtables; no field holding an awarded
  EXP or a known-affinity flag was found. Ghidra 12.2, `scripts/dev/ghidra.ps1 batch` with `vtable` on
  `BTLAnalyzeChoice_Data`, `UUIC_Battle_Analyze`, `UUIC_Common_BattleResult`, `result::RewardLine`, `LineWeak`,
  `Affinity`, then `decompile` on the addresses above.
- **Probe**: a Debug build now logs the game data block's changed `int`s (`capture data +0x… old>new`, first
  `0xac370` bytes, a word left out after 8 changes). The unit records sit in that block (`+0x228`, `0x16A8` each), so
  an EXP rise there would show; whether the known affinities live in it is open.

## 2026-12-01: the awarded EXP, logged

The probe's line from the by-ear session of 2026-12-01 (Debug on main `6487b762`, build above;
[`battle-exp-capture-by-ear-2026-12-01.md`](../raw-sources/battle-exp-capture-by-ear-2026-12-01.md)) answers the EXP:

- **Character EXP** is the `int` at unit `+0x24`. Units 1 to 5 and 8 each rose by the screen's 1067, so every member
  gains the same number, reserve members too.
- **Archetype EXP** is the current slot's EXP: each unit's other word sits at `+0xa4 + i × 0x5c`, slot `i`'s `+0xc`
  ([`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md)), and rose by the screen's 467. The
  slot matches the `u16 +0x94` that note's 2026-11-29 capture logged for units 2, 3, 4, 5 and 8; unit 1's
  `[NEEDS VERIFICATION]`.
- **When:** the line came at 241954 ms, 447 ms before the purse's line (said 500 ms after the purse holds), so the EXP
  lands as the results close, around when the purse rises, not when "Victory" plays. The money's own change isn't in
  the saved line, so which comes first is `[NEEDS VERIFICATION]`; the mod reads the EXP when the purse's line is due.
  A win that changes neither money nor MAG says no EXP.

So `speech.battleRewardExp` (testing) reads every unit's `+0x24` and current slot at the start wipe and as the purse's
rise settles, and says the largest rise in the purse's line. That the screen's EXP is always the largest rise (a
level-capped or knocked-out member, an archetype changed mid-battle) is `[NEEDS VERIFICATION]` by ear.

## 2026-12-01c: the awarded numbers weren't in anything the mod read while the results screen was up

For #1092's decision to speak while the screen shows its numbers, the by-ear session 2026-12-01c (Debug on `main`
91885fd6 with PR #1302, build above;
[`battle-results-screen-timing-by-ear-2026-12-01c.md`](../raw-sources/battle-results-screen-timing-by-ear-2026-12-01c.md))
logged the whole time the screen was up:

- **All four land on A.** The units' EXP (`+0x24`), their current slot's archetype EXP, money and MAG all changed
  within 10 ms of the pad's A (`0x4000`) that closed the screen, about 60 s after "Victory"; none changed before it.
  So the EXP rise isn't readable when the screen opens either, only the money's and MAG's.
- **What the screen leaves.** While it was up, the data block changed only at `+0x4650`, `+0x4660` and `+0x4664`
  (to 0, 1.5 s after "Victory") and `+0x23750` (333 to 334, 2 s after), none of them the screen's numbers, in the
  probe's first `0xac370` bytes; no `ui-anim` line and no message fetch was logged after "Victory". Its opening is still known only as "Victory" plus the
  cues 2 s later.
- **Still open.** Where the screen holds the numbers it draws (`ResultData` and `RewardLine` go through protected
  code, above) is `[NEEDS VERIFICATION]`: a live memory search for the shown numbers while the screen is up would
  find it. What the D-pad does on the screen is `[NEEDS VERIFICATION]`: no press was logged there.

## For the next session

A Debug build now logs, per `BattleHitResult`, the row's condition bits (`cond=`) and the unit's (`unitCond=`); per
enemy in `BtlPackageUpdate`'s list, the record's first 0x60 bytes (`head=`), to look for its enemy id (the banner's
`EnemyName.msg` serial less 122) and its conditions; and each change of the turn icons read (`BattleTurnIcons`), for
#254's unsaid mid-turn gain. Inflict poison and a stun, open Analyse on an enemy, and win a battle with the results on
screen for a few seconds.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-11-23; RTTI names by a byte search of
the exe for `.?AV` strings with `Result`, `Analy`, `Reward`, `Affin` or `Weak`.

1. `vtable app::btl::ResultData`, `app::ui::UUIC_Battle_Result`, `app::ui::UUIC_Battle_Analyze`,
   `app::ui::AnalyzeInfoLayout`, `app::ui::ope::BTL_AnalyzeChoice`, `app::ui::layout::common::AffinityTable`,
   `app::ui::ResultLayout`.
2. `global 0x17d7240`; `decompile 0x20b060`, `0xf1ee00`, `0xf1de70`, `0xae9e60`, `0xaea910`, `0xbf2b40`, `0xbde390`,
   `0xb0cb20`, `0xb01bd0`, `0xaedf30`, `0xd8f9c0`, `0xd93100`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
