# HRTF rendering: direct versus FFT convolution, minimum phase plus ITD, and moving sources (#834)

- **Source:** three documents, read on 2026-12-03:
  1. Julius O. Smith III, *Spectral Audio Signal Processing* (W3K Publishing, 2011), section "FFT versus Direct
     Convolution", `https://ccrma.stanford.edu/~jos/sasp/FFT_versus_Direct_Convolution.html`, read 2026-12-03.
  2. Corey I. Cheng and Gregory H. Wakefield, "Introduction to Head-Related Transfer Functions (HRTF's):
     Representations of HRTF's in Time, Frequency, and Space" (invited tutorial; the venue isn't printed in the hosted
     PDF), `https://isr.umd.edu/Labs/ISL/BAIL/hrtf_review.pdf`, text read with `pdftotext` on 2026-12-03.
  3. Chromium's Web Audio HRTF panner, `third_party/blink/renderer/platform/audio/hrtf_panner.cc` on
     `chromium.googlesource.com/chromium/src` `refs/heads/main`, read 2026-12-03 for its design only (BSD-style licence,
     "Copyright (C) 2010, Google Inc."); no code copied.
- **Saved:** 2026-12-03.
- **Game build:** none (signal processing; nothing here depends on a Metaphor: ReFantazio build).

## 1. Direct versus FFT convolution (Smith)

- An earlier Matlab test found "FFT convolution was found to be faster than direct convolution starting at length"
  N = 2^6 = 64 (powers of 2 only). Counting real multiplies (Strum and Kirk), the FFT is faster "starting at length
  2^7=128".
- Direct is "significantly faster for very short convolutions": "16 operations for a direct length-4 convolution,
  versus 176 for the fft function".
- A 2011 Octave test found FFT convolution faster for all power-of-2 lengths, with the caveat that it is "unfair
  because the Octave fft function is a dynamically linked, separately compiled module" against interpreted `conv`.
- On single CPUs, for FIR filters "often hundreds of taps long", "the FFT method is much faster than direct convolution";
  on GPUs only "for much longer FIR-filter lengths (in the thousands of taps)".

## 2. Minimum phase plus ITD (Cheng and Wakefield)

- "HRTF's are commonly specified as minimum phase FIR filters." "HRTF's have been found empirically to be minimum-phase
  systems [45]" (Kulkarni et al., "On the minimum-phase approximation of head-related transfer functions", IEEE WASPAA
  1995).
- "The minimum phase assumption allows us to separate ITD information from the FIR specification of HRTF's." The left
  and right minimum-phase HRTFs "both have zero delay", so a direction is "left and right ear magnitude responses and
  the ITD".
- Minimum-phase versions are computed "by windowing the real cepstrum".
- Synthesis (their equations 12 and 13): the left ear is the signal delayed by the ITD and convolved with the left
  minimum-phase response; the right ear is the signal convolved with the right one. "Delay lines are used to implement
  the time delay." "In order to synthesize moving sounds, HRTF's and ITD's are dynamically updated in time."
- Problems they list: in-head localisation near the median plane and "front-back" confusions; for moving sources,
  "several 'interpolated' HRTF's and ITD's may be required to produce a smoothly moving sound", with interpolation
  surveyed in Hartung et al., "Comparison of Different Methods for the Interpolation of Head-Related Transfer
  Functions" (AES 16th International Conference, Rovaniemi, 1999) and Blommer and Wakefield (IEEE WASPAA 1995).

## 3. Chromium's HRTF panner (design, as read)

- Per-ear delay lines (`kMaxDelayTimeSeconds = 0.002`, "larger than the largest delay which exists in any
  HRTFKernel"), with each kernel's per-ear delay taken from the database and linearly interpolated during a crossfade;
  delays are applied before convolution.
- A direction change starts a crossfade between two kernel sets: `fade_frames` 2048 at up to 48 kHz (4096 above), "an
  empirical value tuned to be a reasonable trade-off between smoothness and speed"; only one set runs outside a fade.
- Impulse responses are 512 frames at 44.1 kHz truncated to 256; convolution is FFT-based with an FFT twice the kernel
  size, latency `(FftSize / 2) / SampleRate`.
- "Sample-accurate (a-rate) HRTF panner is not implemented, just k-rate": the direction updates once per render block.
