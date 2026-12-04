# Public HRTF datasets: licences, sample rates, filter lengths and directions (#834)

- **Source:** each dataset's own pages, read with a web fetch on 2026-12-03, as listed here.
  - MIT KEMAR: `https://sound.media.mit.edu/resources/KEMAR.html` and its documentation
    `https://sound.media.mit.edu/resources/KEMAR/hrtfdoc.txt`;
  - SADIE II: `https://www.york.ac.uk/sadie-project/database.html`;
  - CIPIC: the release paper, Algazi, Duda, Thompson and Avendano, "The CIPIC HRTF Database", IEEE WASPAA 2001,
    New Paltz (PDF from `https://www.ece.ucdavis.edu/cipic/wp-content/uploads/sites/12/2015/04/cipic_WASSAP_2001_143.pdf`,
    text read with `pdftotext`); the project's data page `https://www.ece.ucdavis.edu/cipic/spatial-sound/hrtf-data/`
    answered HTTP 410 Gone;
  - ARI: the SONICOM Ecosystem entry `https://ecosystem.sonicom.eu/databases/14`; the institute's own pages
    (`https://www.oeaw.ac.at/isf/das-institut/software/hrtf-database`, the `projects.ari.oeaw.ac.at` database pages)
    answered 403 or 404;
  - LISTEN (IRCAM): the SONICOM Ecosystem entry `https://ecosystem.sonicom.eu/databases/78` and the Debian/Ubuntu
    `libmysofa` copyright file `https://launchpad.net/ubuntu/jammy/+source/libmysofa/+copyright`, which quotes IRCAM's
    terms; IRCAM's own page `recherche.ircam.fr/equipes/salles/listen/` refused the TLS connection;
  - the SOFA conventions file list `https://www.sofaconventions.org/mediawiki/index.php/Files` (which dataset lives
    where);
  - Creative Commons, "Compatible licenses",
    `https://creativecommons.org/share-your-work/licensing-considerations/compatible-licenses/`.
- **Saved:** 2026-12-03.
- **Game build:** none (third-party data; nothing here depends on a Metaphor: ReFantazio build).

## MIT KEMAR (Gardner and Martin, MIT Media Lab, 1994)

- Licence, on the KEMAR page: "This data is Copyright 1994 by the MIT Media Laboratory. It is provided free with no
  restrictions on use, provided the authors are cited when the data is used in any research or commercial
  application." `hrtfdoc.txt`: "This HRTF data is Copyright 1994 by the MIT Media Lab." The SONICOM entry (84) gives the
  same terms and asks for Gardner and Martin (1995, JASA, DOI `10.1121/1.412407`).
- Sample rate: "a sampling rate of 44.1 kHz".
- Directions: "A total of 710 locations were sampled", elevations -40° to +90°. Azimuths per elevation (increment):
  -40° 56 (6.43°); -30° 60 (6.00°); -20°, -10°, 0°, 10°, 20° 72 each (5.00°); 30° 60 (6.00°); 40° 56 (6.43°);
  50° 45 (8.00°); 60° 36 (10.00°); 70° 24 (15.00°); 80° 12 (30.00°); 90° 1.
- Full set: 512 samples per response (the first 200 of 16,383 discarded, "save the next 512 samples"), both ears,
  16-bit signed big-endian.
- Compact set: 128 points, made by "convolving the appropriate 512 point impulse responses with the minimum phase
  inverse filter" of the Optimus Pro 7 speaker, then "cropped by retaining 128 samples starting at sample index 26".
  Derived "from the left ear KEMAR responses"; each file is a stereo pair whose right ear is the left ear at the
  mirrored azimuth (symmetry assumption). 16-bit interleaved left/right.
- Downloads: `compact.zip`, `full.zip`, `diffuse.zip` and others; the SOFA list names `MIT_KEMAR_normal_pinna.sofa`.

## SADIE II (University of York)

- Licence: "Licensed under the Apache License, Version 2.0"; York holds the copyright, and the dataset must be
  referenced whenever used, original or modified. Cite "A Perceptual Evaluation of Individual and Non-Individual
  HRTFs: A Case Study of the SADIE II Database", DOI `10.3390/app8112029`.
- Subjects: 20; D1 (Neumann KU100) and D2 (KEMAR) dummy heads, H3 to H20 humans.
- Sample rates: 44.1 kHz (16-bit), 48 kHz and 96 kHz (24-bit), WAV and SOFA (AES69).
- Directions: 8,802 for D1 and D2 (1° grid), 2,818 for H3–H8, 2,114 for H9–H20; BRIRs on a 50-point Lebedev grid.
- Filter length: not stated on the page.

## CIPIC (U.C. Davis)

- Licence: the release paper calls it "a public-domain database"; Release 1.0 is "a public-domain subset for 45
  subjects (including KEMAR with large and with small pinnae)". The licence text as packaged (Debian `libmysofa`,
  licence `cipic`): "Copyright (c) 2001 The Regents of the University of California. All Rights Reserved"; "The Regents
  of the University of California hereby grant users permission to reproduce and/or use materials available therein
  for any purpose- educational, research or commercial. However, each reproduction of any part of the materials must
  include the copyright notice, if it is present." The same text is in Steam Audio's `THIRDPARTY.md`
  ([saved](steam-audio-sdk-v4.8.1-2026-11-24.md)).
- Sample rate: "digitized at 44.1-kHz, 16-bit resolution".
- Filter length: "The length of each HRIR is 200 samples, corresponding to a duration of about 4.5 ms."
- Directions: 25 azimuths × 50 elevations, 1,250 directions at about 5° steps.

## ARI (Acoustics Research Institute, Austrian Academy of Sciences)

- Licence: the SONICOM Ecosystem entry gives "CC BY-SA 4.0 Attribution-ShareAlike". A search snippet of a 2014 ARI page
  gave CC BY-SA 3.0 Unported; that page now answers 404, so which version covers which files is
  `[NEEDS VERIFICATION]`.
- Over 250 subjects; files on `sofacoustics.org/data/database/ari/` are about 2.8 MB each. Sample rate, length and
  direction count: not read.

## LISTEN (IRCAM)

- Licence as quoted in the Debian `libmysofa` copyright (licence `listen-ircam`, copyright 2002 IRCAM): "The Listen
  database is public and available for any use. We would however appreciate an acknowledgment of the database
  somewhere in the description of your work (e.g. paper) or in your development." The SONICOM entry gives "CC BY 4.0
  Attribution". Both are secondary; IRCAM's own page could not be read.
- The SOFA list: 50 subjects, in-the-ear HRTFs. Sample rate, length and directions: not read.

## Creative Commons compatibility with GPLv3

- "Note that compatibility with the GPLv3 is one-way only": "you may license your contributions to adaptations of
  BY-SA 4.0 materials under GPLv3", but not the reverse.
- BY-SA 3.0: "Currently, no non-CC licenses have been designated as compatible with BY-SA 3.0."
