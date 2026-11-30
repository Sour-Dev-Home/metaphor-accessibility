# The archetype rank-up screen after a battle logs no message fetch and no layout animation

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`battle-results-text-labels-logged.md`](battle-results-text-labels-logged.md)
  and [`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md)
- **Functions:** none

For #1093. In one won battle whose results led to Hulkenberg's archetype ranking up from 9 to 10, the Debug log has no
`resolve` line naming a rank, an archetype or a rank-up, and no `ui-anim` line between the battle's end and the return
to the field except the results layouts' as they close (`ResultLayout`, `ResultBgLayout`, `ResultLevelUpLayout`). So
the screen's text, if it is message text at all, is fetched some way the mod doesn't log. Confidence: low that the
screen has no hook point (one battle, two probes); medium that the mod can say it from the units' ranks instead.

## Evidence

Times are the session's milliseconds.

- **Victory** at 4 394 533 (`queued: Victory`), the results' labels at 4 394 767 to 4 394 813, as in the results note.
- **The purse rose** at 4 473 960 (`capture purse`), one line after a pad press at 4 473 959, about 79 s after
  "Victory"; the level-up labels (`System_LVUP_GUIDE`, `System_LVUP_GUIDE_02`, the stats) resolve at 4 474 027.
- **The field returns** after the pad press at 4 498 630: the three results layouts animate at 4 498 631 and the field
  scene's requests start at 4 499 123.
- Between 4 394 813 and 4 498 631: no `ui-anim`, and only the `resolve` lines above. Which of those two screens the
  rank-up was, and whether the ranks rise with the purse, is `[NEEDS VERIFICATION]`.

## Steps

Debug build of main `53c3c73b`, by-ear session of 2026-11-30 evening (`results.md`: "#1093 rank-up: FAIL, silent").
In the session's `message-log.txt`, keep lines from 4 394 000 to 4 500 100 ms and list those that aren't `request` or
`register` lines; list the `request` lines' distinct kinds; `grep -i "rank\|archetype"` the `resolve` lines.
