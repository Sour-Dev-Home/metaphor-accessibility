# A party unit's level is the short at +0x20; its max HP is in no unit-record word the captures saw

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** [`party-unit-level-and-hp-capture-2026-12-01c.md`](../raw-sources/party-unit-level-and-hp-capture-2026-12-01c.md);
  builds on [`level-up-point-distribution-choice-static.md`](level-up-point-distribution-choice-static.md) and
  [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md)
- **Functions:** none

For #1101 and #1287. A party unit's level is the `short` at unit `+0x20`, which the mod now reads for the camp Party
rows (testing setting `partyLevel`). Its max HP was found in no word of the unit record, so the Party rows and the
battle HP key still say max HP only once a hit has shown it.

## Evidence

- **Level.** Statically, `0x3e62d0` returns the `short` at unit `+0x20` and `UnitStatGrowthSum` sums stat gains up to
  that level ([level-up note](level-up-point-distribution-choice-static.md)). In the 2026-12-01c capture, unit 1's
  `+0x20` went from 1 to 60 as the save loaded and back to 1 with its HP and MP; the other units sat at 3, 8, 22, 34,
  41 and 46 before going to 1, rising with their `+0x14` word (and, where it changed, their HP). That 60 is the protagonist's shown level, and that Strohl's unit
  holds 59, are `[NEEDS VERIFICATION]` by ear: the save's load line was cut off after unit 1.
- **Max HP.** The game computes it in `.text1` (`UnitGetMaxHP`'s target `0x46555e0`;
  [party unit note](menu-values-party-unit-static.md)), which the mod doesn't follow. The captures agree: across three
  sessions' logs only `+0xc`, the current HP, ever held a unit's `hpMax` from its `BattleHitResult` lines (units 1, 3,
  5 and 8: 550, 527, 441 and 546). Unit 1's `+0x14` was 543 against a max of 550, so `+0x14` isn't the max; what it is
  stays `[NEEDS VERIFICATION]` (a base before gear is a guess). Words the captures never saw change, and unit 1's past
  `+0x164` at the load, weren't checked.

## Steps

1. Run a Debug build with the `capture data` probe (PR #1247) and load a save; open the camp Party list; fight a
   battle in which allies are hit.
2. Map each `capture data` offset `o` in the block to unit `(o − 0x228) / 0x16A8` and offset `(o − 0x228) mod 0x16A8`.
3. Compare each ally's `hpMax` from its `request via=BattleHitResult ... side=Ally ... unit=N` lines with every word of
   unit `N` in the captures.
4. Next step for the max: a capture with the load line uncapped, or a read of the whole unit record at a known full
   HP, to rule out a field the diff never showed.
