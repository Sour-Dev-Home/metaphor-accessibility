# One battle action's hit results come at most 269 ms apart; the next result at least 467 ms later

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md)
- **Functions:** none

For #1679, which says each action line a settle time after the action's latest hit. The gaps between consecutive
`BattleHitResult` lines under 3 s, across every Debug message log from 2026-11-21 to 2026-12-05:

| Gap (ms) | Count |
| --- | --- |
| 0-49 | 61 |
| 50-149 | 87 |
| 150-299 | 5 |
| 300-499 | 3 |
| 500-699 | 53 |
| 700-999 | 12 |
| 1000-2999 | 124 |

- **Within one action** the widest gap was 269 ms: three hits on three enemies at 997120, 997388 and 997657 ms
  (2026-12-04c). Most actions' hits come 30 to 170 ms apart.
- **After an action's last hit** the closest next result came 467 ms later. All three 300-499 ms gaps are that
  (467 or 468 ms): an enemy hit, then a party member's result with no HP change, which says nothing (2026-11-24
  14.37.01 at 3971351 ms, session-2026-12-01d at 4016151, session-2026-12-01e at 1126557). The 500-699 ms group is
  almost all a party member's heal or no-HP effect about 0.53 to 0.70 s after an action's last hit, such as 924642 then
  925325 ms (2026-12-05 17.19.15).

So a settle of 400 ms after the latest hit keeps one action's hits in one line and ends before the follow-up heal. The
margins (131 ms and 67 ms) are thin; a frame hitch splitting one action is `[NEEDS VERIFICATION]` by ear.

## Before and after, both 2026-12-05 sessions

16 action lines with hits (15.17.55 and 17.19.15; one hitless line left out), from each line's `queued` and `started`
in `speech-timing.txt` against its last `BattleHitResult`:

| | Median | Worst |
| --- | --- | --- |
| Queued after the hit, before | 1.06 s | 3.04 s |
| Started after the hit, before | 3.59 s | 14.9 s |
| Queued after the hit, with the settle | 0.4 s | 0.4 s (0 on the battle-winning hit) |

## Steps

1. Debug builds, session folders under `%USERPROFILE%\Documents\MetaphorSessions\`.
2. For each `message-log.txt`, `grep -h "via=BattleHitResult"`, take consecutive first-column times and bucket the gaps
   under 3000 ms.
3. Read the lines around each gap of 150 to 999 ms for the sides, kinds and HP changes.
4. For the table above, match each `set=action` line in `speech-timing.txt` to the last hit result before it.
