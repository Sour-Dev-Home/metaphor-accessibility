# VSCO 2: Community Edition (sound set 3's person sonar)

The person sonar's sampled sound (`field.sampledSounds`, sound set 3, ADR 0033, #636) is cut from a marimba note in
Versilian Studios' VSCO 2: Community Edition. The library is CC0 1.0
(`https://creativecommons.org/publicdomain/zero/1.0/`); its licence ships beside this note as `VSCO-2-CE-License.txt`.
Its readme asks for credit to Versilian Studios / Sam Gossner and a link to the homepage, and asks that the samples
not be sold on their own; we credit it in `CREDITS.md` and ship the one cut note only inside the free mod.

- **Author:** Versilian Studios (Sam Gossner), homepage `http://vis.versilstudios.net/vsco-community.html` (from the
  repository's README).
- **Version:** repository `https://github.com/sgossner/VSCO-2-CE`, branch `master` at commit
  `440300901dfe9275fd84e0b7763af1f8443ae62e` (2020-08-05, after tag `1.1.0`), fetched 2026-12-05.
- **Source file:** `Percussion/Marimba/Marimba_hit_Outrigger_G4_loud_01.wav`, SHA-256
  `36f39f9f24789001add2b4c440defb7641178b0e8449c5cb7f1960bccaf0aaaf` (24-bit stereo 44.1 kHz, 3.0 s).

| File in `data/sounds/` | Source file | Stands in for |
|---|---|---|
| `sampled-sonar-people.wav` | `Percussion/Marimba/Marimba_hit_Outrigger_G4_loud_01.wav` | `sonar-people.wav` |

**Changes:** decoded with FFmpeg 9.0.2 to mono 44.1 kHz 16-bit, its leading silence (below 1% of the peak) cut, given
a 15 ms raised-cosine fade-in to soften the mallet's attack, kept to 450 ms with a 200 ms raised-cosine fade-out,
raised 15.2 dB (to about -21 LUFS momentary, beside the objects and exits samples) and written as 16-bit PCM WAV.
Chosen after the maintainer's 2026-12-05 by-ear pass found Kenney's `pluck_002` too sharp and too short; a warm,
pitched G4 mallet note stays apart from the glassy objects chime and the dry wooden exits knock.
