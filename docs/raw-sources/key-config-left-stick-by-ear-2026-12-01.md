# Key Configuration's controller value -2 is the left stick (#589)

- **Source:** the maintainer's by-ear session of 2026-12-01 (session 2026-12-01b, Debug build of main `6487b762`,
  Xbox pad), F8 mark 10 at 1842682 ms. The mod's message log and the maintainer's description of the screen.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

On Key Configuration's Controller table, Common tab, row 1 (Move Character (Forward)), the screen draws the generic
left stick icon (maintainer, by ear and sight of the row). The mod said the row with no binding (1835668 ms), because a
negative value other than -3 says nothing.

The Debug `keyconfig-state` dump of the focused row at that moment (1835669 ms, `at=+0x408`) reads
`00000000 feffffff 00000000 57000000`: the keyboard cell `0x57` (W, which the Keyboard table says for the same row at
1820373 ms) and the controller cell `0xfffffffe`, -2. So -2 is the left stick, beside -3 the right stick
([key-config-pad-mask-by-ear-2026-12-01.md](key-config-pad-mask-by-ear-2026-12-01.md)).

Only row 1 was heard; that the other Move Character rows hold -2 too is likely, not checked.
