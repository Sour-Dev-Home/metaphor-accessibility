# A line asked for while the one before it is still up is kept by the message window and shown on a second call

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`msg-window-show-line-2026-11-20.md`](../raw-sources/msg-window-show-line-2026-11-20.md) and
  [`event-first-box-hold-static.md`](event-first-box-hold-static.md)
- **Functions:**
  - MsgWindowShowLine | 0x9ed360 | .ecode | Dialogue | hooked | Shows a line, or keeps the request at `W+0x90` with `W+0x1f8` non-zero when the window must close first. | finding; src/Metaphor.Hooks/DialogueHooks.cs
  - unnamed, at 0x9ea030 | 0x9ea030 | .ecode | Dialogue | known only | Whether a message is free: nothing kept for it, and its line done. The mod reads the same fields, and doesn't call it. | finding
  - unnamed, at 0x9efb00 | 0x9efb00 | .ecode | Dialogue | known only | The shown line's per-frame update: starts its close when it is done, and calls for the kept request once it has closed. | finding

For [#1759](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1759): a line was spoken 1.9 and 3.4 s before
it showed. `W` is the message window global `0x2f04960`, `L` the line object at `W+0x60`.

Two reads tell an early request from a show as it arrives:

1. **Before the call, is the line before it still up?** `L` is non-null, `[L+0x48]` or `[L+0x78]` is non-zero, and
   `[L+0x68]` is negative. That is what `0x9ea030` calls not free. `[L+0x68]` goes to 3 when the line is done, then
   counts down to its close.
2. **After the call, did the window keep the request?** `[W+0x1f8]` is non-zero exactly when `0x9ed360` took the branch
   that copies the request to `W+0x90` instead of showing it.

Kept and the line before still up is the slow case: the request waits for a voice or the player's confirm. Kept with
that line already closing is the quick repeat of #740, about 0.1 s before the show.

The code says so; the values have not been read in the game `[NEEDS VERIFICATION]`. The dev log's `line-window` records
hold both reads for every line.

## Evidence

- **The branch.** At `0x9ed779` the function loads `[W+0x1f8]` after every test that may set it. Zero leads to the two
  stores to `W+0x60` and the show (`0x9ed9d0` or `0x9eddc0`); non-zero leads to the copy (`0x9e19c0`). No analysed code
  writes that field between there and the return.
- **What makes it keep one.** With `W+0x60` null it never sets the field. With a line held, it sets it when the box type
  (`W+0x560`) changes, when the speaker differs (`[L+0x3c]`, or the names compared when that is 0 or `0xffff`), or when
  the new line's own message isn't free.
- **What ends the wait.** `0x9efb00` closes a done line (`[L+0x68]` below 1), nulls `W+0x60`, and calls the jump
  `0x9eb5e0` when `W+0x1f8` is non-zero. The jump's target is protected code and wasn't read, but the logs show the
  same hash reaching `0x9ed360` again at that point.
- **Why the first read comes before the call.** The call itself sets `[L+0x68]` to -1 on the new line's object, which is
  the held line's own when both are in one message file.
- **The logs agree.** Every line shown in three sessions (2026-12-08 run 2, and both runs of 2026-12-15), 625 calls, by
  whether the window held a line (`msgwindow current`) at the call:

  | First call | Shown again (a pair) | Not shown again |
  |---|---|---|
  | window empty | 0 | 266 |
  | line held, another speaker, kind 0 | 89 | 0 |
  | line held, same speaker, kind 0 | 15 | 147 |
  | line held, kind 1 or 3 | 0 | 4 |

  101 of the 104 pairs are 90 to 180 ms apart. The other three are 1892, 1892 and 3427 ms. The first two are the same
  tutorial line in each 2026-12-15 run, asked for 11 ms after the confirm on a choice. The third was asked for 64 s
  after any confirm, and shown 120 ms after the next one.
- **Not explained.** The four kind 1 and 3 calls should have been kept by the box type test, and no second call came.
  The window read is once a frame, so it may have been stale `[NEEDS VERIFICATION]`. The mod waits only for kind 0.

## Steps

1. Ghidra 12.2 with Temurin JDK 25.0.5.8, 2026-12-16, `pwsh scripts/dev/ghidra.ps1 batch` with `decompile` of `0x9ed360`,
   `0x9e19c0`, `0x9ef6c0`, `0x9efb00`, `0x9ea030`; `disasm` of `0x9ed360`, `0x9ea030`, `0x9eb5e0`; `offset 0x1f8`;
   `callers` of `0x9ea030`, `0x9ed360`, `0x9eb5e0`.
2. In each session's message log, take the `request via=MsgWindowShowLine` records with the last `msgwindow current`
   before each. Two calls in a row with one hash, under 6 s apart, are a pair. A line's speaker is the `#SPEAKER_ID` and
   name of the compiled message whose label's MD5 is the hash.
