# The battle command panel's state goes from 0 to 27 after an action's last hit, before the player's menu

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`battle-command-panel-static.md`](battle-command-panel-static.md)
- **Functions:** none

For #1486. The command panel's state word (`+0x50`, the `via=BattleMemberTurn` log line) goes to 0 as a chosen command
runs, and from 0 to 27 between 0.7 and 1.9 s after that action's last hit, with no hit between. It then goes to 1 (the
open state) about 0.4 s later and stays there until the player presses. So 0 to 27 marks the action as settled, before
the player's menu; leaving 1 (what `MemberTurnLine` used before) can come 15 s later.

## Evidence

The maintainer's Debug message log of 2026-12-04 (Debug main `8b59548b`, Forsaken Tower), `via=BattleHitResult`,
`via=BattleMessageShow`, `via=BattleTurnIcons` and `via=BattleMemberTurn` lines, times in ms:

| Action | Banner | Hits | Panel 0 to 27 | 27 to 1 | Left 1 |
|---|---|---|---|---|---|
| Opening Volley (kind 0, id 225) | 1720885 | 1722555 to 1722628 | 1723333 | 1723734 | 1738432 |
| Slam Shatter (kind 0, id 349) | 1942973 | 1944414 to 1944681, then an ally +26 at 1945881 | 1946620 | 1947029 | 2106525 |
| kind 0, id 553 | 2113048 | 2115263 | 2115965 | 2116375 | 2120403 |
| kind 0, id 54 | 2123683 | 2125392, then an ally hit at 2126091 | 2126828 | 2127238 | 2127386 |

- In the whole session the panel went `0->27` 4 times, each followed by `27->1`; `22->0` 4 times, each just before a
  move banner (1942922, 2112993, 2123629, 2128350).
- The Opening Volley's player turn icons (`side=0 full=4`) came at 1721442, between its banner and its hits. Ended at
  the icons, its name was said alone (speech timing: queued 1721442 as `action-2`) and its numbers without a name when
  the panel left 1 at 1738443.
- For #2157, the maintainer's message log of 2026-12-17 (main `416221a8`, mine boss and earlier fights): the panel
  entered 1 58 times, each with the same member record as the frame before, and a new member's record was already in
  place at `0->27`. It stayed at 1 until the first press, once for 58 s (1 at 932457, left at 990104), and the member's
  turn line made on leaving 1 was said then, after the press. So `MemberTurnLine` now says it on entering 1.
- `[NEEDS VERIFICATION]`: what state 27 is in the panel's own code, whether an enemy's turn or an action that ends the
  player's turn shows 27, and the gap on longer animations (4 samples).

## Steps

1. Debug build, `speech.battleActionLines` on; play a battle with a first strike and a player skill on all enemies.
2. In the session's `message-log.txt`, filter `via=BattleHitResult`, `via=BattleMessageShow`, `via=BattleTurnIcons`
   and `via=BattleMemberTurn` lines and line each `panel state=27 was=0` up with the hits before it.
3. For the member record: filter `panel state=` lines and compare each `state=1` line's `member=` with the line before.
