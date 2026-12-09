# Rumble reaches `XInputSetState` only from `.text1`; the readable seam is three small `.ecode` wrappers

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`)
- **Sources:** [`input-route-2026-11-16.md`](../raw-sources/input-route-2026-11-16.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`pad-sticks-in-pad-state-static.md`](pad-sticks-in-pad-state-static.md)
- **Functions:**
  - XInputSetState thunk | 0x14b39d6 | .ecode | Settings | known only | `jmp` through the import slot `0x17c1350` (`XINPUT1_4` ordinal 3); its one caller is at `0x11bc4c19` in `.text1`. | finding; docs/raw-sources/input-route-2026-11-16.md
  - unnamed, at 0x7b5b00 | 0x7b5b00 | .ecode | Settings | known only | Rumble start, the one the large-motor cutscene command uses: scales three integer arguments by 1/30, then jumps to a stub into `.text1`. | finding
  - unnamed, at 0x7b5b40 | 0x7b5b40 | .ecode | Settings | known only | Rumble start, the one the small-motor cutscene command uses: scales its integers by 1/30 and calls into `.text1`. | finding
  - unnamed, at 0x7b5b80 | 0x7b5b80 | .ecode | Settings | known only | Rumble stop: two calls into `.text1`. | finding
  - PadRumbleStart | 0x90d0f0 | .ecode | Settings | known only | Script function: a preset (any argument −1) or the two start wrappers with explicit values. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - PadRumbleStop | 0x90d190 | .ecode | Settings | known only | Script function: a stub to `0x7b5b80`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - PadRumblePreset | 0x2ee86e8 | .debug | Settings | known only | The global holding the preset singleton (RTTI `.?AVPadRumblePreset@dat@app@@`, vtable `0x210c598`). | finding

For #915. The game's final vibration call, `XInputSetState`, is made once, from `.text1` (`0x11bc4c19`), so the game's
own output path can't be hooked by the rules (ADR 0010). Every readable rumble request goes through three short
`.ecode` wrappers: two starts (`0x7b5b00`, `0x7b5b40`) and a stop (`0x7b5b80`), called by battle phases, battle
cutscene commands and the `PadRumbleStart` script function. Presets come from `COMMON/system/pad/PadRumblePresetData.bin`.
The cleanest route for the mod's own cue is to drive the pad itself through XInput, with no game code patched; the
wrappers are the place to observe the game's rumble, or to call it. Both need a live check.

## Evidence

Sections follow the section table quoted in [`field-player-frame-hook-static.md`](field-player-frame-hook-static.md)
(`.ecode` ends at `0x17c0000`, `.text1` starts at `0x36c5000`).

### The XInput import

[`input-route-2026-11-16.md`](../raw-sources/input-route-2026-11-16.md) names `XINPUT1_4.dll` ordinal 3 (slot
`0x17c1350`) as `XInputSetState`, from `dumpbin /exports` of the system's `xinput1_4.dll`, read only by the thunk at
`0x14b39d6`. Re-run on this build, the import listing finds that thunk's one call at `0x11bc4c19`, in `.text1`; the
Ghidra project finds no caller in analysed code. So the game's vibration state is set in protected code.

### The wrappers

- **`0x7b5b00`** converts its third, fourth and sixth arguments (`r8d`, `r9d`, the stack slot at `rsp+0x30`) to float,
  multiplies each by the float at `0x17d6ab8` (0.0333…, 1/30, read from the exe file), and jumps to `0x7b6000`, a stub
  into `.text1` (`0x8b18040`). The 1/30 suggests frames at 30 per second turned into seconds `[NEEDS VERIFICATION]`.
- **`0x7b5b40`** does the same for its own integers and calls a stub into `.text1` (`0x8b292c0`).
- **`0x7b5b80`** calls two `.text1` stubs (`0x8afbe40`, then `0x8b11c40` with its argument).
- **Which motor.** `CutsceneCmd_padRumble_L::vf5` (`0x2eaf70`) calls only `0x7b5b00`, and `CutsceneCmd_padRumble_S::vf5`
  (`0x2eb070`) only `0x7b5b40`. `_L` reads four 4-byte values from its command data (`+0x50` to `+0x5c`, the four
  `vf1` (`0x2eaee0`) loads) and passes 0, those four and a rounded frame count. So `0x7b5b00` is likely the large
  (low-frequency) motor and `0x7b5b40` the small one `[NEEDS VERIFICATION]`; the first argument 0 is likely the pad
  number `[NEEDS VERIFICATION]`.
- **Callers** (`callers 0x7b5b00` and `0x7b5b40`, the same set but the cutscene commands): battle phases
  `AdvantageousTransition::vf1` (`0x22c580`), `Annihilation::vf1` (`0x232b80`) and `Series::vf1` (`0x2490d0`);
  `PadRumbleStart` (`0x90d0f0`); and unnamed `0x148bf0`, `0x1772d0`, `0x1bbe70`, `0x40caf0`, `0x50a520`, `0xf5be50` and
  `0xff5cc0`. What each unnamed caller is, `[NEEDS VERIFICATION]`.
- **The event command.** `evt_IF_Command_PAD_RUMBLE` (`0x18173d8`) exists, and `evt_SER_Command_PAD_RUMBLE`
  (`0x1817498`) is its serialised form. Its `vf9` (`0x78e8e0`) does not call `0x7b5b00` directly (it is not among
  `callers 0x7b5b00`); how the event reaches the rumble wrappers is `[NEEDS VERIFICATION]`.

### Script functions and presets

- **`PadRumbleStart`** (`0x90d0f0`) takes ten arguments. If any of the third to tenth is −1, it calls a `.text1` stub
  (`0x8af7aa0`) with the first argument: a preset by number `[NEEDS VERIFICATION]`. Otherwise it calls `0x7b5b00` and
  `0x7b5b40`. `PadRumbleStop` (`0x90d190`) is a stub to `0x7b5b80`. `DebugPadRumblePresetRuntimeTest` (`0x904be0`)
  returns 0.
- **The preset table.** `0x8994a0`, the resource set-up (its allocations name `resrcInit.c`), creates the
  `PadRumblePreset` singleton at `0x2ee86e8` and loads it through a `.text1` stub (`0x4329e10`), so the file name isn't
  in readable code. `base.cpk` holds `COMMON/system/pad/PadRumblePresetData.bin` (504 bytes) and
  `PadRumblePresetData_Debug.bin` (2,744 bytes). Their layout is `[NEEDS VERIFICATION]`.

### Seams for #915

| Route | Game code patched? | Notes |
|---|---|---|
| The mod calls `XInputSetState` itself (`xinput1_4.dll`, loaded by the mod) | None | Cleanest under rule 5 and ADR 0010. May fight the game's rumble (both write the same motors), and Steam Input may not pass it on `[NEEDS VERIFICATION]` |
| The mod calls `0x7b5b00`/`0x7b5b40`/`0x7b5b80` | None (calls, not hooks) | Uses the game's own path and its vibration setting, but runs `.text1` code behind the stubs; argument meanings unpinned |
| Read hook on `0x7b5b00` and `0x7b5b40` | Detour on `.ecode` bodies | Tells the mod when the game rumbles, for example to hold its own cue back. `0x7b5b00` is a 0x3b-byte body ending in a `jmp`; long enough for a detour `[NEEDS VERIFICATION]` with the loader |

**The route taken (#915).** The first row: the mod calls `XInputSetState` itself (`XInputMotors`), on user indices 0
to 3, with the signature, the 0 to 65,535 motor range and "the left motor is the low-frequency rumble motor" from
[`xinput-set-state-2026-12-09.md`](../raw-sources/xinput-set-state-2026-12-09.md). The first cue is the blocked bump,
behind the testing setting `bumpRumble`. That the game sets the motors only when it rumbles, not on every frame (which
would cut the mod's pulse short), can't be read: its one call is in `.text1` `[NEEDS VERIFICATION]`.

## In-game checks

1. With a controller and vibration on, turn on `bumpRumble` and walk into a wall: is it felt with Steam Input on and
   off, and does a battle start's own rumble still come through?
2. Log the read hook's arguments on `0x7b5b00`/`0x7b5b40` through a battle start (an `AdvantageousTransition`) to pin
   the argument meanings and the motor split.
3. Does the game's Controller Vibration setting gate the wrappers or only the `.text1` side? Turn it off and repeat 2.

## Steps

1. Game exe SHA-256 checked against the build above (PowerShell `Get-FileHash`); the shared Ghidra project used is
   the only one in `out/ghidra/`, the folder named after that hash.
2. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --imports "$METAPHOR_GAME_EXE" xinput` for the
   import slots and their references with sections.
3. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`, JDK 25.0.5): `decompile` of `0x90d0f0`, `0x90d190`,
   `0x904be0`, `0x7b5b00`, `0x7b5b40`, `0x7b5b80`, `0x78e8e0`, `0x2eaee0`, `0x2eaf70`, `0x8994a0`; `disasm 0x7b5b00`;
   `callers` of `0x14b39d6`, `0x7b5b00`, `0x7b5b40`, `0x7b5b80`; `vtable` of `0x210c598`, `0x18173d8`, `0x1817498`,
   `0x17e0e88`, `0x17e0ef8`; `global 0x210c598`.
4. The float at `0x17d6ab8` read from the exe file (file offset = RVA − `0x17c0000` + `0x17bee00`).
5. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk rumble`.
