---
status: proposed
---

# Cutscene descriptions anchor to scene ID and line index, mapped by dialogue alignment

Proposed for [#1013](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1013) (#1014; builds #653 on #822,
idea credit to Arcana).

- **Anchors:** a scene ID and line index, which the mod already reads, and which survive video edits and languages.
- **Alignment:** a local tool extracts a script table (EVT/ECS,
  [event data](../findings/event-and-scene-data-static.md); movie `.msg`,
  [movie subtitles](../findings/anime-movie-subtitles-skip-dialogue-hooks.md); #1015) and aligns transcribed footage to
  it (#1016). Shots are observed in parallel, then written in story order, gated by a reference set (#1017, #1020).
- **Code owns structure:** IDs, timestamps and gap boundaries come from the script table and alignment, never from a
  model, which only fills text into slots; empty or malformed text is rejected.
- **Playback:** a movie gets a scene card (setting, lighting, who is present: not what happens) that the player hears
  at their own pace before it plays, then optional short cues while it runs. Holding a movie at its start is
  `[NEEDS VERIFICATION]` (#1356, [movie pause](../findings/movie-pause-open-static.md)); without it, the card is said
  at the line before the movie. In-engine scenes already wait at each line, so their descriptions show as confirm boxes
  before the line.
- **Data:** our text per anchor, brief and full, one file per language following the game's, as in
  [ADR 0025](0025-mod-text-in-string-tables-following-the-game-language.md); layout and triggers in #1018.
- **Never ships:** footage, frames, transcripts, drafts or game content (rule 4); capture never changes the game (rule 5).

## Considered options

- **Timestamps:** break on video edits and drift across languages.
- **Brief text fitted into dialogue gaps** (this ADR's first playback, amended 2026-12-03): the player's screen reader
  sets the speech rate, so no text length fits a gap at every rate; fitted text comes out thin; overflow needs a
  mid-movie pause. Another project's blind tester preferred detailed, correct text read before the movie.
- **Game data alone:** EVT timelines name animations by number only
  ([event data](../findings/event-and-scene-data-static.md)); what movies hold beyond subtitles is
  `[NEEDS VERIFICATION]`.

## Consequences

Silent or low-confidence scenes need manual review (#1016). The pause, voice licences (#961) and sound-effect tagging
(#1013) stay open.
