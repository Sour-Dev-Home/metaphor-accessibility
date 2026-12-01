# Sound Settings: the page-open fetch burst, from the by-ear run of 2026-12-01b (#560)

- **Source:** the maintainer's comment on issue #560 (Sour-Dev-Home/metaphor-accessibility), quoting the mod's message
  log from the by-ear run 2026-12-01b (Debug build, main 6487b762, F8 mark 6 at 1025507 ms). The log holds game text, so
  it stays local; only labels, timings, the screen class and the quoted help strings are kept.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

Open Sound Settings; read the log between 1014217 and 1014229 ms.

1. 1014217-1014218 ms, one burst, in order: `System_subject_name_PC_29` ("BGM Volume", the focused row's name),
   `System_Option_75` ("Adjust music volume."), `System_Option_76`, `System_Option_77`, `System_tips_message_PC_28`,
   `System_tips_message_PC_32` ("Select audio output device.").
2. 1014229 ms: the cursor settles at index 0, count 6, on `ConfigMenuChoicePcT`.
3. R3 on that row at 1018128 ms said "Select audio output device." (the last line fetched); the row's own line is
   `System_Option_75`.

## Reading

On a page opening the game fetches the focused row's name, then every row's help line, before the first settle. The
first help line after the name is the focused row's. The 2026-11-21 per-move walks
(`settings-ok-and-rows-by-ear-2026-11-21.md`, lines 37-48) show a name then its help line per move, which the same
rule satisfies. Whether other pages (Graphics, Display, System) open with the same burst is `[NEEDS VERIFICATION]`.
