# The per-map ambience table (`resrcSndEnv.bin`), `SndSetEnvByMapID` and `.ghttbl`: what is published (#2261)

- **Source:** one web search, "Metaphor ReFantazio resrcSndEnv.bin OR "SndSetEnvByMapID" OR ghttbl GAYATBL"
  (2026-12-19), results read as search summaries. Hits: the Ryo Framework audio replacement guide
  (ryotune.github.io/guides/audio/audio-replacement-ryo), which lists Metaphor: ReFantazio and replaces audio by cue
  sheet and cue id; otherwise other games' sound tools and wikis. Nothing downloaded or run.
- **Saved:** 2026-12-19.
- **Game build:** none (what others have written; nothing here is pinned to a build).

## What was found

- No result names `resrcSndEnv.bin`, `SndSetEnvByMapID`, `.ghttbl` or `GAYATBL`, or says how Metaphor: ReFantazio picks
  a map's ambience. No existing loader or tool reads them.
- Ryo replaces cues by sheet and id, which is how our data names the bed cues too (ids in `system.acb`).

So the ambience bed and crowd-table parts of `docs/findings/field-ambient-sounds-static.md` are our own reading of
the files' bytes.
