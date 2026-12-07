# The game's pad mask is its own bit order, not XInput's; LB and Y read as our table names them

- **Game build:** 548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504 (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do; with the static reading the raw source below made by opening the shipped executable in a disassembler as-is
- **Sources:** [`pad-and-keyboard-state-2026-11-16.md`](../raw-sources/pad-and-keyboard-state-2026-11-16.md) (the
  mapping, read from `PadRead`'s disassembly)
- **Functions:**
  - PadRead | 0x10d0a00 | .ecode | Settings | hooked | Turns XInput's `wButtons` into the game's own 16-bit pad mask. | docs/raw-sources/pad-and-keyboard-state-2026-11-16.md; src/Metaphor.Hooks/PadReadHook.cs

`PadRead` reorders XInput's buttons into a mask of the game's own (D-pad Down is XInput `0x0002` and the game's
`0x0040`; Y is XInput `0x8000` and the game's `0x1000`). The mod reads and binds the game's mask, so XInput's order
never applies. #1737's doubt, LB+Y saying the enemy details though the next enemy is LB + D-pad Down, was the
maintainer's own rebind, not a wrong name.

## Evidence

- **Static (the raw source):** `dumpbin /disasm` over `PadRead`; each `test`/`or`/`cmove` pairs one `wButtons` bit
  with one game bit. Its XInput names match the Windows SDK's `Xinput.h` exactly (Steps, 1), so the left column is
  right; the right column is the game's order: 13 of XInput's 14 buttons move (only B keeps `0x2000`), and the
  triggers, analogue in XInput, get bits of their own (`0x0100`, `0x0200`). `src/Metaphor.Core/Settings/BindingNames.cs`
  uses that right column.
- **Live, by ear, 2026-12-06 (Debug build, Xbox-style pad, runs 3 and 4):** the message log's `input pad0 buttons=`
  lines read `0x1400` 12 times in battles, each after `0x0400` (LB) alone, each handed on as `0x0000` (taken by the
  mod); "First enemy, about 6 eighths left, 1 of 3, weak to ..." was queued 13 ms after the first. `0x0440` (LB with
  D-pad Down by our table) never appeared. The maintainer's settings file holds
  `keys.battle.enemyNextKeyChord1Buttons: "LB+Y"`, which `BindingNames.Buttons` reads as `0x1400`. The player pressed
  what they call LB and Y, the game wrote `0x0400 | 0x1000`, and our table names those LB and Y.
- D-pad Down alone read `0x0040` 58 times in that session, but which physical button made each is not logged.
- **Not settled:** the other 14 names (A, B, X, the D-pad, Menu, View, L3, R3, RB, the triggers) are static only, and
  a non-Xbox pad, or one through Steam Input's remapping, may differ: `[NEEDS VERIFICATION]`. #1737's `pad-bits`
  capture line (below) settles them.

## Steps

1. Windows SDK 10.0.26100.0, `Include/10.0.26100.0/um/Xinput.h`, lines 81 to 94: `XINPUT_GAMEPAD_DPAD_UP` `0x0001`,
   `DPAD_DOWN` `0x0002`, `DPAD_LEFT` `0x0004`, `DPAD_RIGHT` `0x0008`, `START` `0x0010`, `BACK` `0x0020`, `LEFT_THUMB`
   `0x0040`, `RIGHT_THUMB` `0x0080`, `LEFT_SHOULDER` `0x0100`, `RIGHT_SHOULDER` `0x0200`, `A` `0x1000`, `B` `0x2000`,
   `X` `0x4000`, `Y` `0x8000`; compare with the raw source's left column.
2. The 2026-12-06 session's message log: `grep "input pad0 buttons" message-log.txt | grep -o "buttons=0x[0-9a-f]*" |
   sort | uniq -c`, then the transcript's line at the first `0x1400`'s time.
3. To settle the rest: a Debug build with `opt-in-playthrough-probes.txt` in the mod's folder logs
   `capture pad-bits pad0 mask=0x0440 down=0x0040(DpadDown) up=0x0000(none) held=0x0400(LB)` on each mask change. In
   a battle, hold LB and press A, B, X, Y and each D-pad direction once, then F8; each `down=` should name the button
   pressed.
