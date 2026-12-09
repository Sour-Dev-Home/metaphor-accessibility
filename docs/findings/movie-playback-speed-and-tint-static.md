# Anime movies can't be slowed mid-play by the CRI Mana player the game ships; pause is the way to fit a long description

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** [cri-sofdec-playback-speed-and-player-api-2026-12-08.md](../raw-sources/cri-sofdec-playback-speed-and-player-api-2026-12-08.md),
  [extended-audio-description-guidance-2026-12-08.md](../raw-sources/extended-audio-description-guidance-2026-12-08.md),
  [ryo-framework-mana-setfile-2026-12-08.md](../raw-sources/ryo-framework-mana-setfile-2026-12-08.md); builds on
  [movie-hold-and-pause-static.md](movie-hold-and-pause-static.md)
- **Functions:**
  - criManaPlayer_SetFile | 0x1414ba670 | .ecode | Menus | known only | CRI Mana's set-file on a player handle, the one Mana call Ryo Framework hooks in this game | docs/raw-sources/ryo-framework-mana-setfile-2026-12-08.md
  - unnamed, at 0x1414b9d60 | 0x1414b9d60 | .ecode | Menus | known only | CRI Mana's audio time-stretch setter: refuses with E2021111605 unless the player's +0x250 is 1, else passes the value to the sound objects at +0x70, +0xa0, +0xd0 | finding
  - unnamed, at 0x1414d78e0 | 0x1414d78e0 | .ecode | Menus | known only | Holds the time-stretch range error (0.5 to 2.0, E2023021702); called by CriManaSoundAtomEx slots 0 and 16 | finding
  - CriManaSoundAtomEx::vf16 | 0x1414d8fc0 | .ecode | Menus | known only | Holds the "call criManaPlayer_SetSpeed before starting playback" time-stretch error (E2023021703) | finding

For #822, #1018 and #1547. The anime cutscenes are CRI Sofdec `.usm` movies played by CRI Mana/PCx64 2.24.45, each
with its own audio tracks (music, effects, Japanese and English voice). The vendor's manual says a movie with sound
can't change speed once it is playing, and with pitch-kept time stretch only between 0.5x and 2.0x, set before it
starts. So slowing a movie only while a description is read, then returning to normal, isn't something this player
offers. Pausing is: the game's own Skip? menu already pauses a movie by id, and the mod's start hold passed by ear.
The ranked options are at the end.

## Evidence

### What plays the movies

