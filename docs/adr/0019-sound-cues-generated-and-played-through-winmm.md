---
status: accepted
---

# Sound cues and navigation sounds are synthesized, summed in software and played through one winmm stream

Proposed in #636, #637 (2026-11-21); amended for #928 (2026-11-24).

`Metaphor.Core` builds one-shot cues as sine notes (`CueWave`, 16-bit PCM, 5 ms raised-cosine fades, equal-power
panning) and streams held tones and loops (`HeldTone`). `tools/Metaphor.NavSounds` generates the field kit's shipped
`.wav` sets in `data/sounds/` (GPL-3.0, like the code), each with its own gain in the generator; `CueSample` loads them
at full scale without peak normalisation.

`CueMixer` sums active one-shot voices and `ToneChannel` voices in software into one `IWaveDevice` stream (four 20 ms
buffers, 80 ms queued), opened on System32's `winmm.dll` (`WaveOutDevice`). Pitch keeps its phase, and gain, pan,
low-pass muffle and head-shadow delay glide across each buffer without clicks. `CuePlayer` runs the mixer on its own
thread; `Play`, `Hold` and `Silence` only queue, dropping cues past the backlog or voice cap so the game never waits.
Sources: [winmm waveOut](../raw-sources/winmm-waveout-2026-11-21.md).

`WaveOutHandle` pins its headers and buffers from open to close, reuses a slot only after `waveOutUnprepareHeader`, and
keeps its pins if a reset leaves a slot queued (architecture rule 10).

## Considered options

- **One waveOut handle per channel** (#637): simple, until continuous multi-voice sonar grew the channel set (#928).
- **PlaySound** (#636): one sound at a time, mono.
- **WASAPI, XAudio2 or NAudio:** COM or an extra dependency where six `winmm` calls suffice.

## Consequences

One `waveOut` handle mixes every mod voice alongside speech. Initial waveOut approach from BlindGuyNW's FF6ScreenReader
(`CREDITS.md`, unlicensed, not read).
