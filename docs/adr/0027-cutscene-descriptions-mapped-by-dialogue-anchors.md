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
- **Scene cards** (amended 2026-12-04, [#1563](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1563)):
  the mod reads gpu-fleet's export (`scene-card-v2`, gpu-fleet ADR 0067) from
  `data/scene-cards/<scene>/scene-card.json`, `<scene>` being the message file's name (`e01_007_001`). It reads only
  `scene`, `kind` (`evt` or `movie`) and, per entry, `type`, `seq`, `brief` (else `full`), `label` and `occurrence`
  (a movie cue also `at` and `importance`, below; a summary also `importance` and `room`, its scene's silent opening in
  seconds, ADR 0031; any entry an `id`, which a flag names); it plays `orientation`, `box`, `card` and `recap`, and ignores other
  fields and types. A missing field is tolerated (scene from the folder, kind from a `card` entry, file order without
  `seq`); an entry with no text is left out.
  A card file changed on disk is read again when its scene next starts
  ([#2494](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2494)).
  Text goes through the dialogue's cleaner, and `<HERO_NAME>` says the typed name or "the protagonist", never dropped
  (`DescriptionText`). Example, invented text:

  ```json
  {"schema": "scene-card-v2", "scene": "e90_001_001", "kind": "evt", "entries": [
    {"id": "orientation", "seq": 1, "type": "orientation", "brief": "Dusk. <HERO_NAME> waits at a mill."},
    {"id": "box:e90_001_001:2", "seq": 2, "type": "box", "label": "MES_e90_001_001_002", "occurrence": 1,
     "brief": "A lamp flickers."}]}
  ```

- **Where the cards live** (amended 2026-12-23, [#2493](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2493)):
  the description text may be public, so the cards that passed are committed in `data/scene-cards/` and the build, a
  session deploy and the release zip carry them. `scene-cards --from <export>`
  ([how](../contributors/how-to/build-the-script-table.md#import-the-scene-cards)) keeps `schema`, `scene`, `kind` and,
  per entry, `id` and the fields read above, with `full` only where there is no `brief`, and leaves out
  entries of types the mod doesn't play.
- **Movie cues** (decided on #1018, 2026-12-09; the pause is on by default since #2493): a movie card's `cue`
  entries also carry `at`, in seconds of movie time, not tied to subtitle lines. The mod pauses the movie there through the game's own
  pause and says the cue ([movie cue pause](../findings/movie-cue-pause-static.md)); a cue without `at` is never
  played. `importance` decides whether it stops the movie
  ([#2489](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2489), 2026-12-22): at `essential` it pauses;
  a `detail` cue neither pauses nor speaks, and the details key, while the movie plays, pauses it and reads the latest
  one passed since the last stop. A missing or unknown value counts as `essential`. In the first half second of an
  `essential` pause the details key does nothing, since the press was meant for the playing movie. Confirm (A or Enter)
  is the taught way to resume a held movie; the details key also does, and a minute's timeout is the safety net.
  A movie with cues has no card said before it (#2160, 2026-12-18: the card summed up the whole movie, ending included);
  it first waits at its first essential cue, and the recap stays on the details key. No press or mouse click reaches
  the game while a movie is held: a press answers the game's unseen Skip? question
  ([session finding](../findings/movie-start-order-and-focus-pause-session.md)) and a click resumed one
  ([click finding](../findings/movie-hold-mouse-click-session.md)).
- **Never ships:** footage, frames, transcripts, drafts, the export's pipeline fields or game content (rule 4);
  capture never changes the game (rule 5).

## Considered options

- **Timestamps:** break on video edits and drift across languages.
- **Game data alone:** EVT timelines name animations by number only
  ([event data](../findings/event-and-scene-data-static.md)); movie content beyond subtitles is
  `[NEEDS VERIFICATION]`.

## Consequences

Silent or low-confidence scenes need manual review (#1016). The pause, voice licences (#961) and sound-effect tagging
(#1013) stay open.
