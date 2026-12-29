# Sound legend

Every sound the mod makes, in words: what it means, what it sounds like, when it plays and which setting controls it.
[Sound cues](sound-cues.md) is the short list of the one-shot sounds and how to turn them off; this page goes further
into the field's navigation sounds (the sonar, walls, route pings) and what changes between sound sets.

To hear them rather than read about them, open the mod's settings menu (`F2`), go to **Sounds and volume**, then
**Hear the sounds**. Moving to a row plays that sound and says what it means. Each row plays the sound your settings
use in the game now: your sound set, the sampled sounds, the wall sound, the sight zone sound and a missing sound
file all change what it plays, and the sonar's tips name the same sound.

Checked against the mod's code on 2026-11-30. Nothing here has been checked by ear for this page; the descriptions
come from how each sound is made. Where the code doesn't say, the page says so with `[NEEDS VERIFICATION]`.

## How the sounds are laid out

- Sounds come from the side the thing is on: left things in the left ear, right things in the right. The sonar is also
  higher in pitch for things above you and lower for things below, and quieter and duller the farther away.
- Three layers stay apart by pitch: the guidance beep is highest, the sonar sits below it, and the wall sounds sit
  lowest. The sonar gets quieter while the guidance beep or a route ping plays; the walls only under a route ping.
