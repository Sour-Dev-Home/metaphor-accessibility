# The Brightness screen keeps its level at +0x3e0 in its choice, 12 being neutral

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`settings-values-sessions-2026-11-22-to-29.md`](../raw-sources/settings-values-sessions-2026-11-22-to-29.md)
  for setting 21's values; the rest none, see Steps
- **Functions:**
  - ConfigBrightnessBaseChoice::vf72 | 0x140dabe40 | .ecode | Settings | known only | Passes the dword at `+0x3e0` to the brightness apply function. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x140dab0e0 | 0x140dab0e0 | .ecode | Settings | known only | Applies a brightness level: 12 sets the default gamma, other levels step from it. | finding; [NEEDS VERIFICATION] section

For #1087. The Brightness screen (`ConfigBrightnessChoice@ope@ui@app`, vtable `0x21d5668`), opened from the Graphics page's first row (row 0),
keeps the level it shows in its own choice, at `+0x3e0`, and its `vf72` applies it. Level 12 is neutral, which fits
the values 12–14 the Graphics page's setting 21 held in the 2026-11-29 session. The page's copy changed only after the
screen closed, so while the screen is open its level is the choice's, not the page's. The 2026-12-07 session's log
showed `+0x3e0` stepping with each slider press
([`memorandum-entry-page-and-brightness-level.md`](memorandum-entry-page-and-brightness-level.md)).

## Evidence

- `vf72` (`0xdabe40`, shared by `ConfigBrightnessChoice` and `TitleConfigBrightnessChoice`) calls `0xdab0e0` with the
  `u32` at `this+0x3e0` and returns 0.
- `0xdab0e0` takes that int: for 12 it sets a stored default; otherwise it sets the default plus `(12 - level)` times a
  step, clamped. So the int is a level with 12 as neutral.
- In the 2026-11-29 session (raw source above, lines around 745993), the Graphics page's copy read setting 21 as 13
  before the screen opened and 12 after it closed, with no copy logged while it was open: the hook reads a copy only
  on the four pages.
- Whether `this` in `vf72` is the choice's start, as the cursor's owner is, or 8 bytes in (as for
  `ResultDistributionPointChoice`'s second vtable, [`level-up-point-distribution-choice-static.md`](level-up-point-distribution-choice-static.md))
  is `[NEEDS VERIFICATION]`, so the Debug probe logs `+0x3d8` to `+0x3f8`.

## Steps

1. Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), 2026-12-01: `vtable 0x21d5668` lists
   `ConfigBrightnessBaseChoice` at `vf63`, `vf65`, `vf72` and `ConfigBrightnessChoice::vf73`.
2. `batch` with `decompile 0xdabe40` and `decompile 0xdab0e0`: the reads above.
3. Live check (Debug build, `OwnerStates`): open Graphics, its first row, then press left and right on the Brightness screen.
   The log's `owner-state` lines for `ConfigBrightnessChoice@ope@ui@app` should show one dword stepping by 1 with each
   press, starting at the page's setting 21.
