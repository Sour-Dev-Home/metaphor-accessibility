# The game's real-time countdown is one shared timer widget whose tick is readable `.ecode` with a pause flag

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md),
  [`field-enemy-awareness-static.md`](field-enemy-awareness-static.md),
  [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md),
  [`menu-animation-speed-static.md`](menu-animation-speed-static.md),
  [`field-player-frame-hook-static.md`](field-player-frame-hook-static.md)
- **Functions:**
  - UUIC_Common_Timer vtable | 0x2256508 | .udata | Field | known only | The countdown widget's class (RTTI `.?AVUUIC_Common_Timer@ui@app@@`). | finding
  - UUIC_Common_Timer::vf13 | 0xf99930 | .ecode | Field | known only | The countdown's tick: subtracts the frame delta from the time left unless paused, handles the warning threshold and expiry. | finding
  - UUIC_Common_Timer::vf10 | 0xf99900 | .ecode | Field | known only | Sets the countdown's pause byte at `+0x29`. | finding
  - unnamed, at 0xf996b0 | 0xf996b0 | .ecode | Field | known only | Sets the time left (`+0x1c`) and the running bytes; a negative time reloads it from counter `0xf5`. | finding
  - unnamed, at 0xf99710 | 0xf99710 | .ecode | Field | known only | Ends the countdown and saves the time left into counter `0xf5` in hundredths. | finding
  - Timer_Pause | 0x912710 | .ecode | Field | known only | Script function: calls the countdown's slot 10 with its argument. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - Timer_Start | 0x9127d0 | .ecode | Field | known only | Script function: sets the time left, hands it to the layout, then unpauses the countdown. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - Timer_SetPinchTime | 0x9127a0 | .ecode | Field | known only | Script function: sets the warning threshold at `+0x2c`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x6b79e0 | 0x6b79e0 | .ecode | Field | known only | Registers a field entry script; kind 2 also starts the shared countdown. | finding
  - mgwTimer vtable | 0x211d338 | .udata | Field | known only | A named stopwatch on `_Xtime_get_ticks`, built only from `.xcode` references. | finding

For #963. Static analysis finds one real-time countdown in the readable code: the shared timer widget
`UUIC_Common_Timer`, driven by the `Timer_*` script functions and by kind-2 field entry scripts. Its tick (`vf13`,
`0xf99930`) is readable `.ecode` and already skips while the widget's own pause byte is set, so an easier option
(slower countdown, or no countdown) is technically feasible without touching `.text1`. Field enemies are real time
too, and the field's speed can be scaled ([field pause note](field-time-pause-scale-static.md)). Calendar deadlines are
counted in days, not seconds. Which events use the countdown is `[NEEDS VERIFICATION]`.

## Evidence

Names are RTTI names (vtables), script registration names
([`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)), or
`unnamed`. Sections follow the section table quoted in
[`field-player-frame-hook-static.md`](field-player-frame-hook-static.md) (`.ecode` ends at `0x17c0000`, `.text1` starts
at `0x36c5000`).

### The countdown widget

| What | Where | Confidence |
|---|---|---|
| Time left | `float` at timer `+0x1c` | High in code |
| Running | byte `+0x28` (`0xf99760`, `Timer_IsActive`'s callee, returns it) | High in code |
| Paused | byte `+0x29`, written by `vf10` (`0xf99900`); other writers not searched | High in code |
| Warning threshold ("pinch") | `float` `+0x2c`, written by `0xf99910` (`Timer_SetPinchTime`'s callee) | High in code |
| Below threshold | byte `+0x30`, toggled by `vf13` when the time left crosses `+0x2c` | High in code |
| Layout object | pointer `+0x20`, handed to `0xd32a40` and `0xd32e80` | Medium: those sit among `SystemTimerLayout`'s (`0x21c08f0`) functions `[NEEDS VERIFICATION]` |

- **The tick.** `vf13` returns at once unless `+0x28` is set and `+0x29` is clear. Otherwise it subtracts
  `FrameDelta` (`0x1070ef0`, [menu animation note](menu-animation-speed-static.md)) from `+0x1c`. At or below zero it
  sets the time to 0 and calls `0x3b39e0(0xf5, -1)`; above zero it re-checks the threshold. Either way it then passes
  the time left to the layout. It reads the raw frame delta, not the field's scaled one, so whether the field's speed
  scale slows it is `[NEEDS VERIFICATION]`.
- **Counter `0xf5`.** `0xf99710` (`Timer_End`'s callee) writes `0x3b39e0(0xf5, time left × 100)`; `0xf996b0` with a
  negative time reads `CounterGet(0xf5)` (`0x3b07e0`, [day-advance note](day-advance-watches-static.md)) × 0.01. The
  constants `0x17c4154` and `0x17c4150` read as the floats 100.0 and 0.01 in the exe file. So counter `0xf5` holds the
  time in hundredths, and −1 on expiry. That `0x3b39e0` is the counter setter is `[NEEDS VERIFICATION]` (it pairs with
  `CounterGet` in [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md)'s steps). Whether
  the time is in seconds depends on `FrameDelta`'s unit, `[NEEDS VERIFICATION]`.
- **Script control.** `Timer_Open` (`0x9126f0`), `Timer_Start` (`0x9127d0`), `Timer_Pause` (`0x912710`), `Timer_End`
  (`0x912640`), `Timer_Close` (`0x9125e0`), `Timer_Get` (`0x9126b0`, returns `+0x1c`), `Timer_IsActive` (`0x9126d0`)
  and `Timer_SetPinchTime` (`0x9127a0`) each fetch the one timer object, then call the widget functions above.
  `Timer_Pause` calls vtable slot 10 (`+0x50`, `vf10`) with its argument.
- **The getter is protected.** Every `Timer_*` function fetches the timer through `call 0x131280` (`disasm 0x9126b0`),
  a stub that jumps into `.text1` (`0x39efe50`). Hooks on it are off-limits (ADR 0010, and `.ecode` stubs into
  `.text1` likewise); a mod gets the object as `vf13`'s `this` instead.
- **Field entry scripts.** `FldEntryTimerScript_Register` (`0x8dd890`) calls `0x6b79e0(2, 2, …)`,
  `FldEntryTimerLinkScript_Register` (`0x8dd860`) kind 3, `FldGmcRegisterTimerScript` (`0x8df1c0`) and
  `FldHitCollisRegisterTimerScript` (`0x8dfae0`) kind 4. `0x6b79e0` keeps a list at `0x2ee79b8`; for kind 2, when no
  kind-2 entry is in it, it makes the same three calls as `Timer_Start`: set the time (`0xf996b0`), hand it to the
  layout (`0xf998c0`) and unpause (slot 10 with 0). The allocation names the source file `fldEntryScript.cpp`. What kinds 3 and 4 time is
  `[NEEDS VERIFICATION]`.

### Other candidates

- **`mgwTimer`** (`0x211d338`): its three functions (`0x9767d0`, `0x976920`, `0x976a60`) set a name ("NoName" by
  default) and start and stop times from `_Xtime_get_ticks`: a stopwatch, not a countdown. They are referenced only
  as data from `0x14c64148`–`0x14c64190`, in `.xcode`, so no readable code uses it. What it times is
  `[NEEDS VERIFICATION]`.
- **Battle.** `btl::phase::PinchEscape` (`0x17db3e8`): `vf1` returns 7 and `vf2` waits on a child object, then moves to
  the `Fight` phase. No timer is read there. No battle countdown was found; battle turns wait for input, as far as
  static reading shows.
- **`fldBadStatusRecovery`** (`0x180b528`): only its destructor is readable; nothing addresses the vtable. Not a timer
  lead.
- **Field enemies.** Real time; their AI and sight are in
  [`field-enemy-awareness-static.md`](field-enemy-awareness-static.md). The field's speed scale is the lever; see
  [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md).
- **Calendar deadlines.** Day-based: a quest's days left comes from its start day and the quest table's limit
  ([`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md)); the script function
  `Quest_GetNumSpecifiedDaysToLimit` (`0x90db10`) exists. No wall-clock pressure, so an accommodation there would be a
  rule change (more days), not a timing one; out of scope here.
