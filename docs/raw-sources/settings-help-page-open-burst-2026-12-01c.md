# Sound Settings: the page-open fetch burst, from the by-ear run of 2026-12-01c (#560)

- **Source:** the maintainer's comment on issue #560 (Sour-Dev-Home/metaphor-accessibility), quoting the mod's message
  log from the by-ear run 2026-12-01c (Debug build, main 91885fd6 with PR #1291, F8 mark 8 at 679759 ms). The log holds
  game text, so it stays local; only labels, timings and the screen class are kept.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

Open Sound Settings; read the log between 672349 and 672356 ms.

1. 672349-672350 ms, one burst, in order, every row's name then its help: `System_subject_name_PC_29` ("BGM Volume"),
   `System_Option_75`; `_PC_30`, `System_Option_76`; `_PC_31`, `System_Option_77`; `System_Option_93`, `System_Option_94`;
   `_PC_28`, `System_tips_message_PC_28`; `_PC_67` ("Settings", no help line); `_PC_32` ("Audio Output"),
   `System_tips_message_PC_32`.
2. 672356 ms: the cursor settles at index 0, count 6.
3. R3 on that row at 675167 ms said "Select audio output device." (the last pair); the row's own line is
   `System_Option_75`.

## Reading

Here every row's name came before the help lines, unlike 2026-12-01b
(`settings-help-page-open-burst-2026-12-01b.md`), where only the first row's name did. The rule that fits both: the
first help fetched after the focused row's own name label. Whether other pages open with the same burst is
`[NEEDS VERIFICATION]`.
