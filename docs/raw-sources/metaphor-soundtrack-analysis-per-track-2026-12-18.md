# Metaphor: ReFantazio's special soundtrack: per-track tempo and key over time (#1159, #1615)

- **Source:** the maintainer's #1159 analysis of the special soundtrack video's 61 tracks
  ([track list](metaphor-special-soundtrack-video-tracks-2026-12-05.md)), run on the GPU fleet PC on 2026-12-05 and
  exported on 2026-12-18 as `soundtrack-analysis.json` plus three CSVs (`tracks.csv`, `key-segments.csv`,
  `tempo-changes.csv`), numbers and titles only, handed over in the maintainer's session folder outside the
  repository. Tools named in the export's `meta`: librosa 0.11.0, numpy 2.5.5, ffmpeg 9.0.2 (gyan.dev full build).
  No audio was downloaded, played or saved on this PC. The export itself is not committed; the figures below are the
  ones the notes use, copied from it.
- **Saved:** 2026-12-18.
- **Game build:** none (the published soundtrack, not tied to a patch). Its tracks are the soundtrack's edits of the
  game's cues; how each lines up with a `bgm.acb` cue is the finding's work, not this source's.

## Method, as the export's `meta` states it

- **Times:** seconds from each track's start, the start being the video offset in the track list (whole seconds).
- **Tempo:** `librosa.feature.tempo` on the onset envelope (mono 22,050 Hz, hop 512). `tempo_windows_10s` is the
  median local tempo per 10-s window; `tempo_changes` keeps a window whose median differs by more than 8% from the
  last kept one. `first_beat_s` is `librosa.beat.beat_track`'s first beat; `first_strong_beat_s` is the strongest
  onset of the first 8 beats.
- **Key:** `chroma_cqt` at 22.05 kHz, hop 0.1 s, averaged over 10-s windows, matched to the Krumhansl-Kessler
  profiles by Pearson r; a segment's `margin_min` is its smallest margin over the runner-up key. Adjacent windows
  with the same key are merged into one segment.
- **Loudness:** ffmpeg `ebur128` integrated LUFS on the stereo source.

## The producer's caveats

- Beats come from librosa; downbeats are a guess (librosa finds beats, not bar lines).
- 266 of the 581 key segments have a margin under 0.05, so they are weak: prefer the track-level key or strong
  segments.
- (Ours, from the method.) With hop 512 at 22,050 Hz, librosa's tempo is a lag in frames, so it comes in steps:
  152.0, 143.6, 136.0, 129.2, 123.0, 117.5, 112.3, 107.7, 103.4, 99.4, 95.7, 92.3 BPM and so on (2583.98 / lag). A
  figure says the tempo lies within half a step of it, and may be off by a factor of 2 or 3/2.

## Figures for the tracks the notes use

Duration in seconds; tempo windows in order from 0 s; key segments as `start-end key mode margin`.

