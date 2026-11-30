# Adaptive matching to a game's music: hearing the mix and estimating its key (#1159)

- **Source:** Microsoft Learn's "Loopback Recording" page
  (`https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording`, `ms.date` 2025-04-16, git commit
  `e06be40e8e9981b365e8948dec485ae230436e97`); the arXiv abstract pages of two key-estimation papers (named below).
  Read with web search and page fetches; nothing downloaded or run, nobody contacted.
- **Saved:** 2026-11-30.
- **Game build:** none (the Windows API and published research; nothing here is pinned to a Metaphor: ReFantazio
  build).

Only the Learn page was read in full; the papers were read as abstracts, which give no accuracy figures.

## Sources read

1. **WASAPI loopback recording** (Microsoft Learn): "a client of WASAPI can capture the audio stream that is being
   played by a rendering endpoint device". It is for "capturing the system mix that is being played by the audio
   engine", and "WASAPI loopback by default contains the mix of all audio being played". Loopback works "only for a
   shared-mode stream". So a live listener hears the game's music mixed with its voices, sound effects, the screen
   reader and the mod's own cues, not the music alone. The page does not cover capturing one process's stream.
2. **End-to-end key estimation** (Korzeniowski and Widmer, EUSIPCO 2017, arXiv `1706.02921`, abstract only): the
   convolutional model "out-performs existing key estimation methods"; "a system tuned e.g. for pop music performs
   subpar on pieces of electronic music". No accuracy figure in the abstract.
3. **Genre-agnostic key classification** (Korzeniowski and Widmer, ISMIR 2018, arXiv `1808.05340`, abstract only): "a
   genre-independent model that performs better than models trained for specific music styles", tested "on three
   datasets comprising distinct genres". The abstract names no orchestral or choral set and gives no figure.
