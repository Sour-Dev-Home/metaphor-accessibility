# What the mod read while a won battle's results screen was up, from the by-ear session 2026-12-01c (#1092)

- **Source:** the mod's message log from the maintainer's by-ear session 2026-12-01c (Debug, `main` 91885fd6 with
  PR #1302, which has the `capture data` probe of PR #1247 and the `capture purse` line). The lines from "Victory" at
  1451594 ms to the results line said at 1512064 ms, filtered to everything but the per-frame `request via=BattleScene`
  lines; F8 mark 12 at 1461664 ms, when the maintainer read the screen out (EXP 1067, archetype EXP 467, money 444,
  MAG 1559). Only times, offsets, numbers, cue ids and input bits are kept; the log holds game text, so it stays local.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## The lines, in order

| ms | What |
| --- | --- |
| 1451594 | "Victory" said; cues 42 and 1090; `ui-anim` `TurnInfoLayout` 2572, `KingLayout` 1012 |
| 1453087 | `capture data +0x4650 15>0 +0x4660 16843009>0 +0x4664 50529027>0` |
| 1453356 to 1458581 | cues 43, 437, 0, 44, 52, 0, 10506 |
| 1453598 | `capture data +0x23750 333>334` |
| 1461664 | F8 mark 12 (keyboard), then no log line at all until 1509309 |
| 1509309 to 1509509 | pad and keyboard reads, nothing pressed |
| 1511519 | pad0 `buttons=0x4000` (A, `NameEntryEnter.A`); cue 1 |
| 1511525 | `capture purse money=704933 mag=27629` |
| 1511529 | `capture data +0x18f4 348232>349299 +0x1cb0 32990>33457 …`: the units' EXP (+1067) and archetype EXP (+467) |
| 1511577 | `capture archetype-rank` for units 1 to 6 and 8 |
| 1511586 | the level-up screen's messages are fetched by serial (1882, 1747, 1484 to 1488, 1752 to 1756) |
| 1512064 | results line said: 444 money, 1559 MAG, 1067 EXP, 467 archetype EXP |

Between 1451596 ms and the A press the filtered log holds no `ui-anim` line and no message fetch, and the only
`capture data` changes are the two at 1453087 and 1453598 ms. No input other than the F8 mark was read while the
screen was up. The `capture data` probe covers the game data block's first `0xac370` bytes only.
