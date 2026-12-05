# A hit's popup kind is 4 on a miss and 0x100 on a nulled hit

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md), which found the three kinds without a
  number (4, `0x100`, `0x200`)
- **Functions:** none

For #1679. Every `BattleHitResult` line in the Debug message logs of 2026-11-21 to 2026-12-05 counted by kind: 467
`kind=0x1 sub=0x1`, 125 `kind=0x1 sub=0x4`, 5 `kind=0x1 sub=0x2`, 25 `kind=0x1000`, 3 `kind=0x4`, 1 `kind=0x100`, and
no `kind=0x200`.

- **`0x100` is a nulled hit** (one sample). At 916652 ms (2026-12-05 17.19.15) a party skill's result on an enemy was
  `kind=0x100 hp=0`, and the same millisecond the mod's affinity tracker logged
  `EnemyAffinities found id=49 element=Electric flags=Null kind=0x100`: the enemy table's row nulls that element. The
  turn line then said "Turn lost, 1 action". More samples `[NEEDS VERIFICATION]`.
- **4 is a miss** (inferred from three samples). Each came from an enemy's attack on the whole party: three party
  members took damage (`kind=0x1`) in the same millisecond and one got `kind=0x4 hp=0` (2026-11-22 16.44.23 at 1247528
  ms, 2026-11-23 19.22.38 at 1738170, 2026-12-04b run2 at 1454954). In the last, the game's `UnitAffinity` read for
  that member and the attack's element, at 1453053 ms, gave `result=100`, a plain affinity, so the hit was neither
  nulled nor resisted. A miss is the result left; heard or seen as one `[NEEDS VERIFICATION]`.
- **`0x200`** never appeared, so which result it is (a block, perhaps) is `[NEEDS VERIFICATION]`.

## Steps

1. Debug builds, session folders under `%USERPROFILE%\Documents\MetaphorSessions\`.
2. `grep -h "via=BattleHitResult" */*/message-log.txt */message-log.txt | grep -o "kind=0x[0-9a-f]* sub=0x[0-9a-f]*" | sort | uniq -c`
   for the counts.
3. `grep "kind=0x4 \|kind=0x100 "` for the samples, then read each one's message log a few seconds either side for
   `EnemyAffinities`, `UnitAffinity` and the other `BattleHitResult` lines.
