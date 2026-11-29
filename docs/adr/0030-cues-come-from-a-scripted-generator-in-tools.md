---
status: accepted
---

# Cues come from a scripted generator in `tools/`

Decided by the maintainer in a grilling on 2026-11-29, for
[#1085](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1085) and
[#1110](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1110).

Cue sounds are synthesized by our own GPL code in `tools/`, with no samples. CC0 samples are allowed later only by
amending this ADR. Licences follow [ADR 0005](0005-prism-speech-backend.md).

- **Timbres by kind:** people a warm mallet or marimba, objects a bell or glockenspiel, exits a low wood or plucked
  string.
- **One script per cue:** each cue is a small script that rebuilds its WAV.
- **Sound sets:** the new sounds become sound set 1 and today's become set 2.

## Considered options

- **Sampled sounds:** each needs its own licence, pinned version and credit.
- **Hand-edited WAVs:** nothing records how a cue was made, so it cannot be rebuilt or tuned.

## Consequences

Changing a cue means editing its script and rebuilding.
