# The first L press after a map load reaches the game (#1539)

- **Source:** the maintainer's by-ear session of 2026-12-04 (second), run 1, Debug build at main `7260c6f0`: the mod's
  message log, lines quoted below (numbers and class names only; the log itself stays local).
- **Saved:** 2026-12-04.
- **Game build:** 548ddc95 (Steam 18330018).

## The lines

The field scripts register at 315155 ms (the map has just loaded). The capture probe polls the player's locks every
250 ms and logs only a change; the keyboard read logs only a change.

```text
315265 ms capture locks lock34CC=2 action34C8=16 freeRoam=1 map=1
315757 ms input keyboard keys=0x00000000 held=4c handed=4c returned=1
315865 ms lookup id=3 label=1
315868 ms map strip id=1 said="(the place name, cut here)"
315888 ms input keyboard keys=0x00000000 held=4c handed=- returned=1
316031 ms capture locks lock34CC=0 action34C8=16 freeRoam=1 map=1
316474 ms input keyboard keys=0x00000000 held=- handed=- returned=1
316956 ms input keyboard keys=0x00000000 held=4c handed=- returned=1
```

## What they show

- The first press of L (`0x4c`) was handed to the game on every read from 315757 ms until "where am I" spoke (the
  lookup and map strip at about 315865 ms); only then was it dropped. Later presses (316956 ms on) were dropped on
  their first read, with the place said before the read's line.
- `freeRoam=1` is the hook layer's raw free roam (no menu, no message window, the idle scene), so the game's own state
  was free roam throughout. The input-lock word at `+0x34CC` read 2 at 315265 ms and still 2 at the poll near
  315770 ms (a change would have been logged), and 0 by 316031 ms. With `field.lockPause` on (a testing feature, on in
  a by-ear session), `InputLockGate` ends the field controls' free roam while that word is non-zero, so
  `FieldControls` neither acted on L nor dropped it until the lock cleared.
- That the session had `field.lockPause` on is inferred from by-ear sessions turning testing features on; the log has
  no settings line `[NEEDS VERIFICATION]`. With it off, `InputLockGate` passes the raw free roam through and this
  leak can't happen this way.
- Raw free roam read 1 at both polls; had it dropped at the poll near 315770 ms the change would have been logged. A
  drop shorter than a poll can't be ruled out from these lines `[NEEDS VERIFICATION]`.
