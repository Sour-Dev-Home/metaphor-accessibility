# HRTF in our own C#: dataset, method, cost and where it plugs in

On 2026-12-03 the maintainer dropped Steam Audio for #834: no native library, no exception. The mod's own cues are to be
convolved in C# with a public HRTF dataset, interpolated between directions, behind a setting that switches between
HRTF and today's stereo panning so both can be compared by ear. This page answers the four questions that decision left
open and backs [ADR 0032](../../adr/0032-hrtf-by-our-own-convolution-with-the-mit-kemar-set.md) (accepted 2026-12-04). Sources:
[datasets and licences](../../raw-sources/hrtf-dataset-licences-2026-12-03.md) and
[convolution and interpolation](../../raw-sources/hrtf-convolution-and-interpolation-2026-12-03.md). The limits in
[height and front/back](elevation-and-front-back-cues.md) still hold: headphones only, some front/back swaps, weak
height, so the stereo setting stays.

## 1. The dataset

| Dataset | Licence, as its source states it | Ship in a GPL-3.0 project? | Rate | Filter length | Directions |
|---|---|---|---|---|---|
| **MIT KEMAR** (MIT Media Lab, 1994) | "provided free with no restrictions on use, provided the authors are cited" | **Yes**, with the citation | 44.1 kHz | 128 (compact), 512 (full) | 710, elevation -40° to +90° |
| SADIE II (York) | Apache-2.0, dataset must be referenced | Yes, with its notice and the citation | 44.1, 48, 96 kHz | not stated | 8,802 for the KEMAR and KU100 heads |
| CIPIC (U.C. Davis) | "public-domain"; use "for any purpose", keeping the copyright notice | Yes, with the notice | 44.1 kHz | 200 | 1,250 (25 × 50) |
| ARI (Austrian Academy of Sciences) | CC BY-SA 4.0 per SONICOM; an older page said 3.0 `[NEEDS VERIFICATION]` | 4.0 only, one way into GPL-3.0; 3.0 no | not read | not read | not read |
| LISTEN (IRCAM) | "public and available for any use", per Debian's copy; SONICOM says CC BY 4.0 | Likely, but IRCAM's own terms weren't readable | not read | not read | not read |

**Recommended: MIT KEMAR, compact set.** It's the smallest usable set, its rate is `CueWave.SampleRate` (44,100), so
nothing is resampled, and its terms ask only for a citation. 710 directions × 2 ears × 128 taps as 32-bit floats is about
710 KB, or half that kept mirrored as the compact set already is (its right ear is the left ear at the mirrored
azimuth). The compact set's responses still carry their onset delay, so a generator step makes them minimum phase and
extracts each direction's ITD (method 2). SADIE II's KEMAR is the fallback: same head, Apache-2.0, far denser, but its
filter length wasn't stated and it is many times larger.

## 2. The method

**Direct convolution, not FFT blocks.** Smith puts the FFT's break-even at 64 to 128 taps on a CPU; at 128 taps we sit
on it. Direct convolution adds no latency, needs no FFT code of our own (.NET has none built in), and gives exact,
testable output. `System.Numerics.Vector<float>` covers the inner loop. Revisit only if a benchmark says the budget below
is wrong.

**Minimum phase plus ITD, interpolated, then a short crossfade.** HRTFs are near minimum phase, so each direction splits
into two zero-delay filters plus one interaural delay (Cheng and Wakefield, after Kulkarni et al. 1995). Minimum-phase
filters line up in time, so a weighted sum of neighbours doesn't comb-filter the way summing raw responses with
different onsets does. Per 20 ms mixer slot:

1. Find the four nearest measured directions: the two nearest azimuths on each of the two nearest elevation rings of
   the KEMAR grid, the same four-point bilinear scheme as Steam Audio's
   ([saved](../../raw-sources/elevation-cues-advice-check-2026-11-24.md)).
2. Blend their minimum-phase filters and their ITDs with the same weights.
3. Apply the ITD with the fractional delay line `StereoStage` already keeps for the head-shadow delay, gliding as it
   does now.
4. If the filter changed, render the slot with both the old and the new filter and crossfade across it. Chromium's
   Web Audio panner does the same with a 2,048-frame fade and only runs two filter sets while fading; ours fades over
   one 882-frame slot, and whether that is smooth enough is a by-ear question.

The minimum-phase filters (real-cepstrum windowing) and ITDs are computed once, offline, by a generator in `tools/`,
which writes a small data file the mod loads. No HRTF maths runs at startup beyond reading it.

