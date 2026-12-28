# Battle earcons, menu spearcons, the sound gallery, a scan pulse and rumble: research before building

For [#2283](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2283) and its children #2284 to #2288. The
maintainer asked on 2026-12-19 for research first; nothing in the first round was built, and the rumble round 2
section says what #2288 built. Each section gives the evidence, what other
games do, a recommendation, the risks and what to check by ear.

> **Since [#2458](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2458) (2026-12-21)** the sonar's enemy
> hiss is gone: an enemy sounds only as the enemy drone (a held sound since #2487). Mentions of
> the hiss and the enemy pulse below describe the mod as it was then.

Sources, cited by key:

- **AM**: [auditory menus](../../raw-sources/auditory-menus-spearcons-spindex-2026-12-19.md)
- **GC**: [games' scan cues, glossaries and haptics](../../raw-sources/game-audio-cues-scan-and-haptics-2026-12-19.md)
- **CO**: [the exe's controller-output imports](../../raw-sources/controller-output-imports-2026-12-19.md)
- **AD**: [auditory display and sonification](../../raw-sources/auditory-display-sonification-2026-11-29.md)
- **XI**: [XInputSetState](../../raw-sources/xinput-set-state-2026-12-09.md)
- **RF**: [the rumble pipeline finding](../../findings/pad-rumble-pipeline-static.md)
- **T2**: [TLOU2's option lists](../../raw-sources/tlou2-accessibility-options-2026-11-21.md)
- **PH**: [pad haptics APIs: SDL, Steam Input, DualSense, Switch Pro](../../raw-sources/pad-haptics-apis-2026-12-19.md)
- **HB**: [haptic cues for blind users](../../raw-sources/haptics-for-blind-players-2026-12-19.md)

The three ICAD papers that first reported spearcons' results (2006, 2007, 2008) couldn't be fetched, and the 2013
Human Factors paper is paywalled. Their results appear here only as Jeon and Walker (2011) report them (AM 1).

## Summary

| Child | Recommendation | Priority |
|---|---|---|
| #2284 battle earcons | Build, small: a short suffix on the existing placed hit sound for critical, weak, resist, missed and nulled. Repel and drain only after the hit reads show them | First |
| #2285 menu spearcons | Defer. Try a spindex-style first-letter cue in long sorted lists before spearcons | Last |
| #2286 sound gallery | Mostly built already ("Hear the sounds", #906, #651). Narrow it to adding each new cue, a rumble row and an optional practice quiz | With each new cue |
| #2287 scan pulse | Build: one press sends a ring outward; each thing pings when the ring reaches it, from its direction, with the sonar's timbres | Second |
| #2288 rumble cues | Build on #915's motors, for proximity alerts (a drop, an edge) only. Not the beacon's side until a by-hand check shows people can feel which grip | Third |

## What the mod has today

- **Sonar:** continuous sounds for up to the 3 nearest people, objects and exits (at most 2 of a kind), with set timbres
  per kind, louder when near, pitch for height, `sonarGrid` turns, and always, held or off modes.
- **Enemies, pickups:** sight-zone pulses, the enemy hiss and the pickup chime.
- **Guidance:** the guidance beep, route pings, landmark chimes with `musicSync`.
- **Walls and walking:** wall tones, the blocked bump, side-path and dead-end cues, and the drop, edge and stairs
  callouts (spoken).
- **Battle:** the placed ally- and enemy-hit sounds, then words: "critical", "weak", "resist" (`battleHitStyle`) and
  "missed", "nulled" (`HitWords`).
- **Rumble:** the blocked-bump rumble (`bumpRumble`, testing), driven by the mod's own `XInputSetState` call (RF).
- **Gallery:** "Hear the sounds" in the F2 menu, a row per cue that plays it and says what it means.

The sound palette research set the rules all of this follows ([sound palette
research](sound-palette-research.md#principles)): timbre and rhythm say what kind, few sounds at once, onsets at least
300 ms apart, and one property per meaning.

**Speech load** ([#1462](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1462), first session report,
2026-12-04, 37 minutes): battle lines were heard in full 25% of the time, with a 14.2 s estimated longest backlog.
Menu lines were heard in full 3% of the time, mostly because the player scrolled past them, as expected. The speaking
rate measured was 77 ms per character. So battle is where words cost the most, and menus already lose most of their
words to scrolling.

## Battle earcons (#2284)

**Evidence.**

- Earcons are learnable with structure and practice. Brewster et al. (1996) reached 90% after five minutes of
  self-training in a hierarchy (AM 1).
- They are slower to learn than speech-based cues. Dingler et al. (2008): "earcons are much more difficult to learn";
  Palladino and Walker (2007): spearcons learn significantly faster (AM 1).
- Concurrent earcons fail fast: about 70% correct with one earcon, about 30% with four (AD 1).
- Distinct timbres and rhythms work better than pitch alone, and musical timbres beat simple tones (AD 2; AM 1).

The set here is small (five or six results), recurs hundreds of times a session and appears in a fixed spot after the
hit sound. That is the case earcons suit; arbitrary meanings in a large set are not.

**Other games.**

- Street Fighter 6 has a distance-to-opponent sound (GC 6). Whether it also has a sound per hit height (high, mid,
  low), as press coverage that wasn't used says, is `[NEEDS VERIFICATION]` against Capcom's manual.
- Grounded has distinct sounds for a miss, a hit and a kill (GC 2).
- The Last of Us Part II has combat audio cues for hits (T2).

**Recommendation.**

- **Design:** keep the placed ally and enemy hit sounds (they say who). Add a short suffix of 250 ms or less, onset at
  least 300 ms after the hit sound (AD 1 staggers concurrent earcons by 300 ms; applying it to
  a sequence is our extension), one per result:
  - critical: a sharp double accent;
  - weak: a bright upward flick;
  - resist: the same flick, muffled;
  - missed: a hollow whoosh, no pitch;
  - nulled: a dull stop, no pitch.

  These are directions for the generator (ADR 0030), not final sounds. Keep the existing rule: high and rising is
  good for you, low and falling is bad. Repel and drain aren't among the results the mod reads today (`HitWords`
  reads critical, weak, resist, missed, nulled and an unconfirmed "no damage" kind); add them only once a hit read
  shows them `[NEEDS VERIFICATION]`.
- **Setting:** `battleHitResult` with words, sounds or both. Both is the default while it's testing, so the words teach
  the sounds; sounds alone drops the words. It is a testing setting, default off as the issue asks.
- **Pad binding:** none needed; there is no new action.
- **Speech load:** "weak", "critical" and "resist" are 4 to 8 characters plus a comma, about 0.4 to 0.7 s each at
  77 ms per character. A four-target action line with two results saves around a second. The action line's numbers
  stay spoken.
- **Gallery:** each result gets a "Hear the sounds" row (the test that every `Cue` has an entry enforces this).

**Risks.** Battle is the busiest place for sound. Several targets already play up to three placed hit sounds 0.15 s
apart ([sound legend](../../players/reference/sound-legend.md#battle-sounds)), so a suffix per target could pile
up. Play one suffix per action line, the most notable result (weak or critical first), and leave the rest to words. The game's own hit sounds may mask a short suffix.

**Check by ear.** After 10 minutes of fights, can the player name each result from the sound alone? Does a suffix
blur into the game's hit sounds or the next line? Does "sounds" mode make battles feel faster?

## Menu spearcons (#2285)

**Evidence.**

- In the original lab studies, adding spearcons to text-to-speech made menu navigation faster and more accurate than
  speech alone, auditory icons or earcons (Walker et al. 2006). The time to the target with spearcons and speech beat
  speech alone, even though the total sound was longer (Palladino and Walker 2008). Both are reported in AM 1.
- Walker et al. (2013), five experiments: spearcons beat other cues on efficiency, accuracy and learning (AM 3, abstract
  only).
- Not every study agrees. In a dual-task song-list search, speech alone was fastest (28.2 s). Spearcon + speech was
  only marginally better than no sound, and people preferred the spindex conditions (AM 2).
- Experienced blind users already understand speech 1.6 to 2.5 times faster than sighted users, and fast speech helps
  them in menus (AM 1).
- The 2011 spindex experiments found visually impaired participants faster and happier with a first-letter cue than
  with speech alone (AM 1).
- Most spearcon studies tested sighted undergraduates.

**Other games.** None found that uses spearcons. Screen readers' own behaviour, where speech is cut on each move, is
what players of this mod already have.

**Technical.**

- With NVDA or JAWS, the mod hands text to the screen reader through Prism and gets no audio back.
- Prism has `speak_to_memory` with an audio callback
  ([Prism progress source](../../raw-sources/prism-speech-progress-2026-12-03.md)), but which backends support it is
  `[NEEDS VERIFICATION]`; likely only the Windows voices.
- So a spearcon would come from a Windows voice rendered to memory, then time-compressed with the pitch kept. The
  method is logarithmic compression, which squeezes long phrases more than short ones, which otherwise "sound more
  like clicks" (AM 2). The ratio is not given.
- It plays in a second voice beside the player's screen reader. Each row's text needs rendering ahead of the scroll,
  for example the whole list when it opens.

**Recommendation.** Defer. Our menu speech is already cut by each scroll (3% heard in full), and interrupted speech
already starts with the item's first syllable. The evidence for spearcons over fast speech for experienced screen
reader users is weak. If long lists (items, skills, quests) prove slow by ear, try a spindex first: a short spoken
first letter, quieter after the first item of each letter (the attenuated design, AM 1, AM 2). That works only in
sorted lists. Spearcons come after it, as a testing setting `menuSpearcons`, prepended in lists over about 20 rows.
There is no pad binding (no new action). The speech load gain is the rough part of a search: skipping past rows
without waiting for words.

**Risks.**

- A Windows voice beside NVDA sounds different from the player's voice.
- Rendering adds latency and memory.
- Game item names are localised, so the voice must match the game's language.
- The gain may be nothing for fast screen reader users (AM 2).

**Check by ear.** Time finding a named item in a 40-row list with speech alone, a spindex and spearcons.

## The sound gallery (#2286)

**Evidence.** Earcons need learning (AD 3; AM 1). Learning studies trained people until they identified every cue
(AM 1), and practice improved navigation with beacons (AD 5).

**Other games.**

- The Last of Us Part II's audio cue glossary lets players "Browse and listen" at any time (GC 1).
- Forza Motorsport has "a preview of each audio cue" with descriptions and calls the learning curve out (GC 5).
- Coswars, credited for our page's idea (`SoundLibrary`).

**Recommendation.** It exists: F2, Sounds and volume, Hear the sounds plays every `Cue` and every field navigation
sound, with its meaning, as the current settings play it. So #2286 narrows to:

- a row for each cue as it lands (earcons, the scan pulse);
- a row that plays each rumble pattern on the pad;
- optionally, a practice quiz that plays a random cue and asks which it was, scored, since practice is what the studies
  used. It would be a testing setting, default off.

It needs no new pad binding: F2 already has its chord (LT and RT, then View).

**Risks.** The list grows long. Group the rows by family (battle, field, walls, route) if it passes about 30.

**Check by ear.** Does the player find a cue's meaning in the gallery faster than in the sound legend page?

## The scan pulse (#2287)

**Evidence.**

- Few sounds at once and onsets 300 ms or more apart (AD 1).
- Spatial position helps tell concurrent sounds apart (AD 1).
- Beacon navigation improves with practice (AD 5).

**Other games.**

- The Last of Us Part II's enhanced listen mode "Send[s] out a scan triggering audio cues at the target's location". It
  scans items and enemies on separate buttons, uses pitch for height, and has a range of 10 to 30 m and a scan time of
  1 to 5 s "to reach its maximum distance" (GC 1). That the scan time makes nearer targets ping first is our reading,
  not their words `[NEEDS VERIFICATION]`.
- Navigation assistance then turns the player to "the most recently scanned item or enemy" (GC 1).
- Assassin's Creed Valhalla's Odin's Sight is a "quick scan" with a spatial cue per item. Gears 5's Fabricator Ping
  rises in volume and rate as you near the fabricator (GC 2).

**Recommendation.**

- **Design:** one press sends a ring outward over about 2 s to `field.nearbyRadius`. Each thing pings once when the
  ring reaches it, so distance becomes delay, from its direction (HRTF or pan), with the sonar's timbre for its kind,
  pitch for height (as `heightPan`) and the enemy hiss for enemies.
  - Drops and edges ping from their nearest point, with the wall timbre.
  - Cap it at about 8 pings, nudging any two that would start within 300 ms (the `sonarGrid` rule).
  - The continuous sonar ducks during the scan.
  - Afterwards, the guidance key steers to the last thing scanned, as TLOU2's L3 does.
- **Setting:** `scanPulse`, testing, default off, with its range and scan time in `limits`, as TLOU2 has.
- **Pad binding:** a new action, so it needs a key and a pad chord. Pick a free chord against the binding table.
- **Speech load:** it gives the overview the nearby list now speaks item by item, in 2 s of sound and no words.

**Risks.**

- It overlaps the continuous sonar and its held mode. If players choose the scan, the sonar's always mode may be best
  left off.
- More than 8 things in a crowded town turns the scan into noise; the cap and the kind priority matter.
- Height pitch and kind timbre can clash.

**Check by ear.** In a town, a dungeon and a corridor, after one scan, can the player point to the nearest door,
person and drop? How long a scan is comfortable?

## Rumble cues (#2288)

**Evidence.**

- XAG 103 and XAG 110 say haptics are never the only channel. XAG 110 and the Game Accessibility Guidelines ask for
  an off switch and an intensity setting, and the latter for a control per kind of haptic (GC 2 to 4). Rumble can
  cause pain or discomfort (GC 2 to 4).
- The two XInput motors differ: "The left motor is the low-frequency rumble motor. The right motor is the
  high-frequency rumble motor" (XI). So left and right differ in feel, not only in place.
- Two searches found no study on whether players can tell which grip of a gamepad is vibrating (GC, header). Whether
  they can is `[NEEDS VERIFICATION]`.

**Other games.**

- The Last of Us Part II's ledge guard gives "audio and vibration feedback" near deadly ledges.
- Its combat vibration cues mark incoming melee, aiming at an enemy and landing a shot (GC 1).
- Street Fighter 6's vibration echoes audio cues (GC 6).

None of these signals direction by motor.

**Technical feasibility.**

- **What the game imports.** It imports only `XINPUT1_4.dll` ordinals 2 and 3 (`XInputGetState`,
  `XInputSetState`) for pads, and no DirectInput, HID, GameInput or Windows.Gaming input (CO).
- **The game's own call.** Its one `XInputSetState` call is at `0x11bc4c19` in `.text1` (CO; RF), off-limits under
  the rules, so it can't be hooked or read.
- **The mod's own call.** The mod already sets the motors itself from the same DLL (`XInputMotors`, #915), with no
  game code touched. That is the route to use.
- **Fighting the game.** Whether the game writes the motors only when it rumbles, or every frame (which would cut a
  mod pulse short), can't be read statically: that call is in `.text1` (RF) `[NEEDS VERIFICATION]` by hand.
- **Watching the game's rumble.** Seeing when the game rumbles, to hold a mod pulse back, would need a detour on the
  `.ecode` wrappers `0x7b5b00` and `0x7b5b40` (RF). They are real bodies that end in a jump to a `.text1` stub, not
  jump stubs themselves. Whether such a detour is allowed under the `.text1` rule is the maintainer's call, so this
  research stops there. It would also miss presets that go straight to `.text1` (RF).
- **Steam Input.** The exe holds the string `SteamInput006`, but no analysed code refers to it (CO). Whether the game
  rumbles through Steam Input, and whether the mod's XInput pulse reaches a pad through Steam Input, is
  `[NEEDS VERIFICATION]` (RF's in-game check 1).
- **Other pads.** A PlayStation or Switch pad without Steam Input gets no XInput rumble at all
  ([pad support options](../../findings/pad-support-playstation-switch-options.md)).
- **The game's setting.** The game's Controller Vibration setting doesn't gate the mod's call (`bumpRumble`'s
  description), so the mod needs its own off switch and strength.

**Recommendation.**

- **Proximity alerts first.** Use rumble for short proximity alerts, alongside sound (never alone):
  - a soft low pulse once as you come within about two steps of a drop or an unwalkable edge, like TLOU2's ledge
    guard;
  - the blocked bump as now.
- **Beacon side last.** Leave the beacon's side for last. First check by hand whether players tell the left grip from
  the right on their pad. If they can't, encode side by rhythm (one pulse left, two right) or drop it.
- **Only where the game is quiet.** Play rumble only in free roam, where the game rarely rumbles. Battle phases and
  cutscenes are where it does (RF).
- **Settings:** one `rumble` master with a strength in `limits` (XAG 110), plus a switch per cue (`bumpRumble`,
  `dropRumble`, `beaconRumble`), all testing and default off.
- **Pad binding:** none (no new action).
- **Speech load:** a felt pulse near a drop can stand in for "Drop ahead" for a player who knows it. Keep the words as
  a setting.

**Risks.**

- The game's own writes may cut the mod's pulses.
- Steam Input may drop the pulses.
- Players with pain or sensory-processing conditions need it off by default (GC 3, 4).

**Check by hand and ear.**

1. RF's check 1: is `bumpRumble` felt with Steam Input on and off, and does a battle start's rumble still come?
2. Hold a 120 ms pulse on the left motor only, then on the right only, ten times in random order. Can the player name
   the side?
3. Near a drop, does the pulse arrive before the spoken callout, and is it welcome or annoying after 10 minutes?

## Rumble round 2: HD rumble and haptics (#2288)

The maintainer decided on 2026-12-19 that the game itself doesn't use rumble, so the mod's pulses aren't fought, and
asked to look past two-motor alerts to HD rumble and voice-coil haptics. The beacon's side stays open for a hand test.

**What a PC mod can drive, per pad.**

| Pad | Route | Verdict |
|---|---|---|
| Xbox-style (XInput) | `XInputSetState`, the mod's `XInputMotors` (#915; XI) | **Works now.** Two motors, low (left) and high (right) frequency, speed only |
| DualSense, USB | Audio haptics: the pad shows up as a 4-channel audio device, channels 3 and 4 drive the voice coils, written with WASAPI (PH, a community demo; no Sony spec) | **Feasible, not built.** Rich (any waveform), but needs exclusive audio output to the pad and a library; and the game sees the pad only through Steam Input or another XInput layer (CO) |
| DualSense, USB or Bluetooth | HID output report with "rumble emulation" bytes, as SDL does (PH); this turns the audio haptics off | Feasible through SDL, but only two values, so no gain over XInput; whether it clashes with Steam Input holding the same pad is `[NEEDS VERIFICATION]` |
| DualSense, Bluetooth | Audio haptics | **Not on Windows**: its Bluetooth stack doesn't carry Sony's audio link (PH, secondary) `[NEEDS VERIFICATION]` |
| Switch Pro | HD rumble through HID: four bytes per actuator, frequency and amplitude per band (PH, dekuNukem); refreshed every 50 ms (PH, SDL) | Feasible in principle; SDL exposes it only as two motors at fixed frequencies, so frequency control needs our own HID writes |
| Any pad through Steam Input | The game's own Steam Input session; `TriggerVibration` is two motors, and haptic pulses are for Steam Controllers and the Deck only (PH) | **Don't use it.** The mod would act through the game's Steam API, and nothing gains over XInput. Whether Steam Input passes the mod's XInput rumble on to a PlayStation or Switch pad is `[NEEDS VERIFICATION]` by hand, and is the most useful check |

**Libraries under GPL-3.0-compatible licences.**

- **SDL 3** (zlib licence): two-motor rumble on Xbox, PlayStation and Switch pads; trigger motors on Xbox One pads only;
  raw effect packets (`SDL_SendGamepadEffect`) with no documented meaning (PH). It drives a DualSense through
  rumble emulation, not the voice coils' audio, and a Switch Pro at fixed frequencies. So SDL gives more pads
  two-motor rumble, not HD feel, and it is a native DLL to ship and pin (ADR 0005).
- **WASAPI** is part of Windows; writing 4-channel audio to the DualSense needs no library, though NAudio would wrap
  it ([MIT](../../raw-sources/music-beat-loopback-and-libraries-2026-12-05.md)). No code was borrowed; the demo gist
  shows no licence, so only its finding (channels 3 and 4) is used, credited by name if built.
- Nothing was added to the mod in this round.

**Research on blind and low-vision players.**

- Tactons build messages from frequency, amplitude, duration, rhythm and location (HB 1). In the first study of them,
  rhythm was the best recognised (93%) and roughness 80% (HB 2, `[NEEDS VERIFICATION]`: from a summary).
- Blind users placed objects less accurately from vibration than from skin stretch (60.6% vs 77.8% for moving
  objects), though some preferred vibration (HB 3). So vibration suits "something is here" better than "exactly where".
- VI-Tennis paired audio with vibration for timing cues (serve, return) for blind children (HB 4, unverified).
- No study tests gamepad rumble patterns or which grip vibrates (HB).

So: tell cues apart by **rhythm** (count and spacing of pulses) first, then by motor (low thump vs high buzz), and
avoid fine steps of strength or side as the only difference.

**Recommendation: the feedback map.**

| Feedback | Pattern | Two motors | Richer (DualSense audio, Switch HD) |
|---|---|---|---|
| Drop ahead | One low thump, once per approach | **Built** (testing) | A falling sweep |
| High drop | Two harder thumps | **Built** (testing) | A deeper, longer sweep |
| Edge, no floor below | One short high buzz | **Built** (testing) | A thin rattle |
| Blocked bump | One short low thump | Built (#915) | A sharp knock |
| Beacon "heartbeat" | Pulse rate rises as the target nears | **Built** (testing, #2296); the rate steps wait for a hand test | Pitch rises too |
| Stairs underfoot | A light tick per step | Later; needs a step signal | Texture per step, the best fit for HD |
| Hit confirmations in battle | One tick landed, two for a critical | Later, with the battle earcons (#2284) | Per-element texture |
| Scan pulse echoes (#2287) | A tick as the ring reaches each thing | With the scan pulse | Pitch by kind |
| Beacon side | Left or right motor | Only if the hand test passes (2026-12-19 note above) | Same |

Every cue stays alongside its sound or words, never instead (XAG 103), behind the rumble switch, strength and its own
switch, all testing and default off.

**What was built (#2288).** Drop, high-drop and edge pulses with the spoken drop callouts, through the mod's own XInput
call, touching no game code; a `field.rumble` switch over every rumble cue, a `field.rumbleStrength` limit and a
`field.dropRumble` switch, all testing and default off; and four rumble rows at the end of "Hear the sounds". HD rumble
and DualSense haptics wait for the hand check of Steam Input (#2295).

**The beacon heartbeat (#2296).** One soft low beat (`0x3000` on the low motor for 100 ms) beside the guidance beep, its
rate by the ground distance to the target in three bands, each twice the last's rate: every 2.4 s beyond the nearby
list's radius (30 steps, where the beep's own gap stops growing), 1.2 s within it, 0.6 s within 10 steps (about a
second and a half's run). Rhythm, not strength, carries the distance, and doubling steps are the coarsest that still
quicken; whether a player tells three apart on a stock pad is `[NEEDS VERIFICATION]` by hand. Even near, each beat has
half a second of stillness after it. The beat yields to the alerts: `RumblePulse` drops it during a drop, edge or bump
pulse and for 300 ms after, and an alert during a beat replaces it. A `field.beaconRumble` switch, testing and default
off, under `field.rumble`; a "Rumble: guidance heartbeat" row plays two far beats, two mid and three near.

## Open questions to grill

1. Battle earcons: one suffix per action line (the most notable result), or one per target?
2. Scan pulse vs the continuous sonar: should a player with the scan keep the sonar always on, or should held mode
   become "tap to scan"?
3. Rumble for the beacon's side: worth a by-hand test now, or drop it in favour of drop and edge pulses only?
4. Spearcons: close #2285 as deferred, or keep it open for the spindex experiment?
