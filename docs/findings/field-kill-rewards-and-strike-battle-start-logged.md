# A field kill raises the purse and the units' EXP at once, and a struck enemy's battle opens with start wipe 906 or 907

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`field-enemy-strikes-and-notice-static.md`](field-enemy-strikes-and-notice-static.md),
  [`battle-results-rewards-static.md`](battle-results-rewards-static.md) and
  [`battle-turn-side-start-and-end-layouts-logged.md`](battle-turn-side-start-and-end-layouts-logged.md)
- **Functions:** none

For #696. The field Result box's text is set in protected code, but its numbers show as a rise in the purse (money,
MAG) and in each party unit's EXP and archetype EXP within 40 ms of a field enemy's HP read at 0. And every
non-ambush battle in the 2026-11-29 to 12-01e Debug logs opened with `BattleCutInWipeLayout` animation 906 or 907
right after an engage press; the ones checked followed field strikes, bar one 907 with no strike seen. Whether the rise is exactly what the box shows, and what 906 and 907
mean, is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **Rewards.** In the 2026-12-01c log (kept local), the line after `field strike hp=888->0` (1802458 ms) is
  `capture purse money=704996 mag=27721` (34 ms later), up 63 and 92 from the previous purse line, and a `capture data` line with
  several `+47` and `+23` rises in the game data block, the step a won battle's EXP and archetype EXP take in the units
  (`UnitExp`, [`battle-results-rewards-static.md`](battle-results-rewards-static.md)). The next kill (1803768 ms) did
  the same: money +63, MAG +92, the same `+47`/`+23` rises. No `ui-anim` names a reward layout in between; only
  `FieldRewardBgLayout` 3136, which plays with the field HUD's other layouts.
- **Probe.** The Debug probe on `UUIC_Field_Reward::vf5` (`FieldRewardRequest`, `0xfcb860`) logged nothing in any
  session that had a field kill: it wasn't installed in them.
- **Battle start.** Per session, `BattleCutInWipeLayout` played: 906 once each in 11-29, 11-30b, 12-01 and 12-01b, twice
  in 12-01d; 906 and 907 in 12-01c and 12-01e. In 12-01e, 906 (1014002 ms) came after a strike logged `stunned=True`
  and pad `0x1000` (1012803 ms); 907 (1509250 ms) after strikes logged `stunned=False` and pad `0x1000`
  (1508129 ms). In 12-01d both 906 starts followed `stunned=True` strikes and `0x1000`. The 12-01c 907 start followed
  `0x1000` with no strike seen in the nearby list. The 11-29 to 12-01b starts weren't checked for strikes. 910 (the
  ambush) didn't occur in these logs.
- **Not seen.** Whether the Result box takes free roam away, and whether it lists items or a "Press A" prompt for a
  field kill, `[NEEDS VERIFICATION]`.

## Steps

1. Build the mod in Debug with the field testing settings on, play the first dungeon, and keep the message log.
2. Grep the log for `strike hp=[0-9]+->0 ` and read the `capture purse` and `capture data` lines after each.
3. Grep it for `BattleCutInWipeLayout` and read the `field strike` and `input pad0` lines in the 15 s before each.
