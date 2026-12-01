# Graphics page: which setting each row moves, from spaced presses in the by-ear run (#1087)

- **Source:** the mod's log from the maintainer's by-ear session 2026-12-01b (Debug, `main` 6487b762, testing on,
  inspector opt-in), 1524734–1567236 ms, F8 mark 9 at 1569309 ms. Each `settings-copy` dump was decoded as one
  little-endian dword per setting ID from `+0x10` and diffed against the one before, then paired with the cursor row,
  as [`settings-values-sessions-2026-11-22-to-29.md`](settings-values-sessions-2026-11-22-to-29.md) did; issue #1087's
  comment of 2026-12-01 17:27 gives the same table. The log holds game text, so it stays local; only times, rows,
  IDs and values are kept.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Dumps

Page `ConfigMenuChoicePcT<0x78>` (Graphics, 6 rows). Row is the cursor row; "a>b" is a setting's old and new value.

| Time (ms) | Row | Changes |
|---|---|---|
| 1528799 | 1 | 38: 1>2, 40: 0>1, 49: 1>0 |
| 1531536 | 1 | 38: 2>3, 41: 0>1 |
| 1538207 | 2 | 38: 3>0, 39: 2>1 |
| 1539986–1552366 | 2 | 39 alone: 1>0, 0>1, then one step at a time up to 6 and back to 2 |
| 1555293, 1556266 | 3 | 40 alone: 1>0, 0>1 |
| 1557884–1559152 | 4 | 41 alone: 1>0, 0>1, 1>0 |
| 1560644–1562540 | 3 | 40 alone: 1>0, 0>1, 1>0, 0>1 |
| 1564130–1567236 | 5 | 49 alone: 0>2, 2>1, 1>0, 0>1, 1>2, 2>0 |

So row 1 is 38 (0–3; the presets also move 40, 41 and 49), row 2 is 39 (0–6), row 3 is 40 (0–1), row 4 is 41 (0–1)
and row 5 is 49 (0–2). Changing row 2 set 38 to 0, the value a hand-set mix takes.
