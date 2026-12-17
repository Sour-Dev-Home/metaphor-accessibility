# A movie's file compiles just after its play, the game pauses every movie while its window is in the background, and a press on a mod-held movie skips it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [movie-hold-and-pause-static.md](movie-hold-and-pause-static.md) and
  [movie-cue-pause-static.md](movie-cue-pause-static.md)
- **Functions:** none

For #2160. In the by-ear session of 2026-12-17 the mod saw both described movies play and paused them at their cue
times; the movie lines were in the dev message log, not the report log, which is why the report showed none. Three
things went wrong around them: a movie's file (so its card) compiles about 10 ms after the movie's play, so the card
was said over the movie's start; the game paused every movie as its window lost the focus and resumed them all as it
got it back, which ended the mod's holds; and an A press while the mod held a movie skipped the movie.

## Evidence

All times are the message log's milliseconds since the mod loaded; ids are the movie manager's movie ids.

- **Play, then compile.** The opening movie: `movie play id=6` at 32864, its card chosen at 32874, its file's compile
  logged at 32942. The second movie: `movie play id=8` at 355986, card at 355996, compile at 356006. So the ready
  check (polled before the play, [movie-hold-and-pause-static.md](movie-hold-and-pause-static.md)) comes before the mod
  knows which scene plays; a hold there can't tell a described movie from any other.
- **Other movies step beside it.** Movies 1 and 2 (played at 23493) were still live at 40990, when the game paused ids
  1, 2 and 6 within 1 ms. So "the first movie seen after the card" is not reliably the described one; the play is.
- **The cue clock matched the card.** Movie 8's first cue is at 5.924 s; the mod paused it at 361942, 5.956 s after its
  play. Its second, at 9.934 s, came 4.032 s after the resume at 385403 (5.924 + 4.032 = 9.956). Its third, at
  18.074 s, came 8.130 s after the resume at 564394. So the movie manager's time by id is seconds of movie time, as
  [movie-cue-pause-static.md](movie-cue-pause-static.md) read it, for these three cues.
- **Focus.** Left Alt went down at 40916 (`held=a4`); at 40990 the game paused movies 1, 2 and 6; at 115405 it resumed all
  three, and the next keyboard and pad reads returned 0, then 1. At 391897 Alt again, with movie 8 held by the mod since
  389435; the hold outlived its one-minute limit until 564394, where movie 8 resumed in the same millisecond as reads
  returning 0. So the game's frames, and the playing step the limit is counted on, stop while the window is in the
  background, and getting the focus back resumes each movie through the movie manager's pause. That this is the game's
  focus handling rather than another path is our reading of the timing `[NEEDS VERIFICATION]`.
- **A press on a held movie skips it.** Movie 8 held by the mod at 572524; pad `0x4000` (A) at 577066; the movie
  pause UI's request at 577766 and the next scene's file at 577851, with no resume between. The same at the title:
  movie 6 held at 115454, A at 115601, the request at 116019, then the next movie's play. A while movie 8 played
  (387437) did nothing visible. This fits the static reading that the playing step, on a paused movie, reads the
  Skip? menu's answer ([movie-cue-pause-static.md](movie-cue-pause-static.md)): A is the menu's confirm
  (`SkipSceneQuestion`), and the menu isn't shown for a mod pause. Which of the step's buttons A is stays
  `[NEEDS VERIFICATION]`.

- **The boot movie is the title's.** In the message logs of 2026-11-29, 2026-12-01c, 2026-12-09 and 2026-12-17,
  `e01_001_001`'s file compiled before the first PRESS ANY BUTTON, and in 2026-11-29 and in 2026-11-29b (no new game) once more while
  the title sat idle, followed by `e00_001_002`. After NEW GAME the next event file was `e00_002_001` in all four, then
  `e01_002_001`; `e01_001_001` never compiled after a NEW GAME. Whether the story plays it later is
  `[NEEDS VERIFICATION]`. The mod describes its title showing once ever (#2160, `BootMovieOnce`).

## Steps

Installed build of main at `416221a8`, launched from Reloaded-II with dev mode on, on the game build above; scene
descriptions, description flags and movie cue pauses on; the 8 chapter 1 scene cards in the mod's `data/scene-cards`.
A new game from the title screen, through the opening movie and the second movie. The mod's `message-log.txt` and
`report-log.txt` from that sitting were read with `grep` for `movie`, `capture scene-card`, `compile` and `input`
lines between the times above. For the boot movie, the other sessions' `message-log.txt` and `transcript.txt` (the
mod's own logs) were searched for `event/e01_001_001.msg`, the other `event/` compiles, `NEW GAME` and
`PRESS ANY BUTTON`. The logs and recordings stay local (rule 4).
