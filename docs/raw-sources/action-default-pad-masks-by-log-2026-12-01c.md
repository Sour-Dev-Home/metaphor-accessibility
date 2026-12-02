# Every input action's default pad mask, from the live map's first Debug log line (#1229)

- **Source:** the maintainer's by-ear session of 2026-12-01c (Debug build of main `91885fd6`, pad in use, default
  bindings): the first `pad-icon n=... bindings=...` line of its local message log (`ActionBindingsProbe`), which holds
  each input action's pad mask in the live map before any remap. The session of 2026-12-01d, with Lock On remapped from
  LB to RB, differs from it in exactly input actions 48 (LB to RB) and 73 (RB to LB), so action 48 is Lock On. The log
  holds no game text; only the action numbers and masks are kept here.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

Pad masks by input action, in the game's 16-bit mask (`BindingNames`): View 0x0001, L3 0x0002, R3 0x0004, Menu 0x0008,
D-pad up 0x0010, right 0x0020, down 0x0040, left 0x0080, LT 0x0100, RT 0x0200, LB 0x0400, RB 0x0800, Y 0x1000,
B 0x2000, A 0x4000, X 0x8000.

| Mask | Input actions |
|---|---|
| 0x0001 View | 57, 85 |
| 0x0002 L3 | 18, 42, 91 |
| 0x0004 R3 | 27, 33, 76, 86 |
| 0x0008 Menu | 6, 23, 24, 26, 28, 52, 68, 71, 82 |
| 0x0010 D-pad up | 19, 38, 54, 63, 89 |
| 0x0020 D-pad right | 22, 51, 53, 87 |
| 0x0040 D-pad down | 20, 39, 64, 72, 90 |
| 0x0080 D-pad left | 21, 55, 58, 88 |
| 0x0100 LT | 35, 62, 66, 74, 83 |
| 0x0200 RT | 44, 65, 69, 75, 92 |
| 0x0400 LB | 9, 37, 48, 60, 84 |
| 0x0800 RB | 8, 34, 36, 41, 73, 81 |
| 0x1000 Y | 10, 11, 25, 40, 43, 49, 59, 61, 77 |
| 0x2000 B | 5, 47, 50, 80 |
| 0x4000 A | 4, 67, 70, 79 |
| 0x8000 X | 16, 17, 45, 56, 78 |

Actions 0 to 3 (-2), 14, 15, 29 to 32, 97, 98 (-3), 95 (-4), 96 (-5), 99 (-1) are stick sentinels, 7, 12, 13 and 46 are
unbound, and 93 is a chord (0xf002). Which of these actions a `<PAD_ICON n>` tutorial belongs to is not known except
Lock On (48), Pass (81), Item (82), L3 (91) and R3 (86) (`docs/findings/live-action-bindings-static.md`).
