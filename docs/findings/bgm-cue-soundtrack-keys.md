# Six BGM cues match a soundtrack track by place, tempo and loop; chapter 1's town, mine and roads get a beat and keys

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.BgmCues`),
  output kept in git-ignored `out/`; our own Reloaded-II mod reading the running game's memory (the playthrough
  probes' `bgm` trail lines, PR #1621), as in the earlier findings
- **Sources:** [per-track tempo and key](../raw-sources/metaphor-soundtrack-analysis-per-track-2026-12-18.md),
  [track list](../raw-sources/metaphor-special-soundtrack-video-tracks-2026-12-05.md),
  [RPGFan review](../raw-sources/rpgfan-metaphor-soundtrack-review-2026-12-05.md),
  [key and tempo figures](../raw-sources/metaphor-soundtrack-key-tempo-estimates-2026-12-05.md); builds on
  [bgm-cue-beat-grid.md](bgm-cue-beat-grid.md) and [bgm-cue-ids-heard-in-play.md](bgm-cue-ids-heard-in-play.md)
- **Functions:** none

For #1615. Six `bgm.acb` cues are matched to a soundtrack track, all `likely` (none heard by ear):
1012 to 13, 1045 to 10, 1057 to 11, 1087 to 55, 1095 to 3 and 1100 to 23
([map](../../data/music/bgm-soundtrack-map.json)). Each carries the track's keys in
[`bgm-tempo.json`](../../data/music/bgm-tempo.json). Four of them, with no `BeatSyncInfoTable` row, get a beat grid
from the one whole-bar tempo their track agrees with: 1012 at 153, 1057 at 100, 1095 at 140 and 1100 at 155 BPM. The
mine's cue 1045 (58 BPM in the ACB) now syncs too. In chapter 1, that covers Grand Trad's streets, the mine's dig
sites, the Main Road and two battle themes, beside the Sandstorm Barrens, the Royal Army Camp and the Crystal Cavern,
which already had a grid but have no key.

## Evidence

- **Where each cue plays.** TrailMap's `music` report on the 2026-12-05, 12-06, 12-15 and 12-17 sessions (steps
  below): 1012 over Sunlumeo Street (`f_0001_001`) in four of the six sessions; 1045 over the mine's Northern Entrance, Dig
  sites #1 to #3 and Storehouse (`f_0151_002` to `f_0151_006`), up to 11:52 in one session; 1095 over
  the Main Road (`f_0150_004`); 1058 over the Royal Army Camp (`f_0150_002`); 1028 over the Crystal Cavern
  (`f_0151_007`); 4017 over the Sandstorm Barrens (`f_0150_001`); 1057 and 1100 in battles on the Royal Army Camp and
  the dig sites as well as the free dungeon `f_0178_042`.
- **Tempo.** librosa reports tempo in steps (2583.98 / lag BPM), so a figure stands for half a step either side, and
  may be off by an octave ([raw source](../raw-sources/metaphor-soundtrack-analysis-per-track-2026-12-18.md#the-producers-caveats)).
  - With an ACB tempo, the check is whether the track agrees: 1087's 93 sits in track 55's 92.3 step; 1045's 58 is
    half of track 10's 117.5 step (114.8 to 120.2). 4017's 120 fits none of track 3's figures (143.6 and 136.0, nor
    an octave of either), which is evidence against the earlier 4017-to-3 match.
  - Without one, a loop cut on a bar line is a whole number of bars, so its length allows only a few whole-number
    tempos (4 beats a bar assumed, `[NEEDS VERIFICATION]`): 1012's 90.967 s loop allows 95, 124 or 153 BPM, and
    track 13's 152.0 picks 153 (57.991 bars). 1095's 82.286 s allows 70, 105, 140 or 175; track 3's 143.6 picks 140
    (48.000 bars). 1100's 61.936 s allows 62, 93, 124, 155 or 186; track 23's 152.0 windows pick 155 (40.000 bars),
    which is also Tunebat's figure for "Warriors in Valour" (unread page, `[NEEDS VERIFICATION]`). 1057's 76.800 s
    allows 75 to 200 in steps of 25; track 11's 99.4 picks 100 (32.000 bars).
- **Loop repeat.** A soundtrack track plays the cue through its loop's end, then the loop again, so its key estimate a
  loop length apart should agree. The command scores, second by second after the loop's end, how often the tonic
  equals the one a loop earlier, and ranks that against every other loop length from 30 s:

  | Cue | Track | Repeats | Above other lengths | Rival track: repeats, above |
  |---|---|---|---|---|
  | 1087 | 55 | 1.00 | 0.98 | |
  | 1100 | 23 | 0.89 | 1.00 | 21: 1.00, 0.98 (its key barely moves) |
  | 1045 | 10 | 0.92 | 0.91 | |
  | 1057 | 11 | 0.66 | 0.90 | 21: 0.85, 0.40 |
  | 1012 | 13 | 0.71 | 0.83 | 14 ("-Night"): 0.31, 0.00 |
  | 1095 | 3 | 0.29 | 0.53 | |

  1087 is the clearest: track 55's segments from 100 s (G sharp minor, G, G sharp minor, D sharp minor) repeat those
  from 20 s, exactly the cue's 80-s loop. 1095's score says nothing either way: track 3's keys swing between G major
  and A minor every 10 s, mostly with weak margins. The rival rows come from the same command with the map row
  pointed at the other track.
- **1095 is the weakest match.** Its keys don't repeat on the loop (0.29, chance level), and a whole-bar tempo near
  any figure is likely when the loop allows one every 35 BPM; what is left is the title and the track's length, 171 s
  against the cue's intro and two loops, 172.7 s. Its by-ear check below decides it.
- **Titles.** "Royal Capital Grand Trad" for Sunlumeo Street; "Flight from the Mines" for the mine; "Traversing the
  Wastes", the overworld theme ([RPGFan](../raw-sources/rpgfan-metaphor-soundtrack-review-2026-12-05.md)), for the
  Main Road; "Warriors in Arms" and "Warriors in Valour", battle themes, for the two battle cues; "Soaring Towers" for
  1087's free dungeon, one of the dungeon titles the earlier finding listed. Which of the two battle cues plays which
  title rests on tempo and loop repeat alone `[NEEDS VERIFICATION]`.
- **Time alignment.** Soundtrack time is taken as cue time: the track list's offsets are whole seconds, so a track's
  start may sit up to about a second off the cue's `[NEEDS VERIFICATION]`. Keys come in 10-s windows, so that second
  doesn't move them; it does rule the soundtrack's beat times out, so no grid uses `first_beat_s`. Only the first pass
  (0 to the loop's end) is read; the mod folds later times back into the loop.
- **Keys.** Per 10-s segment before the loop's end: the segment's own key when its margin is at least 0.05, else the
  track's key, with runs of one key merged. 1045's segments are all weak but two, both A major, so it plays in A
  throughout. 1087 alternates G major and G sharp minor, a semitone apart: the key estimate may be reading a mode it
  has no profile for `[NEEDS VERIFICATION]` by ear.
- **First beat.** On a cue with no ACB row the grid starts on the loop start, a bar line if the loop is whole bars
  `[NEEDS VERIFICATION]`. The ACB rows keep sample 0 ([beat-grid finding](bgm-cue-beat-grid.md#evidence)).
- **1045 syncs at 17.980 bars.** The beat-grid rule wants whole bars within 0.01; 1045 is 0.020 off. With the matched
  track's tempo agreeing, a second source, the command allows 0.025: at 58 BPM the grid is then at most 0.08 beat
  (83 ms) off by the loop's end, and the mod restarts the grid at each loop.
- **Not matched.** 4017 (Sandstorm Barrens), 1058 (Royal Army Camp) and 1028 (Crystal Cavern) keep their ACB grid
  with no key: no title names those places, and track 10, the only mine title, repeats on 1045's loop, not 1028's
  (0.12, above 0.00). 1079 (Novelist's Study), 1041 and 1053 (fights on Dig sites #1 and #3), 1090 (battle results)
  and the scene cues have neither. Track 3 moves from 4017 to 1095 in
  [`bgm-cues-heard.json`](../../data/music/bgm-cues-heard.json).

## Steps

1. `dotnet run --project tools/Metaphor.BgmCues -c Release -v q` (.NET SDK 9.0.319, 2026-12-18, game folder from
   `METAPHOR_GAME_EXE`): writes `out/bgm-cues/bgm-cues.csv`.
2. For each session, `dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- music <session>/trail.txt --out
   captures/music-<n>.md` (sessions `2026-12-05 23.10.15`, `2026-12-06 16.30.37`, `2026-12-15 16.42.48`,
   `2026-12-15 21.22.13`, `2026-12-17 11.09.50` and `2026-12-17 14.59.17`, outside the repository, played with the
   Debug setting playthrough-probes on, on the build above): each cue's plays and fields.
3. `dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- soundtrack --analysis <export>/soundtrack-analysis.json`
   applies [`bgm-soundtrack-map.json`](../../data/music/bgm-soundtrack-map.json) to `data/music/bgm-tempo.json` and
   prints, per match, the whole-bar tempos, the row it made, and the loop-repeat figures in the table above.
   `--check` writes nothing and exits 1 when the committed table is stale.
4. **By ear, still to do.** With `field.landmarks` and `field.musicSync` on (`musicSync` is a testing setting, on in a
   by-ear session), stand still in free roam near a named exit and listen to five chimes in each place:

   | Place (chapter 1) | Cue | Beat | Key the chime takes |
   |---|---|---|---|
   | Grand Trad, Sunlumeo Street | 1012 | 153 BPM, from the soundtrack | B minor; F sharp from about 10 s and on and off after 40 s |
   | The mine: Northern Entrance, Dig sites #1 to #3, Storehouse | 1045 | 58 BPM, from the ACB | A throughout |
   | Main Road | 1095 | 140 BPM, from the soundtrack | A minor and G major, changing every 10 to 30 s |
   | Sandstorm Barrens | 4017 | 120 BPM, from the ACB | its own pitch (no key) |
   | Royal Army Camp | 1058 | 60 BPM, from the ACB | its own pitch |
   | Crystal Cavern | 1028 | 118 BPM, from the ACB | its own pitch |

   1. On the Main Road, listen hardest: its match is the weakest (see Evidence).
   2. Does each chime land on a beat, at the same place in the beat each time? If every chime is off by one amount,
      note it: the start trails or leads. If one of the soundtrack-derived tempos (Grand Trad, the Main Road) drifts
      further off each chime, the tempo is wrong: for Grand Trad, try the night theme's 124.
   3. Does the chime sit in the music's key, not against it? A chime that clashes in one stretch and fits in the
      next says the key times are off; one that clashes throughout says the match or the key is wrong.
   4. Stay past the loop (Grand Trad's whole cue is 91 s; the mine's loop is 74 s after an 8-s intro): does the beat
      and key hold after the jump back?
   5. Walk into a battle and back, then turn `musicSync` off: the chime goes back to every 2.5 seconds at its own
      pitch, and warnings (sight zones, Squad Battle in reach) sound at once either way.
