---
status: proposed
---

# Cutscene descriptions anchor to scene ID and line index, mapped by dialogue alignment

Proposed for [#1013](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1013) (#1014; builds #653 on #822,
idea credit to Arcana).

- **Anchors:** scene ID and line index, which the mod already reads; they survive video edits and languages.
- **Alignment:** a local tool extracts a script table (EVT/ECS, [event data](../findings/event-and-scene-data-static.md);
  movie `.msg`, [movie subtitles](../findings/anime-movie-subtitles-skip-dialogue-hooks.md); #1015) and aligns transcribed footage
  to it (#1016), observed in parallel, written in story order, gated by a reference set (#1017, #1020).
- **Code owns structure:** IDs, timestamps and gap boundaries come from the script table; the model only fills text
  into slots, and empty or malformed text is rejected.
- **Movies:** a scene card (setting, lighting, who is present: not what happens) is heard at the player's pace before the movie, then
  optional short cues. Holding a movie at its start is `[NEEDS VERIFICATION]` (#1356,
  [movie pause](../findings/movie-pause-open-static.md)); without it, the card is said at the line before. In-engine
  playback leaves movies unchanged (#809).
- **In-engine playback:** [ADR 0031](0031-in-engine-scene-descriptions-play-on-a-key-never-over-voice.md)
- **Data:** our text per anchor, brief and full, one file per language following the game's
  ([ADR 0025](0025-mod-text-in-string-tables-following-the-game-language.md)); layout in #1018.
- **Never ships:** footage, frames, transcripts, drafts or game content (rule 4); capture never changes the game (rule 5).

## Considered options

- **Timestamps:** break on video edits and drift across languages.
- **Game data alone:** EVT timelines name animations by number only
  ([event data](../findings/event-and-scene-data-static.md)); movie content beyond subtitles is
  `[NEEDS VERIFICATION]`.

## Consequences

Silent or low-confidence scenes need manual review (#1016). The pause, voice licences (#961) and sound-effect tagging
(#1013) stay open.
