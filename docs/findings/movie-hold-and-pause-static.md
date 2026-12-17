# A 2D movie waits each frame for its ready check before it plays, and the Skip? menu pauses it through a by-id call

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [movie-pause-open-static.md](movie-pause-open-static.md) and
  [skip-menu-open-ui-sound.md](skip-menu-open-ui-sound.md)
- **Functions:**
  - MovieIsReady | 0x14148cba0 | .ecode | Menus | hooked | The movie manager's ready check by id: the movie's slot 4, or 0 for no movie | finding; src/Metaphor.Hooks/MovieProbeHooks.cs
  - MoviePlay | 0x14148c520 | .ecode | Menus | hooked | The movie manager's play by id: the movie's slot 1 | finding; src/Metaphor.Hooks/MoviePlayListener.cs
  - MoviePause | 0x14148d2d0 | .ecode | Menus | hooked | The movie manager's pause by id and on/off byte: the movie's slot 10 | finding; src/Metaphor.Hooks/MoviePauseListener.cs
  - unnamed, at 0x14148caf0 | 0x14148caf0 | .ecode | Menus | known only | The movie manager's is-paused by id: the movie's slot 11 | finding
  - unnamed, at 0x140a61750 | 0x140a61750 | .ecode | Menus | known only | The app movie manager's per-movie step: wait for ready, play, wait for playing, then each frame the playing step | finding
  - unnamed, at 0x140a5ec90 | 0x140a5ec90 | .ecode | Menus | known only | The playing step: on the skip button pauses the movie and opens Skip?, on the close resumes it | finding

For #1356. A movie the app movie manager plays (`AppMovieManager`, its task `0xa61a30`) is started only after the
manager's ready check `0x148cba0` says yes, which it asks again each frame while it says no. So the mod can hold a
movie at its start by answering no, without touching the player. The Skip? menu's open pauses the movie through the
manager's pause `0x148d2d0` with 1, and its close resumes it with 0; the mod could make the same call. Both are our
reading; neither has been tried in the game `[NEEDS VERIFICATION]`.

## Evidence

- **The movie classes.** `TPL::movie::MovieSofdecWIN64` (vtable `0x2367398`, all 33 slots in `.ecode`) holds a CRI
  Mana player handle at `+0xf8` and its own state at `+0xf0`. Its slot 10 (`0x14a8740`) passes a byte to `0x14b96b0`,
  which stores it at the handle's `+0x160`, then hands it on; slot 11 (`0x14a8490`, through `0x14b9320`) reads `+0x160`
  back. That these are `criManaPlayer_Pause` and its getter is our reading from their shape and their CRI error ids
  (`E2010070200M`, `E2011042000M`), `[NEEDS VERIFICATION]`. The pause's own work goes on in `.text1`, which nothing here
  hooks or reads.
- **The by-id wrappers.** Each takes the movie's 32-bit id, looks the movie up with `0x148c7a0`, then jumps to one of
  its slots: `0x148cba0` to slot 4 (`0x14a8510`: a flag bit at `+0x738` set and the state at `+0xf0` not 2; that this means "prepared" is `[NEEDS VERIFICATION]`), `0x148c520` to slot 1,
  `0x148cb40` to slot 7 (`0x14a84e0`, the player's status is 5), `0x148caf0` to slot 11, `0x148d2d0` to slot 10.
- **The hold point.** The per-movie step `0xa61750` keeps the movie's step at `+0x90`. In step 1 it asks
  `0x148cba0(id)`; on yes it sets step 3 and calls `0x148c520(id, …)`; on no it returns and asks again next frame. The
  start request `0xa60b40` does the same in its case 1 (`0xa60cd4`, then `0xa61308`): on no it returns false. These
  two are the only analysed callers of `0x148cba0` (the other reference is data in `.xcode`). So answering no holds the
  movie unplayed. What the screen shows and whether the game's other timers (the event that waits for the movie, its
  subtitles) wait with it is `[NEEDS VERIFICATION]` by ear.
