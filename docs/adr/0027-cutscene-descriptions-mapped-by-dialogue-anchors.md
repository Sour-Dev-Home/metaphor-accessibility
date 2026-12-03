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
  [movie pause](../findings/movie-pause-open-static.md)); without it, the card is said at the line before. Movies are
  unchanged by the amendment below (#809).
- **In-engine scenes** (amended 2026-12-03, [#1423](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1423)):
  nothing is read automatically over a voiced line; only a key press can.
  - **Summary:** one short read (who, where, when), automatic, before the first speaker name (#1408), after the first
    line's voice or earlier on a key press. Moving it before the first box is `[NEEDS VERIFICATION]` (spike pending: a
    scene's message file is compiled 3 to 10 s before its first box and its path names the scene,
    [event-start signals](../findings/event-start-and-voice-end-signals.md), #1424).
  - **Details key** (F, R3 on the pad): reads the description in effect at the open text box; a second press
    repeats it. The repeat key stays for dialogue. It does nothing during a choice.
  - **Cue:** a soft sound when a text box opens on a line where a new description starts, so players learn the key.
  - **Auto-detail:** off by default; when on, reads new descriptions, never over a voiced line.
  - Defaults: summary, key and cue on, auto-detail off; cheap to change after feedback. Open question for Discord players: cue and key, or detail read automatically at
    each shot change?
- **Data:** our text per anchor, brief and full, one file per language following the game's
  ([ADR 0025](0025-mod-text-in-string-tables-following-the-game-language.md)); layout in #1018. In-engine scenes have
  one summary per scene and descriptions per shot change, not per line, each anchored to the line index where its shot
  begins and in effect until the next. No "no change" entries; shots before the first line belong to the summary,
  shots after the last attach to the last line.
- **Never ships:** footage, frames, transcripts, drafts or game content (rule 4); capture never changes the game (rule 5).

## Considered options

- **Confirm boxes before each line** (in-engine until 2026-12-03, replaced): Discord feedback was that speech must
  not cover voiced lines, and a description before every line risks that.
- **Timestamps:** break on video edits and drift across languages.
- **Brief text fitted into dialogue gaps** (first playback, amended 2026-12-03): no length fits at every screen-reader
  rate, fitted text comes out thin, and overflow needs a mid-movie pause. Another project's blind tester preferred
  detailed, correct text first.
- **Game data alone:** EVT timelines name animations by number only
  ([event data](../findings/event-and-scene-data-static.md)); movie content beyond subtitles is
  `[NEEDS VERIFICATION]`.

## Consequences

Silent or low-confidence scenes need manual review (#1016). The pause, voice licences (#961) and sound-effect tagging
(#1013) stay open.
