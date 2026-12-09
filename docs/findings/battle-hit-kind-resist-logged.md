# A hit's popup kind is 0x1000 on a resisted hit

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md), which found the kinds with a number
  (1, `0x400`, `0x1000`), and [`battle-hit-kind-miss-null-logged.md`](battle-hit-kind-miss-null-logged.md)
- **Functions:** none

For #1763. The kind at `result+0x304` (`kind=` in the `BattleHitResult` log line) was `0x1000` on each hit a party
member took after the game's affinity read for that unit and the attack's element returned 50, and 1 after a read of
100. The `0x1000` hits took about half as much (3 to 4 against 7 or 8 later in the fight; 8 against 14 at its
start), and the maintainer heard the
protagonist take reduced damage from Resist at F8 mark 7. So `0x1000` is a resisted hit, with a number and the plain
style (`sub=0x1`). On an enemy it is `[NEEDS VERIFICATION]`: four enemy hits of the kind were logged in older
sessions, all much smaller than that enemy's other hits, but with no affinity read logged beside them.

## Evidence

Debug session 2026-12-08 run2 (main `b8daf254`; build in the issue, which the hook loader's build check matched, or
`BattleHitResult` would not have been hooked), the protagonist (`record=0x142ca7fc0`, slot 0). Each row is the last
`UnitAffinity` line for that unit from caller `0x38455b` before the hit, then the hit:

| Affinity ms | element | result | Hit ms | kind | sub | hp |
| --- | --- | --- | --- | --- | --- | --- |
| 2596970 | 6 | 50 | 2600554 | `0x1000` | 1 | -8 |
| 2601569 | 0 | 100 | 2603254 | 1 | 1 | -14 |
| 2684288 | 0 | 100 | 2687343 | 1 | 1 | -7 |
| 2688983 | 6 | 50 | 2691198 | `0x1000` | 1 | -4 |
| 2748695 | 6 | 50 | 2752280 | `0x1000` | 1 | -4 |
| 2753290 | 0 | 100 | 2754980 | 1 | 1 | -8 |
| 2862140 | 6 | 50 | 2864355 | `0x1000` | 1 | -4 |
| 2884206 | 6 | 50 | 2887786 | `0x1000` | 1 | -3 |
| 2888796 | 0 | 100 | 2890491 | 1 | 1 | -8 |

The hit at 2691198 ms is the one before F8 mark 7 (2698658 ms, `report-log.txt`), heard as resisted. The same read
gave 150 before weak hits on an enemy (2629350 ms, element 6, `result=150`, then `kind=0x1 sub=0x4` at 2631035 ms), so
`result` reads as the damage percentage `[NEEDS VERIFICATION]` beyond these samples. One more party sample, 2026-12-04c
run1: `result=50` (element 5) for unit 3 at 879921 ms, then its hit `kind=0x1000 hp=-44` at 881930 ms.

Enemy samples, with no affinity read logged (the `UnitAffinity` probe came later): session-2026-11-29 at 4040230 ms
(`hp=-34`, where the same enemy took 542 and 665 from weak hits), 4679811 and 4685112 ms, and session-2026-11-30b at
4150107 ms. No `kind=0x1000` hit had a style other than 1, so a resisted critical is unseen.

## Steps

1. Debug build, session folder `%USERPROFILE%\Documents\MetaphorSessions\2026-12-08\run2\`.
2. `grep "via=BattleHitResult" message-log.txt` and tally `kind=` with `sub=`: 65 `kind=0x1 sub=0x1`, 4 `kind=0x1
   sub=0x4`, 5 `kind=0x1000 sub=0x1`, 1 `kind=0x4`.
3. `grep "via=UnitAffinity\|via=BattleHitResult" message-log.txt | grep 0x142ca7fc0`, keep the `caller=0x38455b`
   affinity lines and the hits, and pair each hit with the read before it.
4. For the older sessions, the same `kind=0x1000` grep, then the hits on the same `record=` in that battle.
