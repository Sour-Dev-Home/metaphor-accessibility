---
status: proposed
---

# In-engine scene descriptions play after the first voice or on a key, never over a voiced line

Proposed 2026-12-03 for [#1423](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1423); splits the
in-engine playback out of [ADR 0027](0027-cutscene-descriptions-mapped-by-dialogue-anchors.md), which holds the
anchors, data and rules. Movies are unchanged (#809).

Nothing is read automatically over a voiced line; only a key press can.

- **Summary:** one short read (who, where, when), automatic, before the first speaker name (#1408), after the first
  line's voice or earlier on a key press. Moving it before the first box is `[NEEDS VERIFICATION]` (spike pending: a
  scene's message file is compiled 3 to 10 s before its first box and its path names the scene,
  [event-start signals](../findings/event-start-and-voice-end-signals.md), #1424).
- **Details key** (F, R3 on the pad): reads the description in effect at the open text box; a second press repeats
  it. The repeat key stays for dialogue. During a choice it reads the description in effect at that choice's box, the
  same way (amended 2026-12-04, [#1513](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1513):
  choices often come mid-scene and the description is still useful); the arrows still say the options.
- **Cue:** a soft sound when a text box opens on a line where a new description starts, so players learn the key.
- **Auto-detail:** off by default; when on, reads new descriptions, never over a voiced line.
- **Data:** one summary per scene and descriptions per shot change, not per line, each anchored to the line index
  where its shot begins and in effect until the next. No "no change" entries; shots before the first line belong to
  the summary, shots after the last attach to the last line.
- **Defaults:** summary, key and cue on, auto-detail off; cheap to change after feedback. Open question for Discord
  players: cue and key, or detail read automatically at each shot change?

## Considered options

- **Confirm boxes before each line** (in-engine until 2026-12-03, replaced): Discord feedback was that speech must
  not cover voiced lines, and a description before every line risks that.
- **Brief text fitted into dialogue gaps** (first playback, amended 2026-12-03): no length fits at every screen-reader
  rate, fitted text comes out thin, and overflow needs a mid-movie pause. Another project's blind tester preferred
  detailed, correct text first.
