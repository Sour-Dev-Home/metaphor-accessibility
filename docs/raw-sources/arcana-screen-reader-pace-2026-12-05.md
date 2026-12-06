# Arcana: a screen reader's pace, 0.06 s a character (NVDA through Prism)

- **Source:** three commits of <https://github.com/ChipsAhoiMcCoy/arcana>, read with
  `gh api repos/ChipsAhoiMcCoy/arcana/commits/<sha>` (message, files and the `src/ad.cpp` patch):
  - `14c2116af64c1b80e7c7295141eecee0fb2fa690` (2026-12-04T05:11:46Z);
  - `8b23dba5a480c28adba8af8a933bb46669bb2c1a` (2026-12-04T06:03:32Z);
  - `06271adac55ba8ac39e8cc0ff06cbeba042519ef` (2026-12-04T10:32:37Z).
- **Saved:** 2026-12-05, for #1699.
- **Licence:** zlib (see [the 0.9.0 note](arcana-0.9.0-release-2026-12-01.md)). The idea only is used; no code copied.
- **Game build:** none; this is another project's history, about Persona 3 Reload.

## What the commits say (short quotes)

- `14c2116af6`: "NVDA cannot report whether it is speaking through Prism, so a scene description box under Auto closed
  as soon as the description was handed over". It added its own NVDA controller client to wait for the end.
- `8b23dba5a4`: that client was removed again; the box "goes on after the time the game's Auto gives an unvoiced page
  of the same length (max(2 s, 0.125 s a character)".
- `06271adac5`: "It now waits max(2 s, 0.06 s a character)", since 0.125 s held a 141-character description "about twice
  as long as NVDA took to read it". In `src/ad.cpp`: `constexpr double kBoxAutoMinS = 2.0, kBoxAutoPerCharS = 0.06;`.

## How we use it

#1699 takes the 0.06 s a character as the estimate of how long NVDA takes to say a line, the cap on how long a waiting
line trusts NVDA's "speaking" (`src/Metaphor.Core/Announcements/SpeakingEstimate.cs`). Our NVDA does answer through
Prism (`NvdaController3`, [prism-is-speaking](prism-is-speaking-2026-11-29.md)), unlike Arcana's, but its end came late
or only on a press in the by-ear run of 2026-12-05. The 2 s floor is not used: it times a box's Auto, not a queue.
