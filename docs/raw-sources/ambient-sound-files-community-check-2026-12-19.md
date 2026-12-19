# Field object sound files (`.asuobj`, `.asxobj`) and ambient sources: what is published (#2196)

- **Source:** one web search, "Metaphor ReFantazio modding asuobj asxobj aefobj field object sound file format"
  (2026-12-19), results read as search summaries. Hits: Lyall's MetaphorFix (github.com/Lyall/MetaphorFix, an ASI
  fix for ultrawide and similar), Nexus Mods and GamePressure download lists, and other games' modding wikis.
  Nothing downloaded or run. In the repository: `docs/raw-sources/cri-acb-cue-tables-2026-12-05.md` (the cue
  sheet reader) and the findings listed below.
- **Saved:** 2026-12-19.
- **Game build:** none (what others have written; nothing here is pinned to a build).

## What was found

- No result names `.asuobj`, `.asxobj` or `.aefobj`, or describes where Metaphor: ReFantazio places ambient sound
  sources. No existing loader or tool reads them.

## In this repository

- `docs/findings/world-model-objects-classified-static.md` mentions `aef/…aefobj` only as an effect list.
- `docs/findings/bgm-cue-table-static.md` reads a cue sheet's table (the tool also reads `fieldse.acb`).

So `docs/findings/field-ambient-sounds-static.md` is our own reading of the files' bytes.
