---
status: accepted
---

# Cues get designed timbres from the NavSounds generator, still with no samples

Decided by the maintainer in a grilling on 2026-11-29, for
[#1085](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1085) and
[#1110](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1110). Extends
[ADR 0019](0019-sound-cues-generated-and-played-through-winmm.md), whose playback path is unchanged.

`tools/Metaphor.NavSounds` already generates the shipped `.wav` sets from sine notes (ADR 0019). It grows the
synthesis needed for designed cues: a plucked string, a bell-like tone and a soft mallet. Every sound stays our own
GPL code, with no samples; CC0 samples are allowed later only by amending this ADR (amended 2026-12-05 by
[ADR 0033](0033-sampled-cues-from-free-licensed-sets.md): free-licensed samples become sound set 3). Shipped third-party content follows
[ADR 0005](0005-prism-speech-backend.md)'s licence rule.

- **Timbres by kind:** people a warm mallet or marimba, objects a bell or glockenspiel, exits a low wood or plucked
  string.
- **One recipe per cue:** each cue is a small, named recipe in the generator that rebuilds its WAV.
- **Sound sets:** the designed sounds become sound set 1 and today's become set 2.

## Considered options

- **Sampled sounds:** each needs its own licence, pinned version and credit.
- **A new generator or a DAW project:** a second tool beside NavSounds, or files nothing can rebuild.

## Consequences

Changing a cue means editing its recipe and rebuilding the set.
