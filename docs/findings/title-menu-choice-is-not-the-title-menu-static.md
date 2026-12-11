# `TitleMenuChoice` is not the title menu: the title menu is `TitleChoice`, and `TitleMenuChoice` handles no input

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do (the
  message logs of earlier play sessions, read only)
- **Sources:** [`screen-class-session-2026-11-17.md`](../raw-sources/screen-class-session-2026-11-17.md)
- **Functions:**
  - unnamed, at 0xe2c1c0 | 0xe2c1c0 | .ecode | Menus | known only | `TitleMenuChoice`'s constructor: sets its vtable (`0x21f10b0`) and an empty 8-entry array at `+0x3e0`. | finding
  - unnamed, at 0xd5c6b0 | 0xd5c6b0 | .ecode | Menus | known only | A screen factory switching on a screen number; case `0x3e` makes a `TitleMenuChoice`, case `0x40` a `HumanParamChoice`. | finding

For #1917. The screen census lists `TitleMenuChoice@ope@ui@app` as unhandled, and it should stay so: the title menu a
player hears ("Load, 2 of 8") is `TitleChoice@ope@ui@app`, which `TitleMenuFocus` already claims. `TitleMenuChoice`
overrides the three functions other choices use to build their rows and give the cursor its count with empty bodies,
and no logged session has named it.

## Evidence

- **The title menu's class.** Every cursor record on the title menu in the session fixture
  `tests/fixtures/sessions/title-screen-class.txt` names `screen=TitleChoice@ope@ui@app`, and the census counts
  `TitleChoice` in all 28 play sessions whose logs name a screen class. The transcripts that spoke "Load, 2 of 8"
  (sessions of 2026-11-21) have no `TitleMenuChoice` record: `grep -rl TitleMenuChoice` over the sessions folder finds
  nothing.
- **No rows.** `TitleMenuChoice`'s vtable overrides slots 14, 16 and 17 (`0xe2ec70`, `0xe2ebe0`,
  `0xe2f090`), as `TitleChoice` does (`0xe2ec60`, `0xe2e9a0`, `0xe2ec80`); in the follower, Akademeia and Synthesis
  choices these slots build the rows and give the cursor its count (the
  [follower abilities note](follower-abilities-akademeia-party-synthesis-rows-static.md)). All three return at once.
  Its layout base is `SingleChoiceBase_WithLayout<app::ui::TitleLayout>`, as `TitleChoice`'s is.
- **One maker.** Only the factory `0xd5c6b0` reaches the constructor (through `0xd553a0`, case `0x3e`). Which game state
  asks for screen `0x3e`, and whether it is ever shown, are `[NEEDS VERIFICATION]`; it may be left over from
  development.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21f10b0` and `vtable 0x21f16b8`: the two classes' overrides.
2. `global 0x21f10b0`: the constructor `0xe2c1c0`; `callers 0xe2c1c0`, then `callers 0xd553a0`: the factory `0xd5c6b0`.
3. `decompile` `0xe2c1c0`, `0xe2ec70`, `0xe2ebe0`, `0xe2f090`, `0xd5c6b0` (its `case 0x3e` and `case 0x40`).
4. Over the sessions folder: `grep -rl TitleMenuChoice` (no file) and `grep -rn "Load, 2 of 8"` (transcripts of
   2026-11-21), then the census's `TitleChoice` row.
