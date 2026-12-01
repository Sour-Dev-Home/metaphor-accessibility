# Party unit records' level and HP words, from the by-ear session's captures (#1101, #1287)

- **Source:** the mod's log from the maintainer's by-ear session of 2026-12-01c (Debug, `main` 91885fd6, the PR #1247
  `capture data` probe, which logs the game data block's changed `int`s as `+offset old>new`, capped at about 900
  characters a line with "+N more"), and its `BattleHitResult` request lines (`hpLeft=`, `hpMax=`). By ear the camp
  Party list showed Strohl at Lv 59 with 527 HP. Only offsets and numbers are kept; the log holds game text, so it
  stays local.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

Unit `n` starts at `+0x228 + n × 0x16A8` (docs/findings/battle-party-units-static.md); below, `uN+off` is the offset
inside unit `N`.

## Level-1 values, then loading a save

At 40470 ms the units' words went to level-1 values (which screen was up isn't logged); at 195074 ms, as the save
loaded, unit 1's changes, the only unit before the line's cap:

```
40470   u2+0xc 141>124 u2+0x14 141>124 u2+0x20 3>1    u3+0xc 201>132 u3+0x14 201>132 u3+0x20 8>1
        u4+0xc 287>121 u4+0x14 287>121 u4+0x20 22>1   u5+0x14 334>109 u5+0x20 34>1
        u6+0x14 373>115 u6+0x20 41>1                  u8+0x14 477>144 u8+0x20 46>1
195074  u1+0xc 124>550 u1+0x10 75>392 u1+0x14 124>543 u1+0x18 75>387 u1+0x20 1>60 u1+0x24 0>348232
3636743 u1+0xc 499>124 u1+0x14 543>124 u1+0x18 387>75 u1+0x20 60>1
3857688 u1+0xc 124>550 u1+0x14 124>543 u1+0x18 75>387 u1+0x20 1>60
```

## Battle hits on allies (`BattleHitResult`)

`record=` is the unit's address (unit 3's was `0x142caad10` = `base+0x2ca66f0+0x228+3×0x16A8`).

| Unit | `hpLeft` seen | `hpMax` |
|---|---|---|
| 1 | 550, 499 | 550 |
| 3 | 527, 467 | 527 |
| 5 | 441, 255, 61, 35 | 441 |
| 8 | 546, 477, 457, 437, 381, 348, 292 | 546 |

Each `hpLeft` matches a `uN+0xc` change in the capture lines (for example `u3+0xc 527>467` at 2517457 ms,
`u8+0xc 546>437` at 1912499 ms).

## Searched for the max

Every capture line in the 2026-12-01, 12-01b and 12-01c logs, for a unit-record word (or either `short` of one) equal to
that unit's `hpMax` above: only `+0xc` (the current HP) ever held it. Unit 1's word `+0x14` was 543 while its
`hpMax` was 550.
