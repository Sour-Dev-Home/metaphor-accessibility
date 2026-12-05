# Kenney sound packs (sound set 3's sampled sounds)

Five of the mod's sampled sounds (`field.sampledSounds`, sound set 3, ADR 0033, #636) are cut from two Kenney packs
(the person sonar's comes from `../vsco-2-ce/`). Both are CC0 1.0
(`https://creativecommons.org/publicdomain/zero/1.0/`); their own licence files ship beside this note. Credit is not required; we give it anyway.

- **Author:** Kenney (Kenney Vleugels), `https://kenney.nl`.
- **Impact Sounds 1.0** (created 2019-12-19): page `https://kenney.nl/assets/impact-sounds`, zip SHA-256
  `029d734af1582474edf3a694d1b0cebc97c1c152f2f39fa34d4c2bafc5de77f8`, fetched 2026-12-05. Licence:
  `impact-sounds-License.txt`.
- **Interface Sounds 1.0** (created 2020-02-11): page `https://kenney.nl/assets/interface-sounds`, zip SHA-256
  `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232`, fetched 2026-12-05. Licence:
  `interface-sounds-License.txt`.

| File in `data/sounds/` | Pack | Source file | Stands in for |
|---|---|---|---|
| `sampled-ally-hit.wav` | Impact Sounds 1.0 | `Audio/impactPunch_medium_000.ogg` | The ally hit cue (battle) |
| `sampled-enemy-hit.wav` | Impact Sounds 1.0 | `Audio/impactPlate_light_000.ogg` | The enemy hit cue (battle) |
| `sampled-bump.wav` | Impact Sounds 1.0 | `Audio/impactSoft_medium_000.ogg` | `bump.wav`, the blocked bump |
| `sampled-sonar-exits.wav` | Impact Sounds 1.0 | `Audio/impactWood_light_000.ogg` | `sonar-exits.wav` |
| `sampled-sonar-objects.wav` | Interface Sounds 1.0 | `Audio/glass_001.ogg` | `sonar-objects.wav` |

**Changes:** each was decoded with FFmpeg 9.0.2 to mono 44.1 kHz, its leading silence (below 1% of the peak) cut, kept
to its last sample above 1% of the peak (at most 250 ms), faded out over its last 10 ms, scaled to a set peak (0.55 to
0.95, so its loudness sits near the generated sound it stands in for) and written as 16-bit PCM WAV.

**Levels after the 2026-12-05 by-ear pass:** `sampled-bump.wav` raised 3.4 dB (+2.9 LU, -23.2 to -20.4 LUFS momentary)
and `sampled-sonar-exits.wav` raised 9.3 dB (+8.1 LU, -29.1 to -21.0, beside objects' -22.2 and people's -21.0), each
through a soft knee (linear to 0.7, a tanh curve above it, never past 0.95) so the transient doesn't clip.

**Levels after the second by-ear pass (2026-12-05, run 2):** `sampled-sonar-objects.wav` raised 3.0 dB (-22.2 to -19.2
LUFS momentary, peak 0.88) and `sampled-bump.wav` raised 5.5 dB at the input (+3.0 LU, -20.4 to -17.3, peak 0.95; its
peak was already near full scale), each through the same soft knee, applied to the shipped file.
