# A hit's popup style is 2 on a critical and 4 on a weakness; a weak hit turns a full turn icon half

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-hit-result-hp-left-static.md`](battle-hit-result-hp-left-static.md) and
  [`turn-icon-count-changes-static.md`](turn-icon-count-changes-static.md)
- **Functions:** none

For #695. The sub-kind at `result+0x306` (`sub=` in the `BattleHitResult` log line), which picks the popup's style,
was 2 on the one hit the maintainer heard as a critical, 4 on each hit after which a full turn icon turned half (the
press-turn mark of a weakness), and 1 on every other hit. The critical rests on one sample `[NEEDS VERIFICATION]` on
more. A critical halves an icon too (the session's `results.md`), so the icons alone can't tell the two apart: the weak
reading is checked only at 301337 ms, where the Analyse line said "Spear Scourge Malmorta. Weak to Strike. ... HP 289
of 1320" (`transcript.txt`, 366476 ms; Crushing Fist is Strike, and the hit left `hpLeft=289`). The other two `sub=4`
rows are `[NEEDS VERIFICATION]` as weak.

## Evidence

One Debug session, 2026-12-01 (main `7b8e0dda`), 18 `BattleHitResult` lines, and the `BattleTurnIcons` lines
(`full`, `half`) for the player's side:

| ms | Hit | sub | Icons before → after |
| --- | --- | --- | --- |
| 301337 | Crushing Fist, 583 | 4 | 4 full → 3 full, 1 half |
| 528518 | Hamaon, 812, defeated | 4 | 3 full → 2 full, 1 half |
| 539126 | Blizzaton, 630 | 1 | 2 full, 1 half → 2 full |
| 546225 | Crushing Fist, 444, defeated | 4 | 2 full → 1 full, 1 half |
| 1022335 | Power Thrust, 1474 (heard as a critical) | 2 | not read: the battle scene read `class=none` all battle |

The plain hit spent the half icon first, as the static note's ordinary branch has it. One more `sub=4` hit (1120736
ms, 2723, defeated) fell in the battle with no icon reads; the other 12 lines are `sub=1` (party heals and hits). The 1022335 ms battle (Trove Imitec) never read as a battle scene, so the turn line and its
icon reads were off there `[NEEDS VERIFICATION]`: why that battle's scene class reads as none.

## Steps

1. Debug build, session folder `%USERPROFILE%\Documents\MetaphorSessions\session-2026-12-01\`.
2. `grep "via=BattleHitResult" message-log.txt` for `sub=`; `grep "icons side=" message-log.txt` for the icons.
3. Match each by time with `transcript.txt` (the spoken hit and the "n actions" line after it).
