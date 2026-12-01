# A won battle's EXP in the game data block, from the by-ear session's capture (#1092)

- **Source:** the mod's log from the maintainer's by-ear session of 2026-12-01 (Debug, `main` 6487b762, the PR #1247
  `capture data` probe, which logs the game data block's changed `int`s as `+offset old>new`). One `capture data` line
  at 241954 ms, just before `request via=BattleRewards purse money=444 mag=1559` at 242401 ms. The results screen
  showed EXP 1067, archetype EXP 467, money 444 and MAG 1559, read out by the maintainer. Only offsets and numbers are
  kept; the log holds game text, so it stays local.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## The line

```
+0x18f4 348232>349299 +0x1cb0 32990>33457 +0x2f9c 337971>339038 +0x30d4 9545>10012 +0x4644 340127>341194
+0x49a4 12153>12620 +0x5cec 320355>321422 +0x60a8 30258>30725 +0x7394 325867>326934 +0x7584 22984>23451
+0xb78c 303971>305038 +0xb920 18833>19300
```

## Mapped to unit records

Unit `n` starts at `+0x228 + n × 0x16A8` (docs/findings/battle-party-units-static.md). Each change, as the unit and
the offset inside it, with its rise:

| Unit | Start | Character EXP `+0x24` | Rise | Other word | Rise | Slot `(off − 0xa4) / 0x5c` |
|---|---|---|---|---|---|---|
| 1 | `0x18d0` | 348232 > 349299 | 1067 | `+0x3e0` 32990 > 33457 | 467 | 9 |
| 2 | `0x2f78` | 337971 > 339038 | 1067 | `+0x15c` 9545 > 10012 | 467 | 2 |
| 3 | `0x4620` | 340127 > 341194 | 1067 | `+0x384` 12153 > 12620 | 467 | 8 |
| 4 | `0x5cc8` | 320355 > 321422 | 1067 | `+0x3e0` 30258 > 30725 | 467 | 9 |
| 5 | `0x7370` | 325867 > 326934 | 1067 | `+0x214` 22984 > 23451 | 467 | 4 |
| 8 | `0xb768` | 303971 > 305038 | 1067 | `+0x1b8` 18833 > 19300 | 467 | 3 |

The archetype slots are `0x5c` bytes from unit `+0x98`, EXP at slot `+0xc`
(docs/findings/archetype-rank-slot-and-max-static.md), so slot `i`'s EXP is at unit `+0xa4 + i × 0x5c`. Every other
word divides exactly. The slot column matches the current slot (`u16 +0x94`) that the 2026-11-29 capture logged for
units 2 (2), 3 (8), 4 (9), 5 (4) and 8 (3) in that note's table; unit 1 had no line there.
