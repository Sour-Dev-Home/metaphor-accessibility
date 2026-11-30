# Music theory for layering cues: consonance, scales, registers, tempo grids and warnings (#1085, #1159)

- **Source:** the Max Planck Institute for Psycholinguistics record of Plomp & Levelt (1965) at `mpi.nl`; the Plymouth
  University research portal record of Edworthy, Loxley & Dennis (1991); Wikipedia's "Pentatonic scale", "Drone
  (sound)" and "Critical band" articles (used as pointers to primary sources, not as primary sources); web search result
  summaries for Huron (2001), London (2004) and Audiokinetic's Wwise community Q&A. Read with web search and page
  fetches; nothing downloaded or run, nobody contacted.
- **Saved:** 2026-11-29.
- **Game build:** none (general music perception and theory; nothing here is pinned to a Metaphor: ReFantazio build).

No full text was read. Rows 1 and 2 are abstracts fetched from the publisher or library record; row 6 is a Wikipedia
page fetch; rows 3, 5 and 7 rest on search-result summaries only (the pages themselves returned 403 or no body text), so
they are weaker. Anything not supported is marked `[NEEDS VERIFICATION]`.

## Sources read

1. **Plomp & Levelt, "Tonal consonance and critical bandwidth"** (*J. Acoust. Soc. Am.* 38, 548-560, 1965,
   `https://www.mpi.nl/publications/item66382/tonal-consonance-and-critical-bandwidth`): abstract only. "the transition
   range between consonant and dissonant intervals is related to critical bandwidth"; "Simple-tone intervals are
   evaluated as consonant for frequency differences exceeding this bandwidth." Supports the Helmholtz view that beating
   between adjacent partials underlies dissonance. The "most dissonant at about a quarter of the critical bandwidth"
   figure came from a search-result summary of the abstract, not from the page fetched: `[NEEDS VERIFICATION]` against
   the abstract or full text.
2. **Edworthy, Loxley & Dennis, "Improving auditory warning design: relationship between warning sound parameters and
   perceived urgency"** (*Human Factors* 33(2), 205-231, 1991,
   `https://researchportal.plymouth.ac.uk/en/publications/improving-auditory-warning-design-relationship-between-warning-so/`):
   abstract only. Sound parameters (frequency, harmonic structure, amplitude envelope, temporal and melodic features)
   have "clear and consistent effects on perceived urgency"; in a test of 13 warnings "the correlation between the
   predicted and the obtained order was highly significant". The direction of each effect (higher pitch, faster pulses
   read as more urgent) is not in the fetched abstract: `[NEEDS VERIFICATION]`. Dissonance specifically: not found.
3. **Huron, "Tone and Voice: A Derivation of the Rules of Voice-Leading from Perceptual Principles"** (*Music
   Perception* 19(1), 1-64, 2001, DOI `10.1525/mp.2001.19.1.1`): abstract fetched from Crossref's record
   (`api.crossref.org/works/10.1525/mp.2001.19.1.1`): "Six core principles are shown to account for the majority of
   voice-leading rules"; the Scilit, ScienceGate and Scribd pages returned 403 or no text, so the list of principles
   below rests on search-result summaries. Traditional voice-leading rules are derived from
   perceptual principles treated "akin to axioms"; the principles listed are toneness, temporal continuity, minimum
   masking, tonal fusion, pitch proximity and pitch comodulation. That parallel octaves and fifths fuse, and that close
   intervals in the bass should be avoided: `[NEEDS VERIFICATION]` (not read in any fetched text).
4. **Critical band** (Wikipedia, `https://en.wikipedia.org/wiki/Critical_band`; pointer only): "the critical bandwidth
   of the filter increases in size with increasing frequency"; roughness arises when inputs differ by less than the
   critical bandwidth (cites Campbell & Greated 1987; Fletcher 1940; Glasberg & Moore 1990). The page does not state that
   the bandwidth in Hz is roughly constant at low frequencies, nor discuss dissonance, so "low-register intervals sound
   rougher" is `[NEEDS VERIFICATION]` against Plomp & Levelt's full text or a textbook.
5. **Pentatonic scale** (Wikipedia, `https://en.wikipedia.org/wiki/Pentatonic_scale`; pointer only): "Note the omission of
   the semitones above (m2) and below (M7) the tonic as well as the tritone (TT)." and "Anhemitonic scales do not contain
   semitones." Both are uncited on the page. The consonance claim ("as they all avoid being a half step from a chord
   tone") is tagged "citation needed". The Open Music Theory chapter (`pressbooks.nebraska.edu/openmusictheory`) returned
   403; a search summary says it calls the scale a subset of the blues and diatonic scales with no semitones. Treat
   "any combination of pentatonic notes is relatively consonant" as `[NEEDS VERIFICATION]` for a primary or textbook source.
6. **Drone (sound)** (Wikipedia, `https://en.wikipedia.org/wiki/Drone_(sound)`; pointer only): a drone is where "a note or
   chord is continuously sounded throughout most or all of a piece" and "most often establishes a tonality". A pedal point
   "may be a nonchord tone" that must resolve, unlike a drone; a drone is "a longer pedal point". Open-fifth drones used
   for "rustic or archaic atmosphere" is uncited ("citation needed" on examples). Cites van der Merwe, *Origins of the
   Popular Style* (1989) and Erickson, *Sound Structure in Music* (1976). That an open fifth is a consonant background
   in the perceptual sense: `[NEEDS VERIFICATION]`.
7. **London, *Hearing in Time: Psychological Aspects of Musical Meter*** (Oxford University Press, 2004,
   `https://academic.oup.com/book/11161/chapter/159624475`): the chapter page returned no body text. A search-result
   summary reports metric entrainment only for periodicities of roughly 100 ms to 5-6 s, with a preferred beat near
   500-700 ms (about 86-120 beats per minute). All figures `[NEEDS VERIFICATION]`. Synchronous onsets fusing into one
   event while offset onsets segregate: not found in any source read, `[NEEDS VERIFICATION]`.
8. **Audiokinetic community Q&A and blog** (Wwise, `https://www.audiokinetic.com/qa/1367/`, `.../qa/2053/`,
   `.../qa/10882/`, `.../qa/2236/`): pages returned 403; only search-result summaries were seen, and they are forum posts,
   not official documentation. Reported practice: a music segment holds one static tempo and meter; transitions
   sync on grid or cue points ("Next Grid", entry and exit cues, custom cues for stingers). The official Wwise
   documentation was not reached: `[NEEDS VERIFICATION]`. Collins, *Game Sound* (2008): not read.
