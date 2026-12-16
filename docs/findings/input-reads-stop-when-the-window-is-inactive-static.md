# The keyboard read stops while the game's window is inactive, and a pad read fails when its pad is not connected

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`pad-and-keyboard-state-2026-11-16.md`](../raw-sources/pad-and-keyboard-state-2026-11-16.md)
- **Functions:**
  - GameWindowProc | 0x10c2880 | .ecode | Menus | hooked | Keeps whether the window is active in the byte at 0x2f13ded, from `WM_ACTIVATE`. | finding; src/Metaphor.Hooks/InputHooks.cs
  - PadRead | 0x10d0a00 | .ecode | Menus | hooked | Returns 0 when `XInputGetState` fails, as it does for a pad that is not connected. | finding; src/Metaphor.Hooks/PadReadHook.cs

For #2074: how the key list learns that the player left the game's window or lost the pad, with no hook of its own.

## Evidence

**The window.** The byte at `0x2f13ded`, which the raw source above left open, is written only in the window procedure,
in its case 6 (`WM_ACTIVATE`): `0x10c31cf` sets it from a comparison and `0x10c329a` clears it. `KeyboardRead`
(`0x10d0de0`) clears its state and returns 0 while the byte is 0, and `0x10d0960` reads it too. So an inactive window
gives the game no keys, and nothing here tells the mod when that starts. `WM_KILLFOCUS` (`0x0008`) reaches the same
procedure when the window loses the focus
([Microsoft's page](https://learn.microsoft.com/windows/win32/inputdev/wm-killfocus)); the mod's window hook takes
that. That it arrives in the game on Alt+Tab is `[NEEDS VERIFICATION]`.

**The pad.** `PadRead` returns 0 when `XInputGetState` returns anything but 0, which it does for a controller that is not
connected ([Microsoft's page](https://learn.microsoft.com/windows/win32/api/xinput/nf-xinput-xinputgetstate)). It also
returns 0 while the float at `0x27baabc` is below the constant at `0x17c9824`; what that float is stays
`[NEEDS VERIFICATION]`. A connected pad's reads also fail in the game's own gaps of 179 to 207 ms, together with the
keyboard's ([logged](../raw-sources/pad-read-return-session5-2026-11-17.md)), so the mod takes a pad as gone only after a
second. Whether Steam Input passes an unplugged pad on as not connected, or keeps a virtual one at rest,
is `[NEEDS VERIFICATION]`.

## Steps

1. `pwsh scripts/dev/ghidra.ps1 decompile 0x10d0a00` and `0x10d0de0` (Ghidra 12.2, the project built for this game
   build).
2. `pwsh scripts/dev/ghidra.ps1 global 0x2f13ded`, then `disasm 0x10c2880` around the two writes.
