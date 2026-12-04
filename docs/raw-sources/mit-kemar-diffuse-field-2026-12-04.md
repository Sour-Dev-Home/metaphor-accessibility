# MIT KEMAR: the diffuse-field set's terms, layout and pinned archive (#834)

- **Source:** MIT Media Lab's own pages, fetched with `curl` on 2026-12-04:
  - the KEMAR page `https://sound.media.mit.edu/resources/KEMAR.html` (4,503 bytes);
  - the archive's `README` `https://sound.media.mit.edu/resources/KEMAR/README` (1,316 bytes);
  - the FAQ `https://sound.media.mit.edu/resources/KEMAR/KEMAR-FAQ.txt` (28,787 bytes), question 14;
  - the documentation `https://sound.media.mit.edu/resources/KEMAR/hrtfdoc.txt` (18,460 bytes), "Compact data files"
    and the file naming;
  - the archive `https://sound.media.mit.edu/resources/KEMAR/diffuse.zip` (226,611 bytes), listed with `unzip -l` and
    its WAV headers read with `xxd`.
- **Saved:** 2026-12-04. Quotes are verbatim; the maintainers' email addresses are left out.
- **Game build:** none (third-party data; nothing here depends on a Metaphor: ReFantazio build).

## The terms cover the diffuse-field set

The KEMAR page lists the archive, then gives one notice for all of it:

> diffuse.tar.Z (197K) - diffuse-field equalized HRTFs (44.1 kHz)
> diffuse.zip (221K) - diffuse-field equalized HRTFs (44.1 kHz), Windows zip file
>
> Note that the diffuse-field equalized HRTFs, 3D audio program, MATLAB scripts, and Windows zip format files were
> added to this archive after the documentation was written. The Windows zip format files were generously provided by
> Robert Cain.
>
> This data is Copyright 1994 by the MIT Media Laboratory. It is provided free with no restrictions on use, provided
> the authors are cited when the data is used in any research or commercial application.
>
> Bill Gardner and Keith Martin, MIT Media Lab Machine Listening Group, May 18, 1994 (last revised July 18, 2000)

The archive's `README` lists the same files, `diffuse.tar.Z - diffuse-field equalized HRTFs` among them, and ends with
the same notice word for word ("last revision: June 20, 1996"). No file carries other terms, so the diffuse-field set
has the same terms as the compact set: free, with the authors cited
([the earlier read](hrtf-dataset-licences-2026-12-03.md#mit-kemar-gardner-and-martin-mit-media-lab-1994)).

The page also says the documentation "may also be obtained through the Media Lab as Perceptual Computing Technical
Report #280".

## What the diffuse-field set is (FAQ, question 14)

> The MATLAB script "do_diffuse_eq.m" found in "matlab_scripts.tar.Z" creates the diffuse-field equalized data set
> "diffuse.tar.Z" by forming the power spectrum average across all incident directions, and inverting this using a
> minimum phase inverse filter. This data set is sampled at 44.1 kHz. [...] One can use these HRTFs with a
> diffuse-field equalized headphone, such as the AKG-K240.

## Layout, as read from the archive

- SHA-256 of `diffuse.zip`: `a48e73137390626ef1e45d1de6a4d98530c6aa570e71b40f7c4442241ed5fa22`.
- 14 folders `elev-40` to `elev90` holding 368 WAV files of 556 bytes each, named `H<elevation>e<azimuth>a.wav` as the
  compact set's `.dat` files are, with azimuths 0 to 180 only (`elev50` 0 to 176, `elev90` only 0).
- Each WAV: PCM, 2 channels, 44,100 Hz, 16-bit, a 512-byte data chunk, so 128 frames: a 128-point stereo pair.
- `hrtfdoc.txt` on the compact set, whose layout this matches: "Each file contains a stereo pair of 128 point impulse
  responses corresponding to the left and right ear responses for the given source position. For instance, the file
  `H0e090a.dat` contains the left and right ear impulse responses for a source directly to the right of the listener.
  The left response was derived from the 512 point file `L0e090a.dat` and the right response was derived from the 512
  point file `L0e270a.dat`." So the other half is the mirror: azimuth 360 − a with the ears swapped.
- Angles (`hrtfdoc.txt`): "elevation 0 azimuth 0 is directly in front of the KEMAR, elevation 90 is directly above the
  KEMAR, elevation 0 azimuth 90 is directly to the right of the KEMAR".
- Mirrored, the 368 files give the 710 directions of the full set. The mod's tests check that count, and that a source
  at azimuth 270 (the left) reaches the left ear louder and sooner, which confirms the channel order.
