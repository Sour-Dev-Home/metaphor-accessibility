# A left click resumes a mod-held movie, and a movie's time reads about a second ahead of its picture at its start

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [movie-cue-pause-static.md](movie-cue-pause-static.md) and
  [movie-start-order-and-focus-pause-session.md](movie-start-order-and-focus-pause-session.md)
- **Functions:** none

For #2160. In the by-ear session of 2026-12-18 the report log showed the game resuming a movie the mod held at 0 s,
and the mod holding it again at 1.10 s. The resume came one millisecond after a left mouse button press on the game's
window, which the mod passed on; the movie's picture did not move on, since its time read 1.10 s from 86 ms after its
play.

## Evidence

All times are the mod's milliseconds since it loaded; id 8 is the movie manager's id of the session's second movie.

- **The click.** The F8 recording's window messages: pointer moves over the window (`WM_NCHITTEST`, `WM_SETCURSOR`,
  `WM_MOUSEMOVE`) from 216224, a screen reader's `WM_GETOBJECT` and `WM_GETTEXT` among them, then `WM_LBUTTONDOWN`
  (`0x201`) at 216305. At 216306 the game called the movie manager's pause with id 8 and 0, and at 216307 the Skip?
  component got a request with no value; `WM_LBUTTONUP` came at 216410. No pad button, key, focus change or other
  movie's pause is in the recording or the message log between the hold at 212811 and 216305. This fits the static
  reading that the playing step resumes a paused movie on the mouse's button
  ([movie-cue-pause-static.md](movie-cue-pause-static.md)); that the step reads the button from these window messages
  is `[NEEDS VERIFICATION]`: keeping the press from the game while a movie is held (#2160) settles it by ear.
- **The time ran ahead, the picture didn't.** The recorded frames of id 8 read 0.00 s at 212810, the mod's pause went
  in at 212811, and the time then rose one step a frame to 1.10 s at 212896, where it stayed through the game's resume
  (216306) and the mod's re-hold (216311). After the key resume at 217430 it stayed at 1.10 s until about 218500, then
  rose with the clock; the next cue, at 5.92 s, was held at 223341, 5.91 s after the key resume. So at the key resume
  the picture was still at the start, and the 1.10 s was not movie that ran. That the time read is a decoded frame
  ahead of the one shown, at a movie's start, is our reading `[NEEDS VERIFICATION]`.

## Steps

Installed build of main at `2942bb07`, launched from Reloaded-II with dev mode on and `opt-in-recording.txt`, on the
game build above; scene descriptions and movie cue pauses on. A new game from the title to the second movie. Read
`report-log.txt` and `message-log.txt` from that sitting with `grep` for `movie`, `ui-request` and `input` lines between
212700 and 224000, and cut `recording-mark-3.mrec` to JSON lines with `tools/Metaphor.Replay cut`, then read its
`WindowMessage`, `Port.MovieCuePause.Frame` and `Port.MoviePauseCalls.Paused` entries over the same times. The logs and
recordings stay local (rule 4).