- **Middleware and versions.** The executable's strings name `CRI Mana/PCx64 Ver.2.24.45 Build:Sep  6 2023
  20:04:40`, `CRI Atom/PCx64 Ver.2.26.354`, `CRI AtomEx/PCx64 Ver.2.26.24`, `CRI ADX Decoder/PCx64 Ver.1.00.08` and
  `CRI File System/PCx64 Ver.2.85.1` (the last matching the
  [tools survey](../raw-sources/modding-tools-survey-2026-11-13.md#cri-filesystem-v2-hook-crifsv2hook)). The game's
  side is `TPL::movie::MovieSofdecWIN64` and `TPL::movie::Manager` (RTTI), from
  `GenericLibrary\Movie\renderer\sofdec\movieSofdecSystem.cpp` (a source path string), holding a Mana player handle at
  `+0xf8` ([movie-hold-and-pause-static.md](movie-hold-and-pause-static.md)).
- **The files.** `base.cpk` holds 40 movies in `COMMON/movie/event/` (4.93 GB), beside wipes, title and archetype
  movies. Four were read:

  | Movie | Video (`@SFV`) | Audio (`@SFA`) | Subtitle stream (`@SBT`) |
  |---|---|---|---|
  | `e01_002_001.usm` | 1920x1080, 30 fps (`framerate_n` 30000 / `framerate_d` 1000), 5008 frames, `mpeg_codec` 1 | 4 tracks, each 2 channels, 48 kHz, `audio_codec` 4: channel 0 `_bgm`, 1 `_se`, 2 `_ja`, 3 `_en` (the `CRID` table's source file names) | 1 stream, 52 entries |
  | `e01_001_001.usm` | 4635 frames | 4 tracks | 48 entries |
  | `e00_001_002.usm` | 4363 frames | 4 tracks | 30 entries |
  | `e08_021_949.usm` | 150 frames | none | none |

  Which codecs `mpeg_codec` 1 and `audio_codec` 4 name is `[NEEDS VERIFICATION]` (no saved source maps the numbers).
  The other 36 movies weren't read; whether all story movies carry the four tracks is `[NEEDS VERIFICATION]`.
- **Subtitles ride the movie's clock.** Each `@SBT` entry holds a language number, a time base (30000), a start and a
  duration, and a short text of digits only: an index, not a line. Read with that, the game's subtitle layout
  (`AnimeMovieSubtitleMessageLayout`, [anime-movie-subtitles-skip-dialogue-hooks.md](anime-movie-subtitles-skip-dialogue-hooks.md))
  likely shows line N of the movie's `.msg` when the player's subtitle stream reaches it. So a pause or a slowdown of the
  player should carry the subtitles with it; that the game reads them from Mana and not from its own timer is
  `[NEEDS VERIFICATION]`.

### Speed

- **What the vendor says** ([manual](../raw-sources/cri-sofdec-playback-speed-and-player-api-2026-12-08.md)):
  `criManaPlayer_SetSpeed` takes a rational speed and is called before the player reaches `WAIT_PREP`; a movie with
  sound can't change speed during playback; time stretch keeps the pitch only for a player created with
  `use_atomex_player`, and only between 0.5x and 2.0x; without time stretch the pitch follows the speed. The manual
  pages carry no Mana version, so that these rules hold for 2.24.45 is `[NEEDS VERIFICATION]`.
- **The game's copy says the same.** The executable holds Mana's own errors for each rule: `E2021111102:Cannot set
  speed when audio time stretch is not set to mana player. Call criManaPlayer_SetSpeed() before starting playback.`,
  `E2023021702:Time stretch speed is out of the supported range. Set stretch speed within the range of 0.5-2.0.`,
  `E2023021703:... Call criManaPlayer_SetSpeed() for mana player created with use_atomex_player flag before starting
  playback.`, `E2021111605:Cannot set audio time stretch to mana player not created with use_atomex_player.` and
  `E2023021700:Time stretch does not suppport over 6 channels.` The function holding `E2021111605` (`0x14b9d60`) checks
  the player's `+0x250` for 1 before it passes a value on to three sound objects at `+0x70`, `+0xa0` and `+0xd0`. That
  `+0x250 == 1` means "created with `use_atomex_player`", and that the three objects are the main, sub and extra
  tracks, is our reading `[NEEDS VERIFICATION]`. No analysed code references `E2021111102`, so `criManaPlayer_SetSpeed`
  itself isn't located `[NEEDS VERIFICATION]`.
- **Whether the game makes its players with `use_atomex_player`** is unknown `[NEEDS VERIFICATION]`. Without it, even a
  whole-movie slowdown set before the start would lower the pitch of the voices and music.
- **The timers.** The manual lets an app drive the frame clock itself (`TIMER_USER`, `TIMER_MANUAL`), but with audio
  the default sync is to the main audio track, so running the frames slower than the audio would desync them. Nothing
  here shows the game switching timers mid-play; doing it from the mod would be calling Mana's own functions, which
  live in `.ecode` beside code that does its work in `.text1` (the pause's case,
  [movie-hold-and-pause-static.md](movie-hold-and-pause-static.md)). Not pursued.

### Audio

- The movie's sound is in the `.usm` itself, four separate stereo tracks, not a separate ADX2 cue. Three sound objects
  on the player fit three tracks played at once (music, effects, one voice language) `[NEEDS VERIFICATION]`.
- So slowing without time stretch drops the pitch of every track; slowing with it is limited to 0.5x and set before the
  start. Muting doesn't help: the speed rule is about a movie that has sound, and a muted track still has it.
- Ducking is possible in principle: `criManaPlayer_SetVolume` sets the main track's volume, and with `use_atomex_player`
  `criManaPlayer_GetAtomExPlayerByTrackId` reaches each track. Speaking over a playing movie goes against
  [ADR 0031](../adr/0031-in-engine-scene-descriptions-play-on-a-key-never-over-voice.md) for voiced lines, so it would
  fit only short cues in gaps (#1018). Not located in the game `[NEEDS VERIFICATION]`.

### Pause

- The game pauses a movie by id through `MoviePause` (`0x148d2d0`, slot 10 of `MovieSofdecWIN64`), with two side calls
  (`0x92dc10` and slot 10 of the object at `0x2f04a18`) whose effect is unknown
  ([movie-hold-and-pause-static.md](movie-hold-and-pause-static.md)). The mod already hooks it as a listener.
- The start hold (answering no from `MovieIsReady`) passed by ear on 2026-12-04 (#1547's body).
- Whether a pause stops the movie's audio is `[NEEDS VERIFICATION]`: the manual's pause entry doesn't say, and the Skip?
  menu's by-ear runs log the pause, not what was heard.

### Tint

- How the frame reaches the screen isn't traced. The candidates from RTTI: `TPL::movie::MovieRenderer` and
  `MovieRendererSystem` (a source path `GenericLibrary\Movie\renderer\movieRendererSystem.cpp`), and
  `app::ui::UI_MoviePlayer`, a UI part. If the anime movie is a UI part, the UI's own colour on that part, or a
  full-screen UI layer above it, would darken it; which path draws it is `[NEEDS VERIFICATION]`.
- The mod draws nothing today: no overlay, render or swap-chain code in `src/`
  (`grep -rliw "overlay\|tint\|D3D12\|swapchain" src --include=*.cs` finds none). Its output is speech and sound.
- Whether the Skip? menu (`MoviePauseLayout`) already dims the movie behind it, which would be a ready-made tint, is
  `[NEEDS VERIFICATION]` by eye.
- A tint helps a sighted co-viewer or a low-vision player see that the movie is waiting for a description; a blind
  player doesn't need it. A frozen frame already says "paused".

### Prior art

- **Guidelines.** WCAG 2.2's Understanding doc for 1.2.7 gets extended description "by periodically freezing the
  synchronized media presentation", then resuming; it never mentions slowing. The ACB's game guide allows variable
  timing between lines "only if it does not break the narrative flow", and wants untimed descriptions the player can
  pause, skip and replay ([saved](../raw-sources/extended-audio-description-guidance-2026-12-08.md)).
- **Mods.** Unseen Desire (P5R) times its movie descriptions to the movie's frame clock or the game's own lines and says
  "Cutscene paused" on a player's pause ([0.1.7](../raw-sources/unseen-desire-0.1.7-2026-11-17.md),
  [0.1.9](../raw-sources/unseen-desire-0.1.9-2026-11-28.md)); no slowdown is listed. Arcana holds a Synthesis
  before it plays while a description is read ([0.10.0](../raw-sources/arcana-0.10.0-release-2026-12-04.md)). Ryo
  Framework hooks Mana's set-file in this game, for movie replacement only
  ([saved](../raw-sources/ryo-framework-mana-setfile-2026-12-08.md)). A web search on 2026-12-08 found no mod that slows
  a game's movies for description.

### Options, ranked

1. **Pause at a cue, then resume (tint optional).** Call `MoviePause(id, 1)` at a description's cue on the game thread
   and `MoviePause(id, 0)` when it ends or on a key, the way the Skip? menu does. Matches WCAG 1.2.7. Needs: what the two
   side calls do (does the sound pause without them?), a by-ear check that audio and subtitles stop and resume in sync,
   and a ruling on calling a game function from a hook (coding standards rule 10 lists no type for it yet). Tint is an
   add-on once the draw path is known.
2. **Pause only, at the existing points.** The start hold and the recap after the movie already cover a scene card
   ([ADR 0027](../adr/0027-cutscene-descriptions-mapped-by-dialogue-anchors.md)). Mid-movie descriptions stay in the
   gaps. No new hook.
3. **Slow plus tint.** Not possible mid-movie for these movies with the documented API: sound blocks a speed change
   during play. A whole-movie slowdown from the start (at `criManaPlayer_SetFile` or the ready check) is possible on
   paper, at 0.5x at most with pitch kept and only if the game sets `use_atomex_player`; it would stretch every line,
   not just the described moments. Not recommended.

**Risks for any of them:** the side calls not made (sound runs on under a frozen picture); subtitles kept on the game's
own timer rather than the player's; the event waiting for the movie timing out (the start hold suggests it waits, but a
mid-movie pause is untested); a crash from calling Mana on the wrong thread or in the wrong player state; and the build
check, since every address here is for build 548ddc95 only.

## Steps

On the build above, 2026-12-08:

1. Executable strings: `grep -a -o -E` over the executable for `CRI (Mana|Atom|ADX|FS)`, `Sofdec`, `speed`,
   `time stretch`, `subtitle`, and the RTTI names `.?AV...@movie@TPL@@` and `...Movie...@ui@app@@`.
2. Archive: `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk movie`, then `extract` of
   `COMMON/movie/event/e08_021_949.usm`, `e00_001_002.usm`, `e01_001_001.usm` and `e01_002_001.usm` into
   `extracted/movie-speed`.
3. A throwaway Python script (not kept) walked each `.usm`'s chunks (4-byte signature, big-endian size, channel at
   `+0x0c`, type at `+0x0f`), counted them per stream, read the `CRID`, `@SFV` and `@SFA` header `@UTF` tables, and
   printed each `@SBT` entry's first five little-endian words and its text's shape (digits and letters masked); no
   subtitle text was printed.
4. Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build`, `batch` files:
   `global` of the error strings' addresses (`0x2368ba0` E2021111102, `0x236cab0` E2023021703, `0x236c920`
   E2023021702, `0x2368c40` E2021111605, `0x236c560` E2021111601, `0x2368a48` E2010070200M, mapped from file offsets
   through the PE section table); `decompile 0x14b9d60`; `callers` of `0x14b9d60`, `0x14d78e0` and `0x14d8fc0`;
   `vtable` of `CriManaSoundAtomEx` and `CriManaSoundAtomVoice`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

### What would settle the rest

- **Static:** find the `CriManaPlayerConfig` the game fills before `criManaPlayer_CreateWithConfig` (its
  `use_atomex_player`); decompile `0x92dc10` and slot 10 of the object at `0x2f04a18`; trace who draws the movie
  texture (`UI_MoviePlayer`'s and `MovieRenderer`'s vtables).
- **Debug probe:** at `movie play`, log the handle's `+0x250` (the time-stretch mode byte above) through
  `ModuleMemoryReader`; a DevOnly opt-in that calls `MoviePause(id, 1)` 10 s into a movie and `0` 5 s later.
- **By ear:** with that probe, does the sound stop with the picture, do the subtitles (spoken by the movie-subtitles
  setting) wait and stay in step, and does the scene go on normally after. By eye: does the Skip? menu dim the movie.
