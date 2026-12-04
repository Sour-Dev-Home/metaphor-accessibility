# 3D audio is level-matched to stereo within about 3 dB by direction; no level bug

- **Game build:** fb4bef0ae0cd1aec606a596da258a6d5151f0779b4cec188fa035376c4b4a25d (not the game's: the SHA-256 of
  `data/hrtf/mit-kemar-diffuse.hrtf`, at code commit `25c875a5`; this is the mod's own mixer, run offline, no game)
- **Method:** none of ADR 0002's rows: unit-test renders of the mod's own `CueMixer`, no game running.
- **Sources:** [mit-kemar-diffuse-field-2026-12-04.md](../raw-sources/mit-kemar-diffuse-field-2026-12-04.md) (what the
  diffuse-field EQ does), [hrtf-convolution-and-interpolation-2026-12-03.md](../raw-sources/hrtf-convolution-and-interpolation-2026-12-03.md)
  (the minimum-phase conversion).
- **Functions:** none

By ear on 2026-12-04, 3D audio (#834) sounded "a bit better but quieter". Rendered through the real mixer, each
spatial cue's own sound with the HRTF carries the same energy as with the stereo pan to within 3 dB at 59 of 60
directions (the worst cell −4.1 dB), and on average to within 0.2 dB. The differences are the KEMAR head's own directional colouring, which the
diffuse-field EQ leaves by design; no normalisation is applied wrongly.

## Evidence

Energy of both ears summed, HRTF against the default equal-power pan (whose summed energy is the same at every pan), over
azimuth every 30° and elevation −40, −20, 0, +20, +40°. Each cue as the field builds it with the default settings: its
channel, volume, pitch and sample (sonar set 3, `-c.wav`, per `NavSamples.SoundSet`; route pings set A; the sight zone's
swell, per `SightZoneSounds`).

| Cue | Worst cell (elevation, azimuth) | Loudest cell | Mean over the grid |
| --- | --- | --- | --- |
| Beacon (sine, 440 to 880 Hz) | −2.9 dB (+40, 30 and 330) | +2.5 dB (0, 90 and 270) | +0.1 dB |
| Sonar, people | −4.1 dB (+40, 0) | +2.5 dB (0, sides) | −0.2 dB |
| Sonar, objects | −1.8 dB (−40, 180) | +1.4 dB | +0.1 dB |
| Sonar, exits | −1.4 dB (+40, 180) | +1.6 dB | +0.1 dB |
| Route ping, straight | −2.5 dB (+20, 150 and 210) | +1.8 dB | +0.1 dB |
| Route ping, around | −2.2 dB (+20, 150 and 210) | +1.7 dB | +0.2 dB |
| Sight zone, swell | −2.0 dB (−40, 180) | +1.5 dB (0, sides) | +0.1 dB |

The sight zone passes no elevation (`SightZoneWarning.cs:145-147`), so in game only its elevation 0 row plays: −0.9 to
+1.5 dB. The pattern: the sides are 1 to 2.5 dB louder than the pan, behind up to 2 dB quieter, and above-ahead quieter
for the beacon (−2.7 dB at +40 and +20, straight ahead) and the people sonar (−4.1 and −2.2 dB). Each cue was rendered
alone; several voices summing through the soft limiter (`CueMixer.cs:263-285`) were not measured. The louder ear alone, at elevation 0, stays within
−1.0 to +1.2 dB of the pan's louder ear (440 and 880 Hz). A source turning round the head (2° and 9° a 20 ms slot) is
+1.3 dB against the pan.

Why, part by part:

- **The data's normalisation is right.** The generator scales every filter by one factor, so straight ahead has unit
  energy (`tools/Metaphor.HrtfData/HrtfFile.cs:61-77`), and the mixer feeds the HRTF the pan's centre gain
  (`src/Metaphor.Core/Cues/StereoStage.cs:15-18`, `:69`). The loader adds no gain (`src/Metaphor.Core/Cues/HrtfSet.cs:49-94`).
- **The diffuse-field EQ leaves direction-dependent level by design.** It inverts the power spectrum averaged over all
  directions (MIT KEMAR FAQ, question 14, in the raw source above), so only the mean is flat. Measured on the shipped
  filters, the mean over every direction (a 5° by 10° grid, elevation −40 to +90) is within 0.7 dB of the pan's level from
  330 to 4,000 Hz. Each direction
  keeps its own spectrum: at 4 kHz straight ahead is +2.1 dB and the side −4.1 dB; at 660 Hz, +40° ahead is −4.2 dB.
- **Below about 200 Hz the 128-tap filters roll off.** At 165 Hz every direction is about −3 dB (grid mean −3.1 dB). A pure
  165 Hz tone would sound 3 dB quieter; the default exits sonar sample's harmonics hide it (grid mean +0.1 dB).
- **The minimum-phase conversion keeps each filter's magnitude**: it takes the log of the response's magnitude and
  folds the real cepstrum (`tools/Metaphor.HrtfData/MinimumPhase.cs:17-31`), so it changes no level beyond what the
  128-tap length truncates.
- **Blending costs little.** Halfway between two elevation rings, the bilinear blend (`HrtfSet.cs:102-162`) is 0.0 dB at
  440 and 880 Hz and at worst −0.3 dB at 2 and 4 kHz against the two rings' mean. The interaural delay's linear
  fractional read (`src/Metaphor.Core/Cues/HrtfVoice.cs:152-159`) loses at most |cos(π·4000/44100)|, −0.35 dB, at 4 kHz.

So "quieter" is not a level error. Likely candidates, unmeasured [NEEDS VERIFICATION]: an externalised sound is heard
further away than one inside the head; the stereo pan's hard sides put everything in one ear; and the KEMAR FAQ notes the
set suits a diffuse-field equalised headphone, which the player's may not be.

## Decision (2026-12-04, maintainer, #834)

Option 2: a fixed +2 dB makeup gain on the HRTF path (`StereoStage.HrtfMakeupDecibels`,
`src/Metaphor.Core/Cues/StereoStage.cs`), the same in every direction; no per-direction normalisation. Every figure
above is the filters' own level, before it, so with `field.hrtf` on the HRTF now plays about +2 dB against the pan
(straight ahead, mean over the broadband pitches, in `CueMixerHrtfTests`). Where that pushes a voice past the mixer's
limiter knee, the stage's soft limit (`CueMixer.Limit`) bends it instead of a hard clamp: the loudest default cue
(volume 95) peaks at 31183 of 32767 over the whole grid (printed by `TheLoudestDefaultCueThroughTheHrtfNeverClipsAnyDirection`
at .NET SDK 9.0.319; a hard clamp there would reach 32766). The A/B by ear follows.

## Steps

.NET SDK 9.0.319, at commit `25c875a5`:

```sh
dotnet test tests/Metaphor.Core.Tests --filter Category=Research --logger "console;verbosity=detailed"
```

`tests/Metaphor.Core.Tests/Cues/HrtfLevelGridTests.cs` renders each cue for 40 slots (0.8 s, the first two dropped) with
and without the HRTF and prints the grid, the filters' own gain by frequency, the blending loss, the louder ear and the
moving source. Category Research runs only when asked.