| # | Duration | BPM | Tempo windows (10 s) | First beat | Track key (margin) | Key segments | LUFS |
|---|---|---|---|---|---|---|---|
| 3 | 171 | 143.6 | 136.0, 143.6 ×15, 136.0, 136.0 | 2.067 | G major (0.078) | 0-10 A minor 0.079; 10-20 C major 0.048; 20-30 G major 0.179; 30-40 A minor 0.066; 40-50 G major 0.052; 50-60 A minor 0.015; 60-70 G major 0.194; 70-80 A minor 0.057; 80-90 E minor 0.016; 90-120 G major 0.062; 120-130 C major 0.065; 130-150 G major 0.042; 150-160 D major 0.116; 160-171 A minor 0.059 | -10.1 |
| 10 | 141 | 117.5 | 161.5, 117.5, 117.5, 117.5, 89.1, 89.1, 86.1, 172.3, 129.2, 117.5, 117.5, 172.3, 89.1, 86.1, 161.5 | 1.3 | A major (0.149) | 0-20 A major 0.046; 20-30 A minor 0.005; 30-50 A major 0.06; 50-70 E minor 0.03; 70-90 A major 0.094; 90-100 A minor 0.035; 100-120 A major 0.066; 120-141 E minor 0.045 | -11.1 |
| 11 | 153 | 99.4 | 103.4, 99.4 ×7, 103.4, 99.4 ×6, 198.8 | 0.72 | A# minor (0.037) | 0-10 F major 0.096; 10-30 A# minor 0.016; 30-40 F minor 0.065; 40-60 C# major 0.016; 60-70 G# major 0.171; 70-80 C# major 0.032; 80-90 F major 0.111; 90-110 A# minor 0.027; 110-120 F minor 0.368; 120-150 C# major 0.003; 150-153 F# major 0.02 | -10.5 |
| 13 | 124 | 152.0 | 152.0, 78.3, 152.0, 78.3, 152.0 ×4, 78.3, 152.0 ×4 | 0.998 | B minor (0.049) | 0-10 B major 0.018; 10-20 F# major 0.098; 20-30 F# minor 0.014; 30-40 B minor 0.068; 40-60 F# minor 0.107; 60-70 B minor 0.063; 70-90 F# minor 0.104; 90-100 B minor 0.025; 100-110 F# minor 0.112; 110-124 B minor 0.021 | -11.9 |
| 14 | 128 | 123.0 | 123.0, 117.5, 129.2, 117.5, 123.0, 123.0, 71.8, 117.5, 123.0, 129.2, 117.5, 123.0, 123.0 | 0.998 | F# major (0.035) | 0-10 F# major 0.063; 10-20 F# minor 0.057; 20-30 B minor 0.085; 30-50 F# minor 0.034; 50-60 B minor 0.018; 60-70 F# major 0.149; 70-90 F# minor 0.006; 90-100 B minor 0.014; 100-110 F# major 0.031; 110-120 F# minor 0.122; 120-128 B minor 0.024 | -12.9 |
| 21 | 160 | 152.0 | 136.0, 103.4 ×3, 152.0, 152.0, 103.4, 152.0, 103.4 ×4, 152.0, 152.0, 103.4 ×3 | 0.906 | G major (0.109) | 0-10 G minor 0.041; 10-20 G major 0.038; 20-30 D major 0.057; 30-70 G major 0.023; 70-90 G minor 0.015; 90-160 G major 0.01 | -9.0 |
| 23 | 146 | 103.4 | 152.0, 103.4 ×7, 152.0, 103.4 ×6 | 1.416 | C minor (0.054) | 0-10 C major 0.024; 10-60 C minor 0.014; 60-70 G minor 0.164; 70-90 C major 0.003; 90-120 C minor 0.019; 120-130 G minor 0.049; 130-140 C minor 0.027; 140-146 C major 0.077 | -10.2 |
| 55 | 155 | 92.3 | 92.3 ×9, 95.7, 92.3 ×6 | 0.72 | G# minor (0.041) | 0-20 G major 0.123; 20-40 G# minor 0.048; 40-50 G major 0.284; 50-60 G# minor 0.163; 60-70 D# minor 0.036; 70-80 C# major 0.232; 80-100 G major 0.113; 100-120 G# minor 0.045; 120-130 G major 0.281; 130-140 G# minor 0.161; 140-150 D# minor 0.007; 150-155 F# major 0.201 | -13.3 |

Titles, from the track list: 3 "Traversing the Wastes", 10 "Flight from the Mines", 11 "Warriors in Arms", 13 "Royal
Capital Grand Trad", 14 "Royal Capital Grand Trad -Night", 21 "Formidable Foe", 23 "Warriors in Valour", 55 "Soaring Towers". The other
53 tracks' figures stay in the export; `tracks.csv` gives every track's duration, BPM, first beats, key, mode, key r,
LUFS and counts of tempo changes and key segments.
