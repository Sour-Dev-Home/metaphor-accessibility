# A sound palette for the field: research to grill before building

For [#1085](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1085) and
[#1159](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1159). Heard by ear on 2026-11-29, two
problems:

> **Since [#2458](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2458) (2026-12-21)** the sonar's enemy
> hiss is gone: an enemy sounds only as the enemy drone (a held sound since #2487). Mentions of
> the hiss and the enemy pulse below describe the mod as it was then.

- **Crowding:** the sonar's short notes fuse into "different notes", so people, objects and exits can't be told
  apart, even at 800 ms with a 6 s loop; hums are easier.
- **Clash:** "a lot of things clash with the soundtrack" today.

The maintainer wants walls as a steady hum, exits longer and slower, objects a hum, and musical layering that doesn't
clash. Timbres per kind are decided ([ADR 0030](../../adr/0030-designed-timbres-from-the-navsounds-generator.md));
this page proposes the rest.

Sources, cited as **AD**, **ML**, **ST** and **AM** plus the source number:

- **AD**: [auditory display](../../raw-sources/auditory-display-sonification-2026-11-29.md)
- **KT**: [key and tempo estimates](../../raw-sources/metaphor-soundtrack-key-tempo-estimates-2026-12-05.md)
- **ML**: [music layering](../../raw-sources/music-layering-consonance-2026-11-29.md)
- **ST**: [the soundtrack](../../raw-sources/metaphor-soundtrack-published-2026-11-29.md)
- **AM**: [adaptive matching](../../raw-sources/adaptive-bgm-matching-2026-11-30.md)

Most were read as abstracts or records, not full text; each raw source says which. The Sonification Handbook,
Bregman and van Noorden could not be read, so nothing here rests on them.

## Principles

1. **Tell kinds apart by timbre and rhythm first, register second.** Brewster's earcon guidelines: timbres "easy to
   tell apart", "rhythms as different as possible", and two or three octaves between registers (AD 2). Redundant
   timbre, register and position per family is the menu-navigation design (AD 4).
2. **Few at once, never starting together.** Identification fell from about 70% for one concurrent earcon to about
   30% for four; a unique timbre and onsets at least 300 ms apart helped, and so did spatial position (AD 1). Sounds
   with synchronous onsets fuse into one stream; asynchronies over 20 to 40 ms favour segregation (AD 6). The
   current `field.sonarSpacing` floor of 300 ms matches; three voices is already near the limit.
3. **Hums for state, short notes for events.** Short notes are usable as earcons (no note under 0.0825 s, up to six
   notes a second, AD 2), but they carry messages, not places. The by-ear result above is our only evidence that
   short repeated notes fuse for this task: no source tests it `[NEEDS VERIFICATION]`.
4. **One property, one meaning.** Pitch and timbre say what; loudness and muffling say how near; pan says where. A
   listener asked for absolute judgements shouldn't rely on register alone (AD 2).
5. **Earcons are learned.** Ours are abstract, so they need a short legend in the docs (AD 3); auditory icons (everyday
   sounds) are the alternative, not planned under ADR 0030's no-samples rule.
6. **Practice and a capture radius matter for beacons.** Navigation with spatialised beacons improved with practice,
   and a small capture radius caused overshoot (AD 5). Our route pings and "arrived" speech play that role.
7. **Fatigue.** No study of fatigue over long sessions was read (AD 12 is a lead only) `[NEEDS VERIFICATION]`. Poorly
   designed sonifications are harder to listen to (AD 7). Until evidence exists, keep the background quiet and steady
   and the foreground rare.
8. **Urgency is a resource.** Speed, pitch, repetition and inharmonicity raise perceived urgency (AD 8, ML 2), so
   they're kept for warnings.

## Why today's sounds clash

The score is orchestral with choir, a chanting male voice and woodwinds; battle music adds fast chant (ST 1 to 5).
No source gives a key, mode, tempo or register for any track (ST, header), so the reasons below are the likely ones,
to confirm by ear `[NEEDS VERIFICATION]`:

- **A sustained pitch against changing harmony: wall tones.** They are low steady tones held while you stand near a
  wall ([settings](../../players/reference/settings.md)). The music's chords move; a held note that fits one chord
  rubs against the next. Roughness depends on how close two partials are relative to the critical band (ML 1), which
  is wider in Hz at low frequencies (ML 4), so a low hum is the likeliest to rub. A drone only works when the music
  is built over it (ML 6).
- **Register overlap: the sonar's notes.** Sine and mallet notes in the middle register sit where melody, woodwinds
  and voices are likely to be (ST 2, 3). Overlap also masks: a cue the music covers is a cue missed.
- **Timbre:** pure sines have no partials of their own, so they read as "a wrong note in the music" rather than a
  separate source; multi-harmonic timbres help perception and against masking (AD 2).

The cheapest mitigations, cheapest first:

1. **Non-pitched timbres for the sustained layer.** Band-passed noise or a breathy hum has no pitch, so it can't form
   a wrong interval; it can still mask, so keep it quiet. Walls first. (Reasoning from ML 1; unverified by ear.)
2. **Register gaps.** Put pitched cues where the field music is thin, once listening notes find where that is
   (`[NEEDS VERIFICATION]`).
3. **A player-tunable pitch or key** for the mod's pitched cues: one setting that shifts them all.
4. **Ducking.** The mod can't lower the music alone: Windows' session volume is the whole game's, voices included
   ([core audio](../../raw-sources/core-audio-session-volume-2026-11-24.md)). Ducking or a sidechain against the
   BGM bus would need a hook into the game's sound engine; whether it has a separate music category the mod can reach
   is `[NEEDS VERIFICATION]`. Until then: low cue levels, and the game's own music volume.

## Proposed palette

Registers are in octaves above the lowest pitched layer; Hz are an example (`[NEEDS VERIFICATION]` by ear on laptop
speakers and headphones, and against the field music).

| Sound | Role | Register | Rhythm | Envelope | Timbre (ADR 0030 where set) |
| --- | --- | --- | --- | --- | --- |
| Walls | background | low (about 110 to 220 Hz centre) | continuous | steady hum, level follows nearness; no pings by default | band-passed noise, no pitch; a tonic drone only in musical mode |
| Exits | middle ground | lowest pitched layer | once every 2 loops, its own interval | one long tone, slow attack, long decay (about 1.5 to 2 s) | low wood or plucked string |
| Objects | middle ground | one octave above exits | once a loop | a hum that swells in and out (about 1 s), with a slow tremolo | bell-like, sustained, many partials |
| People | middle ground | two octaves above exits | once a loop, two short notes | mallet attack, short decay | warm mallet or marimba (kept, liked) |
| Route pings, landmark chime | foreground, events | above people | on demand | short | as today |
| Enemy lost you, warnings | foreground, events | free | on demand | falling, bending (round 1, liked) | dissonance allowed |

What each property means: **register** is the kind (backed by timbre); **rhythm** is the kind again, and how often
you need it (exits least); **envelope** is state (hum, present and steady) against event (attack, something
happened); **timbre** is the kind for a listener who forgets the pitch; **loudness, muffle, pan** are distance, behind
and direction, as today.

Adjacent kinds are one octave apart, not Brewster's two or three (AD 2): three pitched layers plus room for the music
leave no more. Timbre and rhythm carry the difference; register backs it up.

## Musical layering and its clash rules

The idea: one tempo grid, one pentatonic scale on one tonic, walls as the drone, the kinds as parts. A pentatonic
scale has no semitones or tritone (ML 5), so the mod's own notes stay consonant with each other. A preferred beat of
about 500 to 700 ms is reported (ML 7, search summary only); a grid in that range lets exits fall every second bar.
Game engines sync music cues to a beat or bar grid in the same way (ML 8, forum posts only).

Weighed against the clash: layering makes the mod agree with itself, not with the game. A fixed tonic agrees with a
track only when that track happens to be in a related key, and a held drone is exactly the sustained-pitch problem
above. So layering is an opt-in style, never the default, until it can follow the music.

Rules:

1. **Only scale notes; only the drone sustained, and only in musical mode.**
2. **Dissonance means danger.** Semitones, tritones and inharmonic partials are kept for warnings (principle 8).
3. **Never start two sounds on the same grid point.** Consonant intervals with common onsets tend to be heard as one
   sound (AD 6; ML 3 for octaves and fifths, `[NEEDS VERIFICATION]`). Harmony makes the kinds pleasant together;
   staggering keeps them apart. This is the design's main tension.
4. **The tonic is a setting** (mitigation 3).
5. **Stay under the music** (mitigation 4).
6. **"Musical sonar" ships beside the plain one** only if a by-ear A/B shows it navigates as well and clashes no more.

## Candidate ideas

Not commitments; each weighed against crowding and clash.

1. **Musical beacons with HRTF** ([ADR 0024](../../adr/0024-hrtf-through-steam-audio-on-headphones.md)), a motif per
   objective or exit: applicable for one target at a time; a motif is pitched and repeats, so it clashes like the
   sonar unless tunable (mitigation 3).
2. **Occlusion** (low-pass a beacon behind a wall; the mixer already muffles behind, `behindMuffle`): the game's
   navmesh raycast exists ([finding](../../findings/field-navmesh-and-path-queries-static.md)) and the mod walks
   navmesh cells for walls ([finding](../../findings/field-wall-probe-raycast-static.md)), but navmesh reach isn't
   line of sight, and the body-accurate check needs the PhysX scene in `.text1`
   ([finding](../../findings/field-navmesh-files-tile-cache-static.md)). Feasible as "no walkable straight line"
   only `[NEEDS VERIFICATION]`. Low clash: it removes energy.
3. **Proximity layers for one target** (pad, then melody, then harmony nearer): applicable to the objective only,
   never per sonar thing (AD 1). The pad is a sustained pitch, so high clash risk; noise-based for the pad.
4. **Hazard tremolo near ledges:** navmesh edges mark ledges and drops as well as walls, and a ledge sounds like a
   wall today ([finding](../../findings/field-wall-probe-raycast-static.md),
   [finding](../../findings/field-navmesh-files-tile-cache-static.md)); telling them apart is
   `[NEEDS VERIFICATION]`. Tremolo is an urgency cue (principle 8): applicable if drops can be found.
5. **A resolving chord when facing the waypoint:** a chord is the most clash-prone sound here; a single interval or a
   brightness change on the "straight" ping does the job with less. Low value.
6. **A suspended chord as the blocked bump:** the thud (`blockedBump`) is non-pitched and can't clash; a chord can.
   Not applicable outside musical mode.
7. **Held sonar (`field.sonarMode` 2) as the default:** applicable and cheap; it answers crowding and clash at once,
   since nothing plays until asked. Cost: you must ask, so a moving person or a passed exit goes unheard.
8. **A harmonic compass per direction:** low value; pan already says direction (principle 4), and it adds pitch.
9. **Surface or biome chimes:** low value; more pitched sound, and no finding pins surface types.

## What the combat cues play today

Read from `src/Metaphor.Core/Cues/CueCatalogue.cs` (main at d77404e5); every note is a sine, rounded Hz. Not game
content, and no game build applies (our own code).

| Cue | Notes | Pitch classes |
| --- | --- | --- |
| Ally hit | A4 440, D4 294 | A, D (falling fifth) |
| Enemy hit | A5 880, E6 1320 | A, E (rising fifth) |
| Mark | D6 1175 twice | D |
| Enemy noticed | F6 1397, B5 988, repeated | F, B (tritone, on purpose) |
| Enemy gave up | E5 659, C5 523, A4 440 | E, C, A |
| Strike in reach | D6 1175, A6 1760, D7 2349 | D, A |

- All but one cue sit on D, A and E, a stack of fifths with no third, so the cues agree with each other and say
  nothing about major or minor (ML 5, 6). They fit music centred on D, A or E and rub against music a semitone or tritone
  away from those, so which key the field and battle music is in decides the clash `[NEEDS VERIFICATION]`.
- Most notes are A4 to D7 (440 to 2349 Hz), the range of woodwinds, voices and strings melody (ST 2, 3), so masking is
  plausible `[NEEDS VERIFICATION]`. Only Ally hit's D4 is lower.
- Enemy noticed is a tritone by design: dissonance marks danger. It is also the likeliest to be heard as "wrong"
  against any key, which is the intent; its short 140 ms limits the harm.
- A pitch setting of up to six semitones shifts every cue together, so it keeps their relations but moves them off or
  onto the music's key. A two-note fifth shifted by a whole number of semitones is consonant by itself, so the
  setting is safe to offer; it can't make a cue match a track without knowing the key.

## The newer sounds against the music (2026-12-05)

Public sources still give almost no music data. **KT** is the [key and tempo note](../../raw-sources/metaphor-soundtrack-key-tempo-estimates-2026-12-05.md):

- The battle theme "Warriors in Valour" is C minor at 155 BPM by an algorithmic estimate (KT 2).
- One community transcription, "Akademia", is B-flat major at 86 BPM (KT 1); its chapter is unknown.
- No field, town or Chapter 1 key, tempo or register is published (ST, KT 3).

So everything below is reasoning from those two points and the instrumentation (orchestra, choir, chant, woodwinds,
ST 1 to 5); `[NEEDS VERIFICATION]` throughout.

| Sound (source) | Pitch and register | Likely issue |
| --- | --- | --- |
| Walls (`WallNoise.cs`) | Noise, 110 to 220 Hz, no pitch | Masks the lowest strings, bass chant and cello fundamentals; can't clash in key |
| Sight-zone hum (#1600) | A4 440, E5 659, A5 880 Hz, a drifting open fifth | Sits mid-register under melody and voices. A and E are both outside C minor (its third is E-flat, a semitone below E); in B-flat major A fits and E is the sharp fourth. Likeliest to clash. |
| Sight-zone pulse | G4 392 Hz | In C minor and B-flat major; a minor third over the people sound (E4) |
| Sonar pickups (#1603) | E6 1319 then B6 1976 Hz, short, odd partials | Above most melodies, short: low risk of masking or key clash |
| Sonar enemies (#1603, testing) | A2 110 Hz and a tritone above (about 156 Hz), 5 Hz flutter | Low register shared with bass; the tritone is deliberate, so it will always sound uneasy. A2 is out of C minor. |
| Squad Battle cue (#1603) | C4 262, C4, G4 392 Hz, 150 ms | Root and fifth of C: fits the C minor battle estimate; short |
| Sonar people, objects, exits | E3 to E5 across sets (the people pitch differs between the code and docs) | Mallet notes in the melody's register; the earlier crowding and clash complaints |

Recommendations, cheapest first:

1. **Keep the sustained layer pitchless or inharmonic, and put pitched notes short and high.** Walls already are
   noise; the hum is the one sustained pitched layer sitting in the music's densest register (about 400 to 900 Hz).
   Offer a noise or breath timbre for it, or move it up an octave or two, rather than relying on the A fifth.
2. **Don't assume a key: use root and fifth only, and let the pitch setting move them.** The cues stack fifths on
   A, D, E; the only keys found put A or E outside the scale (C minor). A whole-semitone shift keeps the fifth
   consonant, so a per-family pitch setting (hum separate from the sonar) is safe, and a default needs the
   by-ear pass below. Squad C-C-G needs no change.
3. **Keep levels below the music and avoid rhythms close to its tempo.** The estimated tempos are 86 and 155 BPM
   (1.4 and 2.6 beats a second); the 1 s thump, 2 s hum drift and 0.8 s throb swell are slow beats of their own and
   can read as the music "dragging". Prefer non-integer ratios to a beat, and test by ear.

**By-ear checks** (the game is needed; nobody should run NVDA, see the project rules): the hum alone over the
Chapter 1 field, town and dungeon music for each key family; the throb against battle-less dungeon music (does the
tritone read as a cue or as music?); pickups chime over choir passages; walls over low strings. Record, in words and
numbers only (AGENTS.md rule 4), the track name, perceived key, tempo, and which cue clashed.

## The soundtrack measured, and the retune (2026-12-05)

**SA** is a maintainer-run analysis, 2026-12-05: the game's 61-track soundtrack, analysed outside the repository with
librosa 0.11.0 (third-octave band energy and a key estimate per track), keeping numbers only, no audio and no track
titles (AGENTS.md rule 4). The game build it came from isn't recorded `[NEEDS VERIFICATION]`.

- Nearly every track is busiest from 100 Hz to 1 kHz (SA).
- The relatively quiet range is 2.5 to 4 kHz (SA), with a caveat: third-octave energy carries the music's spectral
  tilt, so "quiet" is relative to the busy bands, not silence.
- The key estimates cover nearly every key (SA), so no fixed pitch avoids every clash; the C minor and B-flat major
  points above (KT) are two of many.

So, following recommendation 1, #1159 moved the two sounds that sat in the busy range (generator, ADR 0030):

| Sound | Before | After |
| --- | --- | --- |
| Sight-zone hum | A4 440, E5 659.5, A5 880 Hz | E7 2637 and A7 3520 Hz, pure sines with the same slow shimmer, trimmed 4.3 dB by RMS so its A-weighted level (IEC 61672-1) stays where it was |
| Sonar enemies | A2 110 Hz and a tritone above, 5 Hz flutter, 0.8 s swell | Noise through two band-passes at 3150 Hz (about 1.6 kHz wide), the same 5 Hz flutter, 0.8 s; no pitch, so no key to clash with |

- Neither lands on another cue's fundamental: the nearest are the strike cue's D7 (2349 Hz) and the pickups' B6
  (1976 Hz), both short struck notes, where the hum is steady and the enemy voice is pitchless.
- The hum's two tones sit inside the enemy hiss's band, and both can sound near an enemy. The hiss spreads its power
  over several critical bands and comes in 0.8 s bursts, so the steady tones should still carry through it, but
  whether it masks the hum is a by-ear question `[NEEDS VERIFICATION]`.
- The sonar dulls far things with a low-pass falling to 1 kHz (`SonarMix.cs`), which takes more off a 3 kHz band than
  off the pickups' lower notes; a by-ear check decides whether far enemies need more volume `[NEEDS VERIFICATION]`.
- Both still need a by-ear pass over the field music, as above. Cues that follow the music are #1615.

#649 then gave the awareness cues designed sounds in the same band (generator, ADR 0030); set 2 keeps the plain notes
in the table above:

| Sound | Before | After |
| --- | --- | --- |
| Enemy noticed | No designed sound; plain F6 1397 and B5 988 | B7 3951 and F7 2794 (a tritone) see-sawing on a clear ping, 55 ms apart, 0.3 s |
| Enemy gave up | E5 659, C5 523, A4 440 on a marimba, bending down a whole tone | G7 3136, D#7 2489, C7 2093 (C minor, downwards) on the same marimba and bend, 0.36 s, peak 0.75, at least 1 dB under the notice by RMS |

- None of the five pitches is another cue's fundamental: not the hum's E7 and A7, the strike's D7 or the pickups' B6.
  The give-up's bend ends near A#6 (1865 Hz), just under the band.
- The notice's low note, F7, sits three semitones over the strike bell's top D7: by ear on 2026-12-01d the two were
  confused (issue #649), and a test keeps the gap.
- The give-up's G7 and the notice's F7 lie inside the enemy hiss's band (3150 Hz, about 1.6 kHz wide), which can sound
  in the same encounter. Struck tones over a noise band should still carry, but that is a by-ear question
  `[NEEDS VERIFICATION]`.
- The strike and Squad Battle cues stay level-matched to the give-up by RMS (`NavSoundFilesTests`), so its peak fell to
  0.75. Moving it up about two octaves raises its A-weighted level by about 4 dB (IEC 61672-1 weights at 500 Hz and
  2.5 kHz), which brings it nearer the strike bell's. Whether it now sits too loud over the music is a by-ear question
  `[NEEDS VERIFICATION]`.
- A set-3 file named `enemy-noticed-c.wav` or `enemy-gave-up-c.wav` replaces the set-1 sound in set 3 when present
  (proposed ADR 0033); none ships yet.

## Adaptive matching: recommendation

**Recommend none for now:** the mitigations above plus a player-chosen pitch. Because clash is observed, **pin which
BGM plays as a research finding next**, so a per-track table is possible later.

- **Knowing which track plays** is unpinned `[NEEDS VERIFICATION]`. The cue-id hook the mod has
  (`criAtomExPlayer_SetCueId`) sits in `.text1` ([sections](../../raw-sources/hook-signature-sections-2026-11-17.md)),
  so it stays opt-in ([ADR 0010](../../adr/0010-text1-hooks-stay-opt-in.md)) and is a dev-only log today
  ([finding](../../findings/battle-not-enough-mp-path-static.md)). Event data carries BGM commands, but cue names
  need the ACB ([finding](../../findings/event-and-scene-data-static.md)). No finding covers field music.
- **A per-track table** would also need a key and tempo per track, and none is published (ST); someone would build it
  by ear. Its gain: the pitch follows the music, which matters now that clash is heard. The cost: the BGM signal, a
  table per track, and upkeep across patches.
- **Live matching** would hear the whole system mix through loopback, the mod's own cues and speech included (AM 1),
  and key estimators lose accuracy outside the styles they were trained on (AM 2, 3). Highest cost, least certain
  gain.
- **Tempo matching** gains little: the sonar plays in free roam, and its interval is set by what navigation needs.

## Open questions to grill

1. Walls as a noise hum: on all four sides at once, or only the nearest one or two? Does Distance tiers stay?
2. Exits every second loop: slow enough, or on demand?
3. Objects as a hum: a swell once a loop, or continuous while in range like walls?
4. One octave between kinds with timbre and rhythm, or drop a layer to get two?
5. Held sonar as the default (candidate 7)?
6. Which sounds clash most today: walls, sonar or route pings? One by-ear pass, each alone over the field music.
7. Who writes the listening notes on the Chapter 1 field, town and battle tracks (words and numbers only, AGENTS.md
   rule 4)?
8. Is pinning the BGM signal worth a research issue now?
9. A legend of the sounds in the player docs, or a practice mode?