## 3. The CPU cost

Per active cue, at 44,100 frames a second, 128 taps, 2 ears:

- steady: 44,100 × 128 × 2 = **11,289,600 multiply-adds a second**, or 225,792 per 20 ms slot;
- while its direction changes (two filters, crossfaded): 22,579,200 a second;
- filter blending: 4 × 128 × 2 = 1,024 multiply-adds per slot, negligible.

The mixer has 14 voices (`CueMixer.CueChannels` 2 plus 12 `ToneChannel` values). The worst case, all 14 moving at once,
is 14 × 22,579,200 ≈ 316 million multiply-adds a second. At an assumed 1 ns per scalar multiply-add that is about 32% of
one core; with 8-wide `Vector<float>` on AVX2, about 4%. A typical field scene (three sonar voices, guidance, a wall
tone or two) is a third of that. The per-operation times are estimates.

**Measured (2026-12-04):** `CueMixerHrtfTests.AMovingVoiceCostsWellUnderItsShareOfASlot`, Release build
(`dotnet test tests/Metaphor.Core.Tests -c Release --filter AMovingVoiceCosts`) on the maintainer's PC, a voice whose
direction changes every slot: 0.16 ms per 20 ms slot, 0.12 ms of it the HRTF over the same tone panned. Fourteen such
voices would take about 11% of one core, 8% for the HRTF alone, twice the estimate; the six channels that take the
HRTF today (beacon, three sonar voices, route ping, sight zone) take at most about 3.5%. A Debug build is about three
times slower.

For comparison, an FFT block of 1,024 (882 + 128 - 1 = 1,009 fits) costs one forward and two inverse real FFTs plus
2 × 513 complex products, roughly 80,000 operations against direct's 450,000 (each multiply-add counted as two): about
5× fewer, bought with an FFT implementation, a crossfade done twice in the inverse transform, and code that is harder
to test exactly.

**Where it runs:** in `CueMixer`, on `CuePlayer`'s own background thread ("Metaphor sound cues"), inside `Refill`,
voice by voice. The game thread only queues (`Play`, `Hold`, `Silence`), as ADR 0019 requires, so it never sees the cost. Each
slot holds 20 ms of audio and four are queued, so rendering a slot well under 20 ms is the whole budget.

## 4. Integration

The filtered stereo reaches playback through the path that exists:

- **Direction in:** `CuePlacement.Place` already has the bearing and elevation and folds them into `HeldTone.Pan`.
  `HeldTone` carries them as well, so the mixer can look up a filter.
- **Shaping:** `CueMixer.StereoStage` turns each held voice's mono wave into stereo (muffle, pan gains, head-shadow
  delay and low-pass). An HRTF stage with the same `Target` / `WriteSample` / `EndBuffer` shape replaces the pan and
  head-shadow part when the setting is on; the muffle still runs first.
- **Out:** the voice writes 16-bit interleaved stereo into the existing scratch buffer; `Refill` sums, limits and
  writes to the one winmm stream as today. ADR 0019's playback is unchanged, and direct convolution adds no latency.
- **The setting:** a `field` setting, `Testing = true` and off by default, read at each `Target`, so switching it during
  a by-ear session flips HRTF and stereo within one slot for a side-by-side comparison. Its description says
  headphones.
- **One-shot cues** arrive already panned as stereo frames (`CueWave.Stereo`), so they stay stereo at first; the held
  and looping voices (sonar, guidance, walls, route, landmark) are where movement and direction matter.

## Answered on 2026-12-04

- **Dataset:** the diffuse-field set (`diffuse.zip`), whose layout matches the compact set's: 368 stereo 128-point
  WAVs, mirrored to 710 directions ([read](../../raw-sources/mit-kemar-diffuse-field-2026-12-04.md)).
- **Level:** straight ahead matches today's centre level. The generator scales every filter so the straight-ahead one
  has unit energy, and the mixer feeds it the centre pan gain: a broadband tone from 220 Hz to 3.5 kHz then comes out
  within 2 dB of the pan, 0 dB on average (`StraightAheadTheHrtfMatchesTheStereoLevel`). Below about 200 Hz the
  128-tap set rolls off (-2.8 dB at 110 Hz).
- **Scope:** the continuous field sounds first, `CueMixer.Spatialised`; one-shot cues, the walls and the landmark stay
  stereo. Giving one-shot cues the HRTF later means `Play` taking mono frames and a direction.
