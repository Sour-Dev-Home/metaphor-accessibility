# A playing movie can be paused at a time from its own playing step, by id, with the time read through the movie manager

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [movie-hold-and-pause-static.md](movie-hold-and-pause-static.md) and
  [movie-playback-speed-and-tint-static.md](movie-playback-speed-and-tint-static.md)
- **Functions:**
  - MoviePlayingStep | 0x140a5ec90 | .ecode | Menus | hooked | The app movie manager's playing step: each frame of a playing movie, paused or not; reads the skip and confirm buttons and pauses, resumes or skips the movie | finding; src/Metaphor.Hooks/MoviePlayingStepHook.cs
  - MovieTime | 0x14148c630 | .ecode | Menus | known only | The movie manager's time by id: the movie's slot 21, its current frame's time over its unit as a float, or 0.0 for no movie; the mod calls it | finding; src/Metaphor.Hooks/MoviePlayingStepHook.cs
  - unnamed, at 0x14092dc10 | 0x14092dc10 | .ecode | Menus | known only | The playing step's first side call on pause and resume: an empty body, two lock-and-unlock pairs and nothing else | finding
  - unnamed, at 0x142f04a18 | 0x142f04a18 | .data | Menus | known only | Global the start request sets to the movie's letterbox or subtitles UI component; the playing step calls its slot 10 with the pause byte | finding; [NEEDS VERIFICATION] section

For #1018 (#822's design: pause at a described moment, read, resume). The app movie manager calls its playing step
`0xa5ec90` once a frame while a movie plays, paused or not, with the movie's entry, whose id is at `+4`. A hook observing
that step is on the game's thread at a moment the game itself pauses and resumes the movie: the mod can read the
movie's time there through `0x148c630(id)` and call the Skip? menu's own pause `0x148d2d0(id, 1)`, then `(id, 0)`. All
of it is our reading of the code; none of it has run in the game `[NEEDS VERIFICATION]`.

## Evidence

- **The step runs while paused.** The per-movie step `0xa61750`, in its playing state (4), calls `0xa5ec90(entry)`
  each frame while the movie's slot 7 (via `0x148cb40`: the player's status is 5) says it plays, and returns done once
  it doesn't. The Skip? menu's resume (`0x148d2d0(id, 0)`) is made from inside `0xa5ec90`, so the step must still run
  while the movie is paused, so the player's status stays 5 through a pause; that last step is inference
  `[NEEDS VERIFICATION]`.
- **The entry and its id.** Every by-id call in `0xa61750` and `0xa5ec90` passes `*(u32*)(entry + 4)`; `0xa5ec90`
  starts by returning at once when the byte at `+0xe` is set (set by `0xa61750` as the movie's closing fade starts).
- **The pause and its side calls.** On its pause, `0xa5ec90` calls `0x148d2d0(id, 1)`, then `0x92dc10(1)`, then slot
  10 of the object at the global `0x2f04a18` with 1; its resume does the same with 0. `0x92dc10` is an empty body (two
  lock-and-unlock pairs, its argument unused), so it pauses nothing. The global is set by the start request `0xa60b40`
  from one of two component lookups by type: `UUIC_Common_LetterBox` (via `0x465c40`) or `UUIC_Common_MovieSubtitles`
  (via `0xa5bcd0`), the RTTI names read from the type descriptors at `0x2bbaa88` and `0x2bc70b8`; it is cleared as the
  movie ends. The letterbox's slot 10 is `UUIC_Parts_Base::vf10`, an empty body shared by 117 classes; the subtitles'
  slot 10 (`0xf73f40`) posts one request to its layout on 1 and requests `0x405` and `0x407` on 0. So the only side
  effect a mod pause that calls `0x148d2d0` alone leaves out is that subtitles request; what it does (hide the line,
  stop its fade) is `[NEEDS VERIFICATION]` by eye. If the game's own confirm then resumes a mod pause, the step sends
  the subtitles' resume requests with no matching pause request before them; whether that is harmless is
  `[NEEDS VERIFICATION]` too.
- **The mod's pause is heard as any pause.** Its call goes through the movie pause hook like the game's, so the Skip?
  menu's speech (`SkipSceneQuestion`) sees it; it says "Skip?" only when cue 4 lands within its pairing window, which
  the mod's pause doesn't play. A cue 4 from elsewhere at that moment would be misread `[NEEDS VERIFICATION]`.
- **What the step does while paused.** With the movie paused, `0xa5ec90` (on a movie whose byte `+0x3c` is set, the
  ones the Skip? menu covers) reads the Skip? menu's answer; with no answer it skips the movie on button 4 (the one that
  opens Skip?, `0xa605c0(id)`), and resumes it, with the side calls above, on any of the buttons `0x1c`, `0x19`, `0x38`,
  `5` or the mouse's (`0x7b3390(1, …)`). So during a mod pause a confirm-like press resumes the movie through the game's
  own code, and a Start press may skip it without asking. On a movie whose `+0x3c` is clear the step returns before any
  of this, so only the mod can resume it. Which pad buttons and keys those numbers are is `[NEEDS VERIFICATION]`.
