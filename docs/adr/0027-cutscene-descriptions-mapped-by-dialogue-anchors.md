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
  at the line before the movie. Movies are unchanged by the in-engine amendment below (pause: #809).
- **In-engine scenes** (amended 2026-12-03, [#1423](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1423)):
  nothing is read automatically over a voiced line; only a player's key press can.
  - **Summary:** one short read (who, where, when), automatic, before the scene's first speaker name
    ([#1408](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1408)). It plays once the first line's voice
    has finished, or earlier on a key press. Moving it before the first box, from an earlier event-start signal, is
    `[NEEDS VERIFICATION]` (spike pending).
  - **Detail on a key:** the details key (F, R3 on the pad) reads the description in effect at the open text box; a
    second press repeats it. The repeat key stays for dialogue. The key does nothing while a choice is open.
  - **Cue:** a soft sound when a text box opens on a line where a new description starts, so players learn the key.
  - **Auto-detail:** off by default; when on, it reads new descriptions automatically, never over a voiced line.
  - **Defaults:** summary on, detail key on, cue on, auto-detail off; cheap to change after player feedback. Open
    question for Discord players: cue and key, or detail read automatically at each shot change?
- **Data:** our text per anchor, brief and full, one file per language following the game's, as in
  [ADR 0025](0025-mod-text-in-string-tables-following-the-game-language.md); layout and triggers in #1018. In-engine
  scenes have one summary (brief and full) per scene, and descriptions per shot change, not per line, each anchored to
  the script-table line index where its shot begins and in effect until the next. No "no change" entries; shots before
  the first line belong to the summary, shots after the last attach to the last line.
- **Never ships:** footage, frames, transcripts, drafts or game content (rule 4); capture never changes the game (rule 5).

## Considered options

- **Confirm boxes before each line** (in-engine playback until 2026-12-03, replaced): Discord feedback was that speech
  must not cover voiced lines, and a description before every line risks that.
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
