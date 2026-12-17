# In battle, a party member's row flips only after a Formation press, and the game's stance banner follows it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-party-swap-and-formation-static.md`](battle-party-swap-and-formation-static.md),
  [`battle-formation-row-draw-static.md`](battle-formation-row-draw-static.md) and
  [`battle-situation-banner-text-static.md`](battle-situation-banner-text-static.md)
- **Functions:** none

For #2145, from by-ear session 2026-12-17, second sitting (main 416221a8), the mine boss fight. In a fight, every flip of
a member's Formation bit came 50 to 491 ms after a press of D-pad up or down (actions 89 and 90, Formation up and down,
`docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md`). Flips with no such press came only as a battle ended:
after the level-up screen, two members' bits cleared together, 3160 ms after the last D-pad press; after a game over,
71 s after one.

## Evidence

- 12 flips in the fight (the message log's `BattleFormation ... bit A -> B` records, from 1001351 to 1266477 ms), each
  preceded by a `pad-bits` record with `down=0x0010(DpadUp)` or `down=0x0040(DpadDown)` within 491 ms.
- After each of those flips, within 202 to 402 ms, a situation banner (`BattleMessageShow kind=2`): id 196 after a bit
  set, id 195 after a bit cleared, 12 of 12. In the situation file the two messages are labelled
  `jyokyo_helpText_TAIRETSU_BACK` and `jyokyo_helpText_TAIRETSU_FRONT`, so a set bit is the back row, as the Party
  screen's drawing says (`battle-formation-row-draw-static.md`).
- The banner's message has no `<V 0>`: the mod said it with no name of who, though the hook read a subject in slot 0
  (tag 2 with a small number, tag 4 when the protagonist moved; that these name the member is `[NEEDS VERIFICATION]`).
- 1299176 ms (stat points screen) and 1098672 ms (after a game over): bits cleared with no D-pad press within 3 s and no
  stance banner.

Whether a keyboard Formation key (Up, Down) behaves the same is `[NEEDS VERIFICATION]` by ear: this sitting used the pad.

## Steps

1. Dev-mode session log of 2026-12-17 14.59.17 (kept outside the repository): `message-log.txt`.
2. `grep "via=BattleFormation" message-log.txt` for the flips; for each, the last `pad-bits` record with a D-pad up or
   down press before it.
3. `grep "BattleMessageShow kind=2 id=19[56]" message-log.txt` for the banners.
4. The labels at those positions in the situation file, `message/system/jyokyo_help_Message.msg`, read as in
   `battle-situation-banner-text-static.md`.