- **The pause.** The playing step `0xa5ec90` reads the pad and keys (`0x7ae520`, `0x7b3390`); when one of its buttons
  is pressed and `0x148caf0(id)` says not paused, it calls `0x148d2d0(id, 1)`, `0x92dc10(1)`, slot 10 of the object
  at global `0x2f04a18` with 1, shows UI `0x9b` (`0xf643d0`), and plays UI sound 4 (`0x92e3e0`, the Skip? menu's
  open cue, [skip-menu-open-ui-sound.md](skip-menu-open-ui-sound.md)). Its close paths call `0x148d2d0(id, 0)`,
  `0x92dc10(0)` and the same slot with 0. A lambda (`0xa62490`) also calls `0x148d2d0` with a stored id and byte. What
  `0x92dc10` and the global's slot 10 pause (the sound, the subtitles) is `[NEEDS VERIFICATION]`; a mod pause that
  calls only `0x148d2d0` may leave them running.
- **Feasibility.** (a) Hold at start: feasible by hooking `0x148cba0` and answering no while held; the probe below
  does it for 5 s. (b) Pause and resume: the game's own call is `0x148d2d0(id, on)` on its game thread, with the two
  side calls above. The mod would have to call a game function, which architecture rule 10 doesn't list for any hook
  yet, from a hook on the game thread; not built here.
- **Fallback.** If neither works by ear, the line before the movie starts is the ready check's first yes (the
  probe's `movie hold-start`), or the play `0x148c520`.

### Signatures

`MovieIsReady`, `MoviePlay` and `MoviePause` are each the whole wrapper, with the lookup call's displacement
wildcarded (the ready check keeps its upper two bytes, `FF FF`, since another wrapper of the same shape at `0x7c5db0`
matches otherwise); one match each on disk (`tools/Metaphor.SignatureCheck/movie-player-probes.json`). None starts
with `E9`, so none is a jump stub into `.text1` ([ADR 0010](../adr/0010-text1-hooks-stay-opt-in.md)). Not yet
checked in memory.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
2026-12-03, one `pwsh scripts/dev/ghidra.ps1 batch` file per step:

1. `vtable` of `TPL::movie::MovieSofdecWIN64`, `TPL::movie::MovieSofdec`, `app::ui::UUIC_Common_MoviePause` (class
   names from the exe's RTTI strings); `decompile` of each `MovieSofdecWIN64` slot.
2. `decompile` of `0x14b96b0`, `0x14b8f10`, `0x14bbbc0`, `0x14b9720`, `0x14b9320`; `callers` of `0x14b96b0`.
3. `global` of the strings `MovieManagerTask`, `AppMovieManager`, `MoviePlay`, `EventMoviePlay` (their RVAs from the
   PE section table); `decompile` of `0xa63230`, `0xa61a30`, `0xa61750`, `0xa60b40`.
4. `callers 0x148c7a0`, then `disasm` of each caller to map wrapper to slot; `callers` of `0x148cba0`, `0x148c520`,
   `0x148d2d0`, `0xa5ec90`; `decompile` of `0xa5ec90`, `0xa62490`, `0x92dc10`.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" <rva> 48` on the three
   wrappers and `0x7c5db0`, then `--probes` with `movie-player-probes.json`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

### Probe, for the by-ear check

A Debug build logs `movie play id=…` and `movie pause id=… on=1|0` (always), and with `opt-in-movie-hold.txt`
(`pwsh scripts/dev/session.ps1 run -OptIn movie-hold`) holds each ready movie 5 s, logging `movie hold-start` and
`movie hold-release` (`src/Metaphor.Hooks/MovieProbeHooks.cs`). Since #1540 the pause hook ships in Release too
(`src/Metaphor.Hooks/MoviePauseListener.cs`): with cue 4 its call marks the Skip? menu's open, also by a mouse click.
Since #2160 the play hook ships too (`src/Metaphor.Hooks/MoviePlayListener.cs`); the hold at the ready check stays a
probe, because a movie's file, so its card, compiles only after its play
([movie-start-order-and-focus-pause-session.md](movie-start-order-and-focus-pause-session.md)).
