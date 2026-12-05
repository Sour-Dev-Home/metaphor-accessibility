# The hero-name read during scenes and movies, and a stray `<` on the SAPI voice, are unchecked

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** our own Reloaded-II mod's Debug log, which hooks the game's functions, as those community
  mods do; by ear with the mod's speech
- **Sources:** none yet, see Steps; the static and live notes that disagree:
  [`game-names-static-2026-11-20.md`](../raw-sources/game-names-static-2026-11-20.md) (lines 32 to 36) and
  [`game-session-1-2026-11-20.md`](../raw-sources/game-session-1-2026-11-20.md) (lines 52 to 53)
- **Functions:** none

A stub for #1563's live checks. The scene descriptions say `<HERO_NAME>` as the typed hero name
(`GameNames.Typed(TypedName.Hero)`, read at the offset in `src/Metaphor.Hooks/GameNameReads.cs`, assigned by
elimination), or "the protagonist" when the read gives nothing. Whether that read gives the typed name during an
in-engine scene, during a 2D movie, and nothing before the player names the hero is `[NEEDS VERIFICATION]`. What the
SAPI fallback voice (`src/Metaphor.Hooks/PrismSpeech.cs`, plain text, no escaping) does with a stray `<` is
`[NEEDS VERIFICATION]`.

## Evidence

None yet: every claim above is `[NEEDS VERIFICATION]` until the steps below run on the build named.

## Steps

1. Debug build with `speech.sceneDescriptions` on, and a scene card (invented text holding `<HERO_NAME>`) in
   `data/scene-cards/<scene>/scene-card.json` for an in-engine scene and for a 2D movie.
2. Before naming the hero (new game), by ear: the card's summary says "the protagonist" ("The protagonist" at a
   sentence start), not a stale or garbled name.
3. After naming the hero, in the in-engine scene: the summary and the details key (F, R3) say the typed name; the log
   shows the name scrubbed.
4. Before the 2D movie: its card, said as its file compiles, says the typed name.
5. With NVDA off (SAPI fallback), have the mod say a test string holding a lone `<` and `a < b`; note whether SAPI says,
   skips or mis-reads it, and what follows it.