- **Timed choices.** Nothing found: the script names hold no timed-choice function, and `0x9eb890`, which builds
  `APP_MSG_SELECT_OPTION` lists, reads no clock. `[NEEDS VERIFICATION]` in play.

### Feasibility (rule 5, ADR 0010)

| Mechanic | Option | Feasible? |
|---|---|---|
| Shared countdown | Slow it (scale what `vf13` subtracts) or stop it (hold `+0x29` set) | Yes in principle: `vf13` is a full `.ecode` body, not a stub. A behaviour-changing hook (ADR 0007) behind the build check; off by default. Single-player only, no protection touched. |
| Field enemies | Slow the field while the player is near one | Possibly, through the field's speed scale; see the field pause note |
| Calendar deadlines | None needed for timing | Not a real-time mechanic |

## In-game checks

1. Which events run a countdown: hook `vf13` read-only (log `this`, `+0x1c`, `+0x28`, `+0x29` once per second) and play
   through a timed sequence; or search the game's compiled scripts in `base.cpk` for `Timer_Start` and
   `FldEntryTimerScript_Register`.
2. Whether `FrameDelta` is seconds: compare `+0x1c` against a stopwatch over 10 s.
3. What reacts to counter `0xf5` = −1 (the expiry).

## Steps

1. Game exe SHA-256 checked against the build above (PowerShell `Get-FileHash` on the exe Reloaded-II registers). The
   shared Ghidra project used is the only one in `out/ghidra/`, the folder named after that hash.
2. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`, JDK 25.0.5): `decompile` of `0x9126f0`, `0x9127d0`,
   `0x912710`, `0x9127a0`, `0x9126b0`, `0x9126d0`, `0x912640`, `0x9125e0`, `0xf99530`, `0xf996b0`, `0xf996f0`,
   `0xf99710`, `0xf99760`, `0xf997c0`, `0xf998c0`, `0xf99900`, `0xf99910`, `0xf99930`, `0x8dd890`, `0x8dd860`,
   `0x8df1c0`, `0x8dfae0`, `0x6b79e0`, `0x9767d0`, `0x976920`, `0x976a60`, `0x6b2870`, `0x250cb0`, `0x22bc10`,
   `0x9eb890`; `disasm 0x9126b0`; `callers` of `0xf996b0`, `0x6b79e0`, `0x9767d0`, `0x976920`, `0x976a60`; `vtable`
   of `0x2256508`, `0x21c08f0`, `0x211d338`, `0x180b528`, `0x17db3e8`; `global` of `0x211d338`, `0x180b528`.
3. The floats at `0x17c4150` and `0x17c4154` read from the exe file (file offset = RVA − `0x17c0000` + `0x17bee00`,
   the `.udata` section's raw pointer).
