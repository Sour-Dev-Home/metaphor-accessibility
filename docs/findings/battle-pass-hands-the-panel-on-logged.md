# After a pass, the command panel opens for the next member, so the member turn line names who acts next

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-escape-pass-retry-signals-logged.md`](battle-escape-pass-retry-signals-logged.md),
  [`battle-command-panel-returns-after-an-action-logged.md`](battle-command-panel-returns-after-an-action-logged.md)
  and [`battle-command-panel-member-record-static.md`](battle-command-panel-member-record-static.md)
- **Functions:** none

For #261. A pass ends the passer's panel like any command: its state (`+0x50`) goes to 26, then 0 as the Pass banner
(kind 2, id 210) shows. It comes back through 27 and opens (state 1) with the next member's record at `+0x128`. The
member turn line (`battleMemberTurn`, #252) speaks as the panel enters state 1, so after a pass it names the member who
acts next, after the turn line's new icon count. No turn-order queue needs reading for this. Two passes were logged.
Whether a pass with other members waiting always goes to the next slot is `[NEEDS VERIFICATION]` by ear.

## Evidence

The maintainer's Debug message logs, `via=BattleMessageShow` and `via=BattleMemberTurn` lines, and the speech timing log;
times in ms, member records as logged.

| Log | Pass banner | Panel 26 to 0 | 0 to 27 | 27 to 1 | Member at 1 |
|---|---|---|---|---|---|
| 2026-12-05 15.17.55 | 1111816 | 1111816 (record `0x142cb1e58`) | 1112975 | 1113385 | `0x142cada60`, another member |
| 2026-12-08 run2 | 2427574 | 2427574 (record `0x142ca7fc0`) | 2430468 | 2430872 | `0x142ca7fc0`, the same member |

In the 2026-12-05 log, speech after the banner went: the banner's line at 1111814, then the turn line's
"Half turn gained, 3 actions, 1 half action" at 1112723, then the next member's turn line at 1114348. The member's line
came at the player's first press because that build spoke on leaving state 1. Since #2157 it speaks on entering state
1, which here is 1113385. The 2026-12-08 pass came back to the same member. Their icons had changed, so the line says
them again.

## Steps

1. In the local session folders, find the message logs holding both `panel state=` and `kind=2 id=210`
   (`grep -l`). Two do: 2026-12-05 15.17.55 and 2026-12-08 run2.
2. From each banner, list the next `via=BattleMemberTurn panel state=` lines, and read that session's
   `speech-timing.txt` between the banner and the next press.
3. The game text in those logs (names, banner text) stays local; only states, ids, times and record addresses are
   kept here.
4. `tests/Metaphor.Features.Battle.Tests/MemberTurnLineTests.cs` replays both sequences
   (`APassSaysTheNextMemberAsTheirPanelOpens`, `APassBackToTheSameMemberSaysThemAgain`).
