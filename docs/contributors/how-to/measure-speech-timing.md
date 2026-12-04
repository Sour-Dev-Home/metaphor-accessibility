# Measure speech timing

The speech timing report shows, per context (battle, dialogue, field, menu, other), how much the mod says, how long
lines wait, how far speech runs behind the player and what is cut (#1462). It reads the `speech-timing.txt` log the mod
writes in every build, and writes a short Markdown page.

## Get the logs

After a session, quit the game and copy the log from the mod's folder,
`%LOCALAPPDATA%\Programs\Reloaded-II\Mods\metaphor.accessibility\`:

- `speech-timing.txt`, this run's log;
- `speech-timing.previous.txt`, the run before it, if you started the game twice.

Copy them into a git-ignored folder such as `captures/`, under a name per session (`speech-timing-2026-12-04.txt`), and
never commit them.

## Run it

From the repository root, with one or more logs:

```sh
dotnet run --project tools/Metaphor.SpeechTimingReport -c Release -v q -- captures/speech-timing-2026-12-04.txt --out captures/speech-timing-report.md
```

- `--out <file>` writes the report there; without it, the report prints.
- `--ms-per-char <n>` sets the speaking rate. Leave it out: the tool measures the rate from lines the backend saw start
  and end alone, and falls back to #1326's estimate of 65 ms per character when fewer than 5 such lines exist.

The report has three sections:

- **Per context:** lines, lines per minute, the queue wait (median and 90th percentile), the longest backlog, the share
  of lines heard in full, and the lines and words cut or dropped.
- **Speech behind the player:** at each press, how much speech was still to come.
- **Lines most often cut, dropped or repeated,** five per context. A dialogue line shows as `(a dialogue line)`, so
  the game's script stays out of the report.

## Read it

`est` marks an estimate. The speech library, Prism v0.18.3, reports only whether a backend is speaking, and only for
some backends; it reports no start, word position or progress
([saved source](../../raw-sources/prism-speech-progress-2026-12-03.md)). So:

- **Exact:** when a line arrived, how many lines were ahead of it, when it was handed to the backend with none ahead,
  what the speech policy dropped and why, and the presses.
- **Exact where the backend can tell** (SAPI, OneCore, ZoomText, NVDA with `NvdaController3`): that speech had ended.
  A line cut alone, with the backend seen speaking within two polls (100 ms) of the cut, counts as an exact cut.
- **Estimated from the speaking rate:** when a line queued behind others started, which of several lines a cut ended,
  whether a line on a backend that can't tell (JAWS, older NVDA) was heard in full, the backlog, and every count of
  words lost in a cut.

The log's events are listed in `SpeechTiming` (`src/Metaphor.Core/Announcements/SpeechTiming.cs`). A cutscene isn't
told apart from dialogue: nothing the speech layer reads marks one.

The report quotes up to 80 characters of each top line, with typed names as `<name>`. Read it before you attach it to an
issue.
