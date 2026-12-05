# A field enemy can start a chase straight in AI state 5 or 6, so "noticed" is 5, 6, 30 or 31

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (the Debug build's `field enemy ai` log lines)
- **Sources:** [`field-enemy-awareness-static.md`](field-enemy-awareness-static.md),
  [`field-enemy-strikes-and-notice-static.md`](field-enemy-strikes-and-notice-static.md),
  [`field-enemy-sight-zones-static.md`](field-enemy-sight-zones-static.md)
- **Functions:** none

For #649 and #693. Every enemy's controller builds the same 40-state table (`fldCharaCtrl_Enemy::vf3`), so a state
index means the same for every enemy type; types differ in which states they pass through. An enemy notices the player
either through state 30 or 31, or by going **straight from a calm state into 5 or 6**. In the order of the 40 names
in `.udata` those are `Attack` and `AttackWait`, which fits everything logged. The mod's "noticed" test is now any of
5, 6, 30 or 31, current or requested. States 3 and 4 carry a chase on, but enemies also sit in them far from the
player, so they're left out. Since the by-ear session of 2026-12-05, a chase that starts in 5 or 6 plays no "noticed"
cue, because the game plays its own attack sound; it still counts as a chase, so its end plays "gave up".

## Evidence

- **By ear, 2026-12-01c** (Debug, main `91885fd6`). At F8 mark 31 (3502800 ms) the maintainer was spotted and chased,
  and the game played its own alert. The circling enemy (calm states 10 and 11) logged `11->5` at 321 units,
  then `5->6`, `6->3`, `3->4` and `4->3`, and never 30 or 31, so the old test (30 only) played no cue.
- **The six Debug logs of 2026-11-29 to 2026-12-01c** (kept local):
  - 31 changes go from a calm state (0, 1, 2, 8, 9, 10 or 11) straight into 5 or 6, at 274 to 2492 units from the
    player (median 715). Of the 57 changes out of 5 or 6, 16 go between the two, 39 into 3, 4, 38, 28, 23,
    35 or 14, and only 2 back to a calm state (0).
  - 51 changes go from a calm state into 30 or 31, then into 3, 4 or 38 (once `31->5`), as #649's first design
    expected.
  - 15 of the 16 moves from 3 or 4 into 5 or 6 are by an enemy first read in 3 or 4, and 21 moves go from 5 or 6 back
    into 3 or 4 mid-chase. So 3 and 4 are never taken as the calm state an enemy gives up into.
  - 73 first reads find an enemy already in 3 or 4 more than 3000 units away (up to 5775), and `28->3` and `28->4`
    happen 4400 to 5600 units away. So 3 and 4 alone aren't a notice.
- **The names fit the low indices.** 8 and 9 alternate like `Patrol` and `PatrolWait`, and 10 and 11 like
  `CirclePatrol` and `CirclePatrolWait`. The stagger code in `fldEnemy::vf58` skips states 5 and 6
  ([strikes finding](field-enemy-strikes-and-notice-static.md)), which fits an attack in progress. Once, a circling
  enemy went `10->2` (`Discover` in that order) and then `2->5` at 1222 units. 2 is left out until it repeats.
  The names are a fit, not a proof: `[NEEDS VERIFICATION]` for every name, 5 and 6 included, and 30 and 31 would be
  `Appear` and `SwordStart` in that order.
- **A chase ends through 14 and 15** (#649). By ear 2026-12-01d (Debug, main `fdde5ae2`, F8 mark 5), enemy n=45
  went `4->14`, `14->38`, `38->15`, never back in a calm state, then `15->5` at 241 units and attacked again, so the
  mod, which waited for the calm state, played neither "gave up" nor a second "noticed". Across the eight Debug logs
  of 2026-11-29 to 2026-12-01e (kept local), all 9 entries into 14 come from 3, 4 or 6 and all 9 exits go into 38; all 13 entries
  into 15 come from 38, and the exits go into a calm state (10 twice, 1 once) or 5 (once). 14 is entered 1559 to 4693
  units from the player. So the mod now takes entering 14 or 15 as giving up. In the name order, 14 and 15 are `Lost`
  and `LostWarn`, which fits, but the names are `[NEEDS VERIFICATION]`.
- **2026-12-04c run 2 fits** (Debug build of main from 2026-12-04; the session notes don't record the commit
  `[NEEDS VERIFICATION]`; its `message-log.txt` and `transcript.txt` are kept local): of 480 `enemy ai`
  lines, all 10 entries into 15 come from 38, 7 of them by enemies the mod had marked noticed, between 596333 and
  601618 ms at 3060 to 5625 units, after the mod said "Enemy noticed you" at 584762 ms (transcript). The one entry into 14
  came from 4 (591868 ms, noticed). No exit from 15 is logged before the enemies left the radius. So 14 and 15 still
  hold as the give-up edge; the cue's sound is the open by-ear question, not the state (#649).
- **2026-12-05 by ear** (Debug, main `8ae05fd0`, same game build; `message-log.txt` kept local). Of 325
  `enemy ai` lines, 31 changes made the mod mark an enemy noticed: 19 into 30 or 31 (from calm states 8, 10 or 11,
  from 15, or once from 38) and 12 into 5 or 6. Only 2 of the 12 came from a calm state (`8->5`, `10->5`); the rest
  were first reads already in 5 or 6 (5), or `3->5`, `23->6` and `15->5`. The maintainer asked for no "noticed" cue on
  an attack, since the game's own attack sound covers it. Most 5 and 6 entries lead into 3, 4, 14 or 38, a chase
  ([evidence above](#evidence)), so the mod still counts one as a chase and plays "gave up" when it ends.
- **Not chase ends.** 38 (`InitTurn` in that order) goes back into the chase as often as out of it: `38->4` 18 times,
  `38->6` and `38->31` once, beside `38->15` 13 times and `38->1` 8 times. 23 (`Warp`) goes into 4, 5 or 6 every time
  (5 exits). Neither ends a chase, and neither is taken as the calm state an enemy gives up into: n=230 on
  2026-11-29b went `-->4`, `4->38`, `38->6`, `6->4`, `4->38` mid-chase. Back in the calm state still counts as giving up too; that edge is
  `[NEEDS VERIFICATION]`.

## Steps

1. Debug build with `field.enemyAwareness` on (it logs every enemy state change within the nearby radius, five times a
   second). Play, and press F8 when an enemy notices you.
2. In each session folder, `grep "field enemy ai" message-log.txt`. Count the changes with
   `grep -o "state=[^ ]*" | sort | uniq -c`, and read the distance at the end of each line.
3. `scripts/dev/session-marks.sh <session folder> <report-log>` puts the F8 marks beside the log.