- **The time.** `0x148c630` looks the movie up by id with `0x148c7a0`, as every by-id wrapper does, and jumps to the
  movie's slot 21 (`MovieSofdecWIN64::vf21`, `0x14a8170`), or returns 0.0 in `xmm0` for no movie. Slot 21 returns, for
  the movie's current frame record (index at `+0x728`, records of `0x108` bytes), a 64-bit count over a 64-bit unit as
  a float; that these are Mana's frame time and time unit, so the value is seconds of movie time, is our reading
  `[NEEDS VERIFICATION]`. Its one analysed caller, `0x876730` through the thunk `0xa5e910`, wraps it by a length, as a
  looping movie's time would be. Since it is the frame shown, it stops with the picture.
- **Neighbours.** The by-id wrappers map to slots: `0x148c550` slot 18 (the current frame's number),
  `0x148c9a0` slot 19 (`+0x130`, used with slot 18 for the closing fade), `0x148c730` slot 20.
- **The calls are safe to make for an unknown id.** `0x148c630` and `0x148d2d0` both test the lookup's result and
  return without touching the movie when it is null. Both live in `.ecode`; the pause's own work goes on in `.text1`,
  which nothing here reads (ADR 0010).

### Signatures

`MoviePlayingStep` is the step's first 62 bytes with the call and jump displacements wildcarded; `MovieTime` is the whole
wrapper with the lookup call's displacement wildcarded (its `A8` slot offset keeps it apart from the other wrappers).
One match each on disk (`tools/Metaphor.SignatureCheck/movie-player-probes.json`). Neither starts with `E9`, so neither
is a jump stub into `.text1`. Not yet checked in memory.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
2026-12-09, one `pwsh scripts/dev/ghidra.ps1 batch` file per step:

1. `decompile` of `0xa5ec90`, `0x92dc10`, `0xa62490`; `global 0x2f04a18`; `vtable TPL::movie::MovieSofdecWIN64`;
   `callers` of `0x148c7a0` and `0xa5ec90`.
2. `decompile` of each `MovieSofdecWIN64` slot from 5 to 30 not covered by the earlier finding; `disasm` of
   `0xa61160`, `0xa61230`, `0xa616b0` (the global's writes).
3. `disasm` of each caller of `0x148c7a0` to map wrapper to slot; `decompile 0x148c630`; `callers` of `0x148c630` and
   `0xa5e910`; `decompile` of `0x876730` and `0xa61750`.
4. `decompile` of `0x465c40` and `0xa5bcd0`; `Metaphor.SignatureCheck --bytes` at `0x2bbaa98` and `0x2bc70c8` (the
   type descriptors' names); `vtable` of `app::ui::UUIC_Common_MovieSubtitles` and `app::ui::UUIC_Common_LetterBox`;
   `decompile` of `0xf73f40` and `0xf04720`.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0xa5ec90 64` and
   `0x148c630 40`, then `--probes` with `movie-player-probes.json`: 5 of 5 matched exactly once.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

### By ear, what only the game can confirm

With `speech.movieCuePauses` and `speech.sceneDescriptions` on (a `pwsh scripts/dev/session.ps1 deploy` session turns
testing settings on), and a scene card for a movie (for example `data/scene-cards/e01_002_001/scene-card.json`,
`"kind": "movie"`, with a `cue` entry `"at": 20` and a short `brief`), play to that movie:

1. At about 20 s the picture and the sound stop, and the description is said. Listen for any voice or music going on.
2. Press Confirm (A or Enter), the taught way on (maintainer decision on #1018): the movie goes on from where it
   stopped, in step with its subtitles (with `speech.movieSubtitles` on, the next line is said when its voice plays,
   not before). Note whether a held A skips the next stretch by accident; if so, #1018 asks for a lockout of about
   0.5 s after the pause.
3. Again at another cue, press F3 (or R3) instead: the details key goes on too. Press Start at a cue once: note
   whether the movie skips at once or the Skip? question opens.
4. Leave one cue alone for a minute: the movie goes on by itself.
5. By eye, if someone can watch: whether the subtitle line stays on screen while paused.
6. The scene after the movie starts normally, and the Debug log shows one `movie pause id=… on=1` and one `on=0` per
   cue.