- The master volume is `soundCueVolume`. The sonar, guidance beep, wall tones, route pings and one-shot sounds each
  have their own volume under it, in [the settings reference](settings.md#sounds).
- `soundFiles` (on by default) plays the mod's generated sound sets from `data/sounds`. With it off, or when a file is
  missing, the mod plays plain tones instead.
- The sound set is `limits.field.soundSet`: 3 (the default), 1 or 2. It changes the sonar, wall pads, route pings and
  blocked bump as described below.
- `field.sampledSounds` (on by default) adds recorded sounds to set 3; see
  [sampled sounds](#sampled-sounds-set-3).

## Sampled sounds (set 3)

With `field.sampledSounds` on and sound set 3, five sounds are recorded ones from free CC0 sets (Kenney's Impact
Sounds and VSCO 2: Community Edition) instead of generated ones. Every other sound stays as set 3 has it, and each
sound still means the same thing. The objects keep set 3's bell-like hum, so they never sound like a pickup.

| Sound | Recorded sound |
|---|---|
| Ally hit (battle) | A dull, low punch. |
| Enemy hit (battle) | A bright, light metal plate hit. |
| Blocked bump | A soft, low thud. |
| Sonar: people | A soft, ringing marimba note. |
| Sonar: exits | A light wooden knock. |

The sonar and bump also need `soundFiles`. The credits are in `CREDITS.md`, and the licences in
`licenses/sampled-sounds/` in the mod folder. [NEEDS VERIFICATION by ear]

## The sonar: people, objects and exits

The sonar sounds up to 3 of the nearest things in the field at once, within 40 steps by default
(`limits.field.sonarRange`; the nearby list keeps its own range), and at most 2 of a kind by default
(`limits.field.sonarVoices`, `limits.field.sonarPerKind`). Each thing sounds once per loop of 3 seconds by default
(`limits.field.sonarLoop`), and exits only every second loop (`limits.field.sonarExitEvery`). With the sampled
sounds (`field.sampledSounds`, sound set 3), exits sound every loop, and one of the 3 is kept for the nearest exit in
range, so nearer people and objects can't crowd it out. The beat grid
(`field.sonarGrid`) instead gives each sound its own turn, one spacing apart, so a round is only as long as the
sounds in it. It is controlled by
`field.sonar`, and `limits.field.sonarMode` says when: 1 always (the default), 2 only while the sonar key is held, 0 off.
Its volume is `limits.cues.sonarVolume`; `limits.field.sonarPitch` shifts every sonar sound up or down by up to 6
semitones if it clashes with the music. People are only those you can talk to, never passers-by; the ringing is for awareness, and you go to someone with N, then Y.
Someone you have talked to stops sounding, which frees their place for the next nearest person. They sound again when
the objective changes or you enter the area again, loading a save included. Shopkeepers keep sounding, and everyone
stays in the nearby list. Objects include things to examine and chests you have opened. Things to pick up (`field.pickups`) and chests not yet
opened have their own voice (`field.pickupVoice`, on; `limits.field.pickupVoiceVolume`), so one beside people isn't lost
under them; with it off they sound as objects. They are heard from farther than the rest, 60 steps by default
(`limits.field.pickupRange`), fade more slowly, and the nearest one in range keeps one of the 3 places. With `field.openedChests` off the mod can't tell which chests are opened, so
every chest sounds as a pickup. Field enemies don't sound in the sonar: their one sound is the enemy pulse
([below](#enemies-in-the-field)).

Each kind has its own pitch, so you can tell people, objects, exits and pickups apart without looking:

| Kind | Sound set 1 | Sound set 2 | Sound set 3 (default) |
|---|---|---|---|
| People | A soft marimba (mallet) note, in the middle of the range (E4). | A steady, voice-like murmur, in the middle. | Two short marimba notes 200 ms apart, the second a little lighter, two octaves above the exits (E5). |
| Objects | A glockenspiel (bell) note, high and bright (B5), a little quieter than the others. | A gentle, crystalline shimmer, high. | A bell-like hum that swells in and out over one second with a slow flutter (3 Hz), an octave above the exits (E4). |
| Exits | A low, soft wooden pluck (E3). | A soft breeze of filtered air over a low tone, low. | One long, low plucked tone that rises slowly and rings for 1.8 seconds (E3), the lowest layer. |
| Pickups | Two quick bright notes a fifth apart, E6 then B6, on a hollow coin-like bar: the highest sonar voice. | A high glitter over a bright tone. | One soft, round drop that glides up an octave, E5 to E6, like a water drop: unlike the high, sharp see-saw of "enemy noticed you". |

Sets 1 and 3 share everything but the sonar, so set 3 differs from set 1 only in the layered sonar sounds. Set 3
is the default since 2026-11-30 (#1085); the code describes it as "for an A/B against set 1" (`tools/Metaphor.NavSounds/SetThreeRecipes.cs`).

In sets 1 and 3 each sonar note plays for `limits.field.sonarLength` (500 ms by default) with a soft fade in and out;
set 3's files play whole. [NEEDS VERIFICATION] whether set 3's sounds are heard in the order and spacing the code gives.

The sonar's first-time tips are spoken once, the first time each kind sounds. They say what the sound is and which key
holds the sonar.

The scan pulse (`field.scanPulse`, testing) plays the same kind sounds once each, on a press of `PageDown` or `LT` and
`RT` held then `X`: a ring goes out to the sonar's range over 2 seconds (`limits.field.scanPulseTime`), and each thing
pings as it is reached, so nearer things come first. An enemy pings with its enemy pulse, as loud as its pulse from
there, a drop with the wall-ahead sound and the objective with the guidance beep's note. At most 8 (`limits.field.scanPulsePings`), at least 0.3 seconds apart. `[NEEDS VERIFICATION]` by
ear.

## Walls and the edge of where you can walk

Controlled by `field.wallTones`; the volume is `limits.field.wallVolume` and the range, where a wall starts to sound,
`limits.field.wallRange` (about three steps by default). A wall tone is louder as the wall gets nearer and falls to
silent at the edge of the range.

`field.wallSound` picks what they sound like:

- **tone** (the other choice): one warm, steady pad for each side that has a wall near, in the direction of the wall. The
  pitch tells ahead from behind, which stereo alone can't: highest ahead (C4), lower to the left and right (G3), lowest
  behind (C3). In sound set 2 each pad is higher (a major third up, as the code builds it).
- **noise** (the default): a quiet, pitchless hum of low noise, between about 110 and 220 Hz, on the nearest two walls only.
  With no pitch it can't clash with the music's key. [NEEDS VERIFICATION] by ear, as the code itself notes.
- **pad** (in testing): a soft, breathy chord-like voice on the nearest two walls only, at the tones' level, about 2 dB under the noise. Its
  pitch is low, highest ahead (A3), lower left and right (E3), lowest behind (A2), with a breath of air on top; with
  `field.behindMuffle` on, a wall behind loses that air and sounds duller than one ahead.

## Route pings

With `field.routePings` (on by default; sounds from `soundFiles`): after you step to a place in the nearby list, one struck
ping from the way to go. Its volume is `limits.field.routePingVolume`.

- **Straight:** two quick high notes, from straight ahead.
- **The way bends:** two rising notes, from the next corner.
- **No path:** one low note, from the place itself.

Set 1's pings are bright and struck; set 2's are hollow. [NEEDS VERIFICATION] exact note pitches; the code gives the
three patterns in `RoutePings.Steps`.

## Guidance beep

With `field.guidance`, a short repeating beep toward the thing you asked the mod to guide you to. It comes from the
side the thing is on, higher straight ahead (A5) and an octave lower straight behind (A4), and repeats faster as you
get closer. Its volume is `limits.cues.guidanceVolume`.

## Enemies in the field

With `field.enemyAwareness`, from the side the enemy is on, each with its own setting under `sounds`:

- **Enemy noticed** (`sounds.enemyNoticed`, off unless you turn it on): two notes see-sawing twice, high-low-high-low,
  like a short siren. The mod also says "Enemy noticed you", sound or not. With `soundFiles` on in sound set 1 or 3 they are high, clear pings (B7 and F7,
  above the music); in set 2 they are plain notes. An enemy that goes straight into an attack plays nothing: the game
  sounds its own attack.
- **Enemy gave up** (`sounds.enemyGaveUp`, off unless you turn it on): three notes falling, gentler than the notice. With `soundFiles` on in sound
  set 1 or 3 the notes are high, soft marimba strokes (G7, D#7, C7, above the music) that ring into each other and
  slide down a minor third across the whole cue, like falling away; in set 2 they are lower plain notes.

With `field.strikeReach`, from the side the enemy is on:

- **Strike in reach** (`sounds.strikeInReach`, off unless you turn it on): three quick high notes climbing an octave,
  once when a field enemy comes within reach of your strike in front of you. Attack then and the first strike lands. It
  plays again only after the enemy has left your reach. With `soundFiles` on in sound set 1 or 3 the notes are bright
  bell strokes; in set 2 they are plain notes.

With `field.squadBattleCue` (testing), from the side the enemy is on:

- **Squad Battle in reach** (`sounds.squadBattleInReach`): a low note twice, then a fifth up, like a short horn call,
  once when a field enemy comes close enough to start a Squad Battle with the engage button (Y on the pad), on any
  side, stunned or not. It is far lower than the strike bell. It plays again only after the enemy has moved away. The
  distance is `limits.field.squadBattleReach` (400 by default, a guess inside every engage logged so far). With
  `soundFiles` on in sound set 1 or 3 it is a brassy call; in set 2 plain notes.

With `field.sightZones`, from the side the enemy is on:

- **Enemy pulse**: every field enemy within 30 steps pulses from where it stands, so you know where enemies are
  without looking. It is the one sound an enemy makes. Up to 3 pulse at once, the nearest, as the sonar plays up to 3 things.
  - An enemy that can't see you pulses slowly, once every 1.2 seconds, louder the nearer it is.
  - An enemy that can see you pulses about twice as loud and almost twice as fast, once every 0.7 seconds, and
    takes one of the 3 places first. It sees you when you're inside what it can see with no wall between you, or once
    it has noticed or is attacking you. A stunned enemy never sees you, so a slow pulse close by means you can sneak
    up for the first strike.
  - An enemy on another floor (more than `limits.field.sightZoneHeight` above or below you) doesn't pulse.

  Its volume follows `sonarVolume`; with `soundFiles` off it is a plain tone. `field.sightZoneSound` picks the sound
  each pulse plays (its first 0.4 seconds), all about as audible as each other. `[NEEDS VERIFICATION]` by ear for all
  but the marimba, approved from a sound file on 2026-12-28:
  - **marimba** (the default): two soft wooden notes falling a minor third, A3 then F#3, 0.17 seconds apart, like
    a marimba's bar being struck.
  - **pulse**: a soft mid tone, G4, that swells in and out.
  - **hum**: a smooth, steady pair of high pure tones (E7 and A7, about 2.6 and 3.5 kHz, above most of
    the music) with a slow shimmer and no noise, a little louder to the ear than the others.
  - **thump**: a muted low double thump, like a slow heartbeat.
  - **swell**: a breathy rush around 700 Hz over a soft D major chord (D4, F#4, A4, D5), so it has a
    pitch and doesn't read as plain noise, rising as it plays.
  - **sizzle**: the first sound, dense short bursts of noise, like crackling.

## Blocked bump

With `field.blockedBump`: a short low thud when you hold a move key or the left stick for 0.4 seconds
without moving, at most once a second until you move again. Set 2's thud is made at a slightly different pitch and length; [NEEDS VERIFICATION] how it sounds different.

## Battle sounds

Played just before the damage number is read (`sounds.allyHit`, `sounds.enemyHit`, each with `on` and `volume`):

- **Ally hit:** two low notes falling, a descending fifth (A4 then D4), like "uh-oh".
- **Enemy hit:** two high notes rising, a rising fifth (A5 then E6), shorter and brighter.
- **Placed hit:** with `speech.battleHitSpeech` set to numbers or both, the hit sound comes from left to right
  by which enemy or party member was hit. With `speech.battleActionLines` on, every action line with damage plays it first, one
  per target, 0.15 seconds apart; an attack on more than three plays the first, middle and last.

**Hit results (testing):** with `speech.battleHitSounds` on and `speech.battleHitResult` set to sounds or both, each
action line plays one more short sound, 0.3 seconds after its last hit sound (at once for an action with no hit sound),
for the action's most notable result (`sounds.hitWeak`, `sounds.hitCritical`, `sounds.hitNulled`, `sounds.hitResist`,
`sounds.hitMissed`). The most notable is weak, then critical, nulled, resist and missed:

- **Weak:** C6 leaping an octave to C7 and held, the brightest single rise.
- **Critical:** C7 and E7 trilled twice, then G7: the highest sound and the only trill.
- **Nulled:** one low G3, flat and cut short: the only single note.
- **Resist:** the weak leap made small and low, G4 to C5.
- **Missed:** eight quick steps falling two octaves, a swoop with no note to hold on to.

Set to sounds, a result's words are left out when the sound says them all: every target came to that one result.
Otherwise, and for a result the mod can't name ("no damage"), the words stay. Repel and drain have no sound yet: the
mod doesn't read them from a hit.

The rule of thumb: low and falling is bad news for you, high and rising is good news.

## Mark

The mark key (`F8`, or LT and RT held, then Menu, for a second) writes a marker to the report log and plays two short, high
clicks on one note. Setting: `sounds.mark`.

## New archetype

When a party member gains an archetype, with `speech.newArchetype` on, the mod plays C5, E5 and G5 climbed quickly, a
short breath, then C6 (`sounds.newArchetype`), then says "New archetype" and its name. It is the only sound that climbs
a major chord, and it sits in the middle, below the strike-in-reach climb. Several archetypes or members gained at once
play it once.

## Lines not spoken

Two short rings, like an old telephone, a little over half a second in all (`sounds.linesNotSpoken`, on by default). It
means NVDA takes the mod's lines but isn't speaking them, most likely because its sleep mode is on in the
game window. To turn sleep mode off, press `NVDA+Shift+S` in the game window (`NVDA+Shift+Z` on the laptop layout).
More in [troubleshooting](../how-to/troubleshoot.md#two-rings-and-no-speech).

It plays anywhere in the game, in menus and scenes too, after three long lines running that NVDA took and never began to
speak. A line you stopped, or pressed something within a second of, doesn't count. While lines
still go unspoken it plays again, at most once a minute, and it stops once speech is back. It works only with NVDA, and only in versions that can tell the mod
whether they are speaking. It needs to have heard NVDA speak at least once since the game started.
`[NEEDS VERIFICATION]` by ear.

## Nothing to describe

One short, dull knock, under a tenth of a second and less than half as loud as the mod's other one-shot sounds
(`sounds.nothingToRead`, on by default). You pressed the details key (`F3`, or `R3` on the pad) in a scene or movie, and
there is nothing to read for this part. It also answers in a conversation, while its window is open. A movie doesn't
pause for it. It doesn't play while you walk or in a menu. Outside a conversation it stops answering two minutes after
the scene's last line or described moment. `[NEEDS VERIFICATION]` by ear.

## Not described

Landmark chimes (`field.landmarks`, a soft round bell) and turn pings (`limits.field.turnPingDegrees`: a sound that
repeats when the camera turns far enough) exist in the code; their wording is `[NEEDS VERIFICATION]` here.
