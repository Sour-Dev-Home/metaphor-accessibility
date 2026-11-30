# Name entry takes Enter from the keyboard read: the first press ends typing, the next confirms

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`name-entry-static.md`](name-entry-static.md),
  [`window-proc-typed-text.md`](window-proc-typed-text.md) and
  [`pad-and-keyboard-state-2026-11-16.md`](../raw-sources/pad-and-keyboard-state-2026-11-16.md)
- **Functions:** none

For #1106. On both name entry screens, an Enter that the keyboard read (`KeyboardRead`) reports, with the fixed-key
mask's Enter bit `0x400` and code `0x0D` in its key list, ends the typing state; a second Enter, or the pad's Menu
button, then brings the confirm question. An Enter kept out of the keyboard read did nothing, though the window still
got the key, so the name entry reads Enter from that read, not from the window's messages. Confidence: medium (one
session, three presses). Which of the bit or the code it reads is `[NEEDS VERIFICATION]`.

## Evidence

The maintainer's Debug session of 2026-11-29 (main `cd3a2886`, the session behind #1106), `message-log.txt`; the name
entry hook's update stops being logged as up once the screen leaves its typing state (`NameEntrySpeech.OnScreen`: an
update within the last second), which the keyboard record shows as key codes instead of a count:

- **Player's name.** At 2,313,369 ms an Enter was held with the settings menu open, so the mod emptied the read
  (`keys=0x00000000 held=1keys handed=- … enter=held`); the window still got the key (no window-procedure block yet,
  #1086). Typing went on: the name was edited at 2,378,161 ms. At 2,380,584 ms an Enter reached the game
  (`keys=0x00000400 held=1keys handed=1keys`); then the pad's Start (Menu) at 2,383,078 ms, and the confirm question
  (`System_NameEntry_08`) at 2,383,291 ms.
- **Protagonist's name.** An Enter at 3,657,396 ms on the typing screen (`keys=0x00000400 held=1keys`, the hint "Press
  Tab or the Menu button to confirm" spoken); a second at 3,659,056 ms logged with its code (`held=0d`), so no longer
  on the typing screen; the confirm question (`System_NameEntry_Confirm`) 216 ms later.

Not shown: whether the first Enter alone would have reached the question in the first case (Start came between), and
whether the pad's A, rather than Menu, works on the step after typing. `[NEEDS VERIFICATION]`

## Steps

A Debug build with the capture probes (#930) and a message log, game build above. Type a name on a name entry screen,
press Enter, wait, press Enter again; then
`grep -n "name-entry\|input keyboard\|select-window" message-log.txt` in the mod folder, and compare each Enter's
record (`held=1keys` while the screen types, codes once it has left typing) with the `select-window` that follows.
For #1106's A (testing setting on): press A instead of Enter; the keyboard record shows `keys=0x00000400` and the
typing state should end as it does for Enter.
