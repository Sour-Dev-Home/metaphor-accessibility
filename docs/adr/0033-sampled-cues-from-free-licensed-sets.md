---
status: proposed
---

# Sampled cues from free-licensed sets become sound set 3

Proposed for [#1619](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1619) item 9, from the maintainer's
2026-12-05 wish for real sound effects with timbre. Amends [ADR 0030](0030-designed-timbres-from-the-navsounds-generator.md),
which said CC0 samples are allowed "only by amending this ADR". Nothing ships until the maintainer accepts this.

Samples are allowed when each one is **CC0, Zlib, MIT or CC BY 4.0**, with a pinned version, its licence text and a
credit in `CREDITS.md` and a code comment ([ADR 0005](0005-prism-speech-backend.md)'s licence rule,
[ADR 0009](0009-credit-borrowed-work.md)).

- **Sound set 3:** the sampled cues. Sets 1 and 2 (generated) stay, and are the fallback for any cue without a sample.
- **Excluded:** packs that forbid redistribution (for example Sonniss GDC bundles), and BY-NC, BY-SA, CC BY 3.0 and
  OGA-BY.
- **Meanings:** danger cues keep their meanings; only the timbre changes.
- **Repo:** a sample enters only with its licence file and a note naming source URL, author, version and date.
- **Candidates:** [sampled cue candidates](../contributors/explanation/sampled-cue-candidates.md).

## Considered options

- **Generated tones only (ADR 0030 as is):** no licence work, but little timbre.
- **Also allow non-commercial or share-alike:** more choice, but it conflicts with GPL-3.0-compatible releases.

## Consequences

Each sample adds a credit and a licence file. CC BY 4.0 sounds need a visible credit, so CC0 is preferred when equal.
