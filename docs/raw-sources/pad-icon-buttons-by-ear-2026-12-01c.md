# PAD_ICON 0, 1, 2, 5, 8, 13, 14 and 15 show L3, R3, D-pad up, D-pad left, LB, X, View and Menu (#1229)

- **Source:** the maintainer's by-ear session of 2026-12-01c (Debug build of main `91885fd6`, pad in use, default
  bindings), F8 marks 21-29, written up on issue #1229 by the maintainer's account (comments of 2026-12-01), with the
  buttons named by the maintainer from the screen and the tags read from the session's local message log. The log holds
  game text, so only the numbers, the buttons and the tutorial titles are kept here.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

| Tag | F8 mark | Tutorials page | Glyph on screen |
|---|---|---|---|
| `<PAD_ICON 13>` | 21 | Squad Battles | X |
| `<PAD_ICON 0>` | 22 | Retrying a Battle | L3 |
| `<PAD_ICON 15>` | 23 | a page on viewing seen Tutorials in the Main Menu | Menu |
| `<PAD_ICON 8>` | 24 | Locking On | LB |
| `<PAD_ICON 2>` | 25 | Auto Recovery | D-pad up |
| `<PAD_ICON 14>` | 26 | Travellers' Voices: Dungeons | View |
| `<PAD_ICON 5>` | 28 | the Follower menu page | D-pad left |
| `<PAD_ICON 1>` | 29 | the auto-battle page | R3 |

Rebinding was not tried, so whether the drawn glyph follows a rebind is untested.

## Method

1. Controller in hand, default bindings, open each Tutorials page; press F8 when its icon is on screen.
2. Match each page to its `placeholder missing tag=PAD_ICON args="n"` log line by the time of the mark; the maintainer
   names the glyph.
