---
status: accepted
---

# HRTF for the mod's own cues is our own C# convolution with the MIT KEMAR set, behind a setting

Accepted for [#834](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/834) with the maintainer's
2026-12-04 choices: no native library. Supersedes [ADR 0024](0024-hrtf-through-steam-audio-on-headphones.md).
Evidence and arithmetic: [HRTF in our own C#](../contributors/explanation/hrtf-in-our-own-csharp.md).

- **Dataset:** the MIT KEMAR **diffuse-field** set (44.1 kHz, 128 taps, 710 directions), so designed timbres keep their
  tone; free "provided the authors are cited", credited in `CREDITS.md` with its notice
  ([terms](../raw-sources/mit-kemar-diffuse-field-2026-12-04.md)).
- **Offline:** `tools/Metaphor.HrtfData` turns the pinned archive into minimum-phase filters plus an ITD, scaled so
  straight ahead matches the stereo pan's level, and writes `data/hrtf/`, built into `Metaphor.Core.dll`.
- **Runtime:** direct convolution with `Vector<float>` in `CueMixer`, on `CuePlayer`'s thread. Each 20 ms slot blends
  the four nearest directions' filters and ITDs, delays the later ear, and crossfades from the previous filter
  ([methods](../raw-sources/hrtf-convolution-and-interpolation-2026-12-03.md)).
- **Seam:** `HeldTone` carries bearing and elevation; the HRTF replaces `StereoStage`'s pan and head shadow. Output
  stays 16-bit stereo into ADR 0019's winmm stream.
- **Scope:** continuous field sounds first (beacon, sonar, sight zone, route ping); one-shot cues stay stereo.
- **Setting:** `field.hrtf`, testing and off by default, switches HRTF against today's panning live.

## Considered options

- **Steam Audio** (ADR 0024): a 53 MB native DLL with a load exception and an IPP licence check.
- **FFT block convolution:** fewer operations at 128 taps, but our own FFT and harder exact tests.
- **SADIE II's KEMAR** (Apache-2.0): far denser and larger.

## Consequences

A moving voice costs about 0.12 ms of HRTF per 20 ms slot. A generic head still swaps front and back sometimes, so the
stereo setting stays.
