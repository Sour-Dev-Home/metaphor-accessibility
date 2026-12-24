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
  Amended 2026-12-23 ([#2495](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2495)): an essential summary
  is said as the scene opens, before any line, when the card's `room` (the opening's silence in seconds) is long enough
  to finish it, and then not again. The game gives no earlier warning of a voice than the line itself
  ([scene start and end reads](../findings/in-engine-scene-start-and-end-reads-logged.md)), so with too little `room`, or
  none given, it stays quiet and waits as above. A line that comes early stops it, as does a voice the lip-sync
  controller shows, unless another notice was said since; the details key still has it. The controller misses some event
  voices, so `room` and the line are the real guard.
- **Details key** (F3, R3 on the pad; F until 2026-12-04, amended: F is the game's own Skip and fast-forward, [#1575](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1575)): reads the description in effect at the open text box; a second press repeats
  it. The repeat key stays for dialogue. During a choice it reads the description in effect at that choice's box, the
  same way (amended 2026-12-04, [#1513](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1513):
  choices often come mid-scene and the description is still useful); the arrows still say the options.
  Amended 2026-12-23 (#2495): in a described in-engine scene the key works, hidden from the game, from the scene's start
  to its end, not only at a text box. It is the game's in free roam, in a battle, while a menu is open, and after two
  minutes with no line, so a missed end can't take it away.
- **Like a message window** (amended 2026-12-04, [#1549](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1549);
  idea from Arcana v0.10.0's release notes, credited in `CREDITS.md`): a spoken description is read as the game
  reads a message window. With the game's Auto on, the box waits until the reading ends, then moves on as it would.
  The dialogue repeat key (`R`, `X` on the pad) reads it again. Any press stops the reading; if that press was an
  advance, it goes through. The Details key still starts a reading; a second Details press repeats, as above.
- **With the holds:** the reading rides on the mod's existing holds, which keep the game from moving on while it
  speaks: the dialogue hold (#1512, [#1519](https://github.com/Sour-Dev-Home/metaphor-accessibility/pull/1519)) for a box, the
  scene-start hold (#1424, [#1537](https://github.com/Sour-Dev-Home/metaphor-accessibility/pull/1537)) for a scene's
  first step. Both passed by ear 2026-12-04. No new hold; a description's length sets how long they keep the game.
  Repeat key check: `R` has no clash in events (Auto Advance is `X`, Skip `F`), per
  [#1503](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1503)'s default-key list; `X` on the
  pad is the same repeat as for dialogue. The Details key was `F`, the game's Skip in events, and clashed with it (by ear 2026-12-04); it is now `F3`, a key no game action defaults to.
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
