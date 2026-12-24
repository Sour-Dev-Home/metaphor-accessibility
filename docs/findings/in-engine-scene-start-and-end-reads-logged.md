# Free roam and the field scene read false through an in-engine scene and come back after it; a line shows just before its voice

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`event-start-and-voice-end-signals.md`](event-start-and-voice-end-signals.md)
- **Functions:** none

For #2495, from the by-ear session of 2026-12-23 (main 1d0dd160), scene `e01_004_002m`. The mod's existing reads bound a
scene with no new hook: the scene's file compiles as it starts, and free roam reads true about a second after the
field is back. Nothing read says that a voice is about to start more than about 30 ms ahead.

## Evidence

**The span.** Times are ms since the mod started.

| ms | What was read |
|---|---|
| 774742 to 774745 | free roam false, the field scene's class unreadable (`class=none`), the player unreadable |
| 774841 | the scene's file compiles; its card is chosen |
| 778304, 782115, 787996 | menus open: R3 opened the game's glossary; closed at 779173 and 783910, and after the recording's end the third time |
| 900471 | the scene's first line shows |
| 1098584 | the last line's window closes |
| 1101877 | the field scene's class is `fldScene_LoadResource` |
| 1103057 | free roam true, class `fldScene_Idle` |

- No free roam and no battle read true between 774745 and 1101877: every `via=BattleScene` line there has
  `class=none package=False battle=False`. The control: the same lines read `fldScene_Idle` and `fldScene_Camp` before
  774745.
- Menus read open while the glossary was up over the scene, so a menu opened from a scene can be told from the scene.
- The 125.6 s from the card to the first line are mostly the third glossary visit; with the menus closed, the opening
  lasted about 15 s, by the player's return just before the line. The scene's card, measured from a video of it, has
  13.7 s of silence there.
- After it, the seconds from 1101877 to 1103057 read neither free roam, battle nor menus: a loading screen.
- `e01_004_001`, the session's first in-engine scene, ran the same way: card at 357927, first free roam at 407057.

That every scene ends in free roam, a battle or another event file is `[NEEDS VERIFICATION]`: two scenes were read. A
scene that ends on another screen, such as the world map, is why the mod also gives the key back after two quiet
minutes.

**A line and its voice.** The cue from the scene's own sound archive came 31 ms after the line showed at 900471, and 86,
34 and 95 ms after the lines at 371892, 378759 and 381818. That these cues are the lines' voices is our reading of their
numbers, which count up line by line, `[NEEDS VERIFICATION]`. The voice controller's playing byte followed 132 to 341 ms after the line, polled every
250 ms. So a line's show is a warning long enough to stop speech, not to finish it.

## Steps

1. Dev-mode logs and `recording-mark-3.mrec` of the session (kept outside the repository: they hold game text).
2. `grep -E "capture locks|scene-card|scene-line|msgwindow|via=MsgWindowShowLine|cue id=|capture voice" message-log.txt`,
   read around the times above.
3. `grep "via=BattleScene" message-log.txt`, printing each line whose class, package or battle differs from the one
   before.
4. The recording, unzipped (gzip, JSON lines), filtered to the reads `Input.MenusOpen` and `Field.InFreeRoam`, which are
   written when they change.
