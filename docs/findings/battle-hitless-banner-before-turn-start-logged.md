# Only the Opening Volley's banner came before a turn start with its hits still to come

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-command-panel-returns-after-an-action-logged.md`](battle-command-panel-returns-after-an-action-logged.md)
- **Functions:** none

For #1486. A move banner followed by the player's turn icons rising to full with no hit between happened three times in
the maintainer's Debug message logs, each the battle's first turn, banner id 225 (the Opening Volley), its hits after
the icons. So an action kept open across a turn start for its hits is the battle's first turn only; a later hitless
action (a buff) is over by the turn start. `[NEEDS VERIFICATION]`: an enemy's buff right before the player's turn
(none logged), and an enemy first strike.

## Evidence

Every session folder's `message-log.txt` with battles (2026-11-24 to 2026-12-04), `via=BattleMessageShow kind=0`,
`via=BattleHitResult` and `via=BattleTurnIcons` lines, times in ms:

| Session | Battle scene on | Banner | Icons `side=0 full=4` | First hit after |
|---|---|---|---|---|
| 2026-11-29 | 3978672 | 3978796, id 225 | 3979448 | 3979469 |
| 2026-11-30b | 3885726 | 3885854, id 225 | 3886009 | 3886529 |
| 2026-12-04 | (before 1720885) | 1720885, id 225 | 1721442 | 1721557 |

Every other banner followed by a player-side icon change had at least one hit between them; the four with none on the
enemy side (2026-11-24) were enemy icon spends a few ms after the banner, not turn starts.

## Steps

1. In each `message-log.txt`, keep those three kinds of line in order.
2. For each banner, count the `via=BattleHitResult` lines before the next `via=BattleTurnIcons` line, and list the
   banners with none.
