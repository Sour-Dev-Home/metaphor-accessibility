# Prism v0.18.3: can the caller tell when a line started, how far it got, or its words?

- **Source:** https://github.com/ethindp/prism at tag `v0.18.3` (the pinned version, ADR 0005): `include/prism.h`
  (534 lines, SHA-256 `5303FD47F2305165D50E937609BBE59D3C2D928AA4270FFB7461DCC1FD3FAB19`). Fetched with
  `gh api -H "Accept: application/vnd.github.raw" "repos/ethindp/prism/contents/include/prism.h?ref=v0.18.3"`.
- **Licence:** MPL-2.0 (ADR 0005). Short excerpts only.
- **Saved:** 2026-12-03, for #1462 (the speech timing log).
- **Game build:** not applicable (library API).

## What the header offers

The callback types in the whole header are `PrismAvailabilityCallback`, `PrismAvailabilityBaselineCallback`,
`PrismAudioCallback` (audio samples from `speak_to_memory`, not from `speak`) and `PrismLogCallback`. None reports a
line starting, ending, a word boundary or a position in the text.

The backend feature bits (lines 285-311) are `SPEAK`, `SPEAK_TO_MEMORY`, `BRAILLE`, `OUTPUT`, `IS_SPEAKING`, `STOP`,
`PAUSE`, `RESUME`, `SET/GET_VOLUME`, `SET/GET_RATE`, `SET/GET_PITCH`, the voice queries, `GET_CHANNELS`,
`GET_SAMPLE_RATE`, `GET_BIT_DEPTH` and the SSML ones. None is a progress or word-boundary query.

```c
PrismError(PRISM_CALL *is_speaking)(void *instance, bool *out_speaking);
PrismError(PRISM_CALL *get_rate)(void *instance, float *out_rate);
```

## What follows for the mod

- A line's start and end are not reported. The only signal is polling `is_speaking`, where the backend supports it
  (`prism-is-speaking-2026-11-29.md`).
- Words heard before a cut can't be counted exactly on any backend through Prism, SAPI and OneCore included: the
  word-boundary events of SAPI and OneCore stay inside Prism. They can only be estimated from the time a line had.
- `get_rate` returns a float whose unit and scale the header doesn't state, so it can't be turned into words per minute
  from this source `[NEEDS VERIFICATION]`.
