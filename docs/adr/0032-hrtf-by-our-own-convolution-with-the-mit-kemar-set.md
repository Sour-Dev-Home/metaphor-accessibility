---
status: proposed
---

# HRTF for the mod's own cues is our own C# convolution with the MIT KEMAR set, behind a setting

Proposed for [#834](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/834) after the maintainer's
2026-12-03 decision: no native library. Supersedes [ADR 0024](0024-hrtf-through-steam-audio-on-headphones.md) if
accepted. Evidence and arithmetic: [HRTF in our own C#](../contributors/explanation/hrtf-in-our-own-csharp.md).

- **Dataset:** the MIT KEMAR compact set (44.1 kHz, 128 taps, 710 directions), free "provided the authors are cited":
  credited in `CREDITS.md` with its notice ([source](../raw-sources/hrtf-dataset-licences-2026-12-03.md)).
- **Offline:** a generator in `tools/` turns each response into minimum-phase filters plus an ITD and writes the
  shipped data file, as NavSounds does for sounds (ADR 0030).
- **Runtime:** direct convolution with `Vector<float>` in `CueMixer`, on `CuePlayer`'s thread. Each 20 ms slot blends
  the four nearest directions' filters and ITDs, delays by the ITD, and crossfades from the previous filter
  ([methods](../raw-sources/hrtf-convolution-and-interpolation-2026-12-03.md)).
- **Seam:** `HeldTone` carries bearing and elevation; an HRTF stage replaces `StereoStage`'s pan and head shadow.
  Output stays 16-bit stereo into ADR 0019's winmm stream.
- **Setting:** a `field` setting, testing and off by default, switches HRTF against today's panning live.

## Considered options

- **Steam Audio** (ADR 0024): a 53 MB native DLL with a load exception and an IPP licence check.
- **FFT block convolution:** about 5× fewer operations at 128 taps, but our own FFT and harder exact tests.
- **SADIE II's KEMAR** (Apache-2.0): far denser and larger.

## Consequences

About 11.3 million multiply-adds a second per steady cue, double while it moves; a few percent of a core at worst with
SIMD (to be benchmarked). One-shot cues stay stereo for now. A generic head still swaps front and back sometimes, so
the stereo setting stays.
