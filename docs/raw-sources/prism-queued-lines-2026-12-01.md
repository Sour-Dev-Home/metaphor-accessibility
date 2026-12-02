# Queued lines: which speech backends keep them, and which replace them (#1327)

- **Source:** two upstream repositories, read at pinned commits:
  - <https://github.com/ethindp/prism> (MPL-2.0), tag `v0.18.3` = commit `94329ebeccbaee7f70b3494a290c9dfaac0184ee`
    (the tag pinned in `src/Metaphor.Hooks/prism.json`): `source/backends/{nvda,onecore,sapi}.cpp`.
  - <https://github.com/nvaccess/nvda> (GPL-2.0), tag `release-2026.3.1` = commit
    `08788e99cd9db570966063b549d2cd1f7496493a`: `source/NVDAHelper/__init__.py`, `source/speech/speech.py`,
    `source/speech/priorities.py`.
  - Read with `gh api -H "Accept: application/vnd.github.raw" "repos/<owner>/<repo>/contents/<path>?ref=<commit or tag>"`.
- **Licence:** MPL-2.0 and GPL-2.0; short excerpts only.
- **Saved:** 2026-12-01
- **Game build:** none (this note is about third-party code). The by-ear evidence is from game build 548ddc95…
  (Steam 18330018), session 2026-12-01d, whose report log shows `speech: OneCore` from 1571832 ms on, before both
  bursts in #1327 (4024273 ms and 4262143 ms).
- Read only; nothing was built or run.

## OneCore: each line replaces the one playing

`onecore.cpp` lines 245-261, `speak` (and `output`, lines 324-326, calls `speak`):

```cpp
if (interrupt)
  if (const auto res = stop(); !res)
    return res;
...
player.Source(source);
player.Play();
current_state = MediaPlaybackState::Playing;
```

One `MediaPlayer`, one source. A line without `interrupt` still sets a new source on the same player, so whatever was
playing stops and only the newest line is heard. `is_speaking` (lines 328-334) is `current_state == Playing`, set at
once by `speak` and afterwards by the player's `PlaybackStateChanged` handler (lines 225-229,
`current_state = session.PlaybackState()`). Whether the player reports `Paused` at the end of a line, and whether a
transient `Opening` state can land after `speak`'s `Playing`, is Windows behaviour not in these files
`[NEEDS VERIFICATION]`.

## NVDA: lines queue

- Prism `nvda.cpp` lines 178-197: `speak` calls `nvdaController_cancelSpeech` only with `interrupt`, then
  `nvdaController_speakText`. `output` (lines 216-222) is `speak`, then `nvdaController_brailleMessage`.
- NVDA `source/NVDAHelper/__init__.py` lines 80-87: `nvdaController_speakText` queues
  `speech.speakText(text)` on the event queue; lines 186-193: `nvdaController_cancelSpeech` queues `speech.cancelSpeech`
  on the same queue, so a cancel and the lines after it run in the order sent. Lines 197-206: `brailleMessage` queues
  `braille.handler.message`, no speech.
- NVDA `source/speech/speech.py` lines 1019-1024 and 1123-1133: `speakText` defaults to `Spri.NORMAL`; `speak` cancels
  only when speech is paused (lines 1147-1148). `source/speech/priorities.py`: `NORMAL = 0`, the queued priority.

## SAPI: lines queue

`sapi.cpp` line 586: `speak` uses `SPF_ASYNC`; lines 597-601: with `interrupt` it first speaks nothing with
`SPF_PURGEBEFORESPEAK`, then the text. Without it, SAPI's own queue keeps earlier lines.
