# Sound cues

The mod plays a few short sounds of its own, so you know what happened before the screen reader finishes a sentence.
Most last less than a fifth of a second, and all play alongside your screen reader's speech. This page lists every
sound and what it means.

Heard in the game on 2026-11-29, except the strike-in-reach, Squad Battle, side path, dead end, hit result, new
archetype, lines not spoken and nothing to describe cues and the sonar's pickup voice, which aren't heard yet.

## The sounds

| Sound | What it means | What it sounds like |
|---|---|---|
| Ally hit | Someone in your party was hit. It plays just before the damage number is read. | Two low notes going down, like "uh-oh". |
| Enemy hit | An enemy was hit. It plays just before the damage number is read. | Two high notes going up, quicker and brighter. |
| Placed hit (`battleHitSpeech` numbers or both, or `battleActionLines`) | Which enemy or party member a hit was on, when hits say only their number, or both the summary and the sound. With one line per action, it plays before each line with damage: one per target hit, at most three (the first, middle and last). | The ally or enemy hit sound, from the left for the first enemy or party member through to the right for the last. |
| Hit result (testing: `battleHitSounds`, with `battleHitResult` set to sounds or both) | What an action came to, its most notable result only: weak, then critical, nulled, resist, missed. It plays 0.3 seconds after the action line's last hit sound. With sounds, the result's words are left out when every target came to it. | Weak: a note leaping an octave up, held. Critical: a very high quick trill, then higher. Nulled: one low flat note. Resist: the weak leap, small and low. Missed: a quick swoop down. See the [sound legend](sound-legend.md#battle-sounds). |
| Guidance beep | The way to what you asked the mod to guide you to in the field ([keys](keys-and-speech.md#in-the-field)). | A short beep that repeats: from the side the thing is on, high ahead and low behind, about once a second far away and five times a second close. |
| Sonar (`sonar`) | Up to the 3 nearest people, objects, exits and pickups in the field, at most 2 of a kind, within `limits.field.sonarRange` (40 steps), or `limits.field.pickupRange` (60 steps) for pickups, the nearest of which keeps a place. | Continuous steady sounds fixed to each thing's side (`field.sonarMode`: `1` always on, `2` while `Z` or `LB` with `X` is held, `0` off): with `soundFiles`, a mallet note for people you can talk to (never passers-by; someone you have talked to goes quiet until the story moves on or you enter the area again, except shopkeepers, and stays in the nearby list), a bell for objects, a plucked string for exits and two quick bright coin-like notes for things to pick up and chests not yet opened (`pickupVoice`; in sound set `3` one soft drop gliding up an octave), in sound set `1`, or set `3` by default (set `2` has the earlier murmur, shimmer and draft), quieter and duller farther away, higher above you and lower below, silent on another floor (more than 600 units up or down) save the exit the guide leads to, ducked under the guidance beep and route pings. Field enemies have their pulse instead (below). |
| Scan pulse (testing: `scanPulse`) | One press of `PageDown`, or `LT` and `RT` held then `X`, in the field: what is around you, within the sonar's range, nearer things first. At most 8 pings: the objective always, then the nearest of each kind, then the rest. | A ring goes out over about 2 seconds (`limits.field.scanPulseTime`); each thing pings once from its side as the ring reaches it, with its sonar sound, quieter and duller farther off. An enemy pings with its enemy pulse, a drop with the wall's sound, the objective with the guidance beep's note. Pings start at least 0.3 seconds apart; the sonar goes quiet meanwhile. "Nothing nearby" when there is nothing. `[NEEDS VERIFICATION]` by ear. |
| Wall tones (`wallTones`) | A wall, or the edge of where you can walk, near you in the field. | By default (`field.wallSound` noise), a quiet pitchless hum on the nearest two walls only, louder as it nears; with `wallSound` set to tone, a warm steady tone for each side with a wall within about three steps: highest ahead, lower left and right, lowest behind; with `wallSound` set to pad (testing), a soft, breathy low voice on the nearest two walls, duller behind when `behindMuffle` is on. Softer while a route ping plays; the guidance beep leaves them at full level. |
| Blocked bump (`blockedBump`) | You held a move key or the left stick in the field for 0.4 seconds without moving, against a wall, person or prop. | A short low thud, at most once a second until you move again. |
| Route ping | The way to the place you just stepped to in the nearby list. | One ping from the way to go: two quick high notes when it is straight, two rising notes from the next corner when the way bends, one low note when there is no path. |
| Sound files (`soundFiles`) | The sonar, wall tones, route pings, and enemy noticed, gave-up and strike-in-reach sounds, played from the mod's generated sound sets in `data/sounds` (`field.soundSet`: `1`, `2` or `3`; `F5` reloads from disk). | Set `1` (set `3` is the default): a soft mallet note for people, a bell for objects and a low plucked string for exits, and the enemy noticed, gave-up and strike-in-reach cues below; set `2`: the earlier murmur, shimmer and draft loops, and those cues' plain notes; set `3`: set 1 with a layered sonar (a pair of mallet notes, a bell-like hum, a long low pluck), see the [sound legend](sound-legend.md). Warm pads for the walls, struck notes for route pings. A missing or damaged file plays its plain tone. |
| Enemy noticed (`enemyAwareness`) | A field enemy near you noticed you. The mod says "Enemy noticed you"; the sound is off unless you turn on `sounds.enemyNoticed` (#2486). An enemy that goes straight into an attack plays nothing, since the game sounds its own attack. | Two notes see-sawing twice, high-low-high-low like a short siren, from the enemy's side; with `soundFiles` on and sound set `1` or `3`, high, clear pings. |
| Enemy gave up (`enemyAwareness`) | A field enemy that noticed you gave up the search. Off unless you turn on `sounds.enemyGaveUp` (#2486). | Three notes falling, softer than the notice, from the enemy's side; with `soundFiles` on and sound set `1` or `3`, high mallet strokes that ring into each other and slide down across the whole cue, like falling away. |
| Enemy pulse (`sightZones`) | Each field enemy within 30 steps, up to the 3 nearest, those that can see you first: the one sound an enemy makes. | A pulse from where the enemy stands (`sightZoneSound`): slow, once every 1.2 seconds, while it can't see you, louder the nearer it is; about twice as loud and almost twice as fast (every 0.7 seconds) once you're inside what it can see with no wall between, or it has noticed you. Not from another floor (`limits.field.sightZoneHeight`). |
| Strike in reach | A field enemy came within reach of your strike, in front of you: attack now and the first strike lands. Once per approach. Off unless you turn on `sounds.strikeInReach` (#2501). | Three quick high notes climbing an octave, from the enemy's side; with `soundFiles` on and sound set `1` or `3`, bright bell strokes. |
| Squad Battle in reach (testing: `squadBattleCue`) | A field enemy came close enough to start a Squad Battle with the engage button (Y on the pad), on any side, stunned or not. Once per approach. | A low note twice, then a fifth up, like a short horn call, from the enemy's side; far lower than the strike bell. With `soundFiles` on and sound set `1` or `3`, a brassy call. |
| Side path (testing: `sidePaths` with `sidePathSound` set to cue) | A way leads off the corridor a few steps ahead, or the path forks. Once per spot until you leave it. | Two soft notes going up, from the opening's side; in the middle for a fork. |
| Dead end (testing: `sidePaths` with `sidePathSound` set to cue) | The corridor's floor ends a few steps ahead with no way on, no door or exit there, outside small rooms such as shops. Once per spot until you leave it. | Two low notes going down, in the middle. |
| Mark | You pressed the mark key, F8, or held LT and RT, then Menu, on the controller for a second, and the mod wrote a marker to its report log. | Two short high clicks on the same note. The beacon plays it too, when you pass a point on the way along a route that goes on to another. |
| New archetype (`newArchetype`) | A party member gained an archetype. It plays as the line that names it is queued, so after any speech already waiting; several gained at once are one sound and one line. | A major chord climbed quickly, a breath, then the top note: a small fanfare. See the [sound legend](sound-legend.md#new-archetype). |
| Lines not spoken | NVDA takes the mod's lines but isn't speaking them, most likely because its sleep mode is on in the game window. Press `NVDA+Shift+S` there (`NVDA+Shift+Z` on the laptop layout) to turn it off. At most once a minute, until speech is back. See [troubleshooting](../how-to/troubleshoot.md#two-rings-and-no-speech). `[NEEDS VERIFICATION]` by ear. | Two short rings, like an old telephone: the longest of the mod's one-shot sounds. |
| Nothing to describe | You pressed the details key (`F3`, or `R3` on the pad) in a scene or movie, and there is nothing to read for this part. `[NEEDS VERIFICATION]` by ear. | One short, dull knock, the quietest of the mod's one-shot sounds. |

A simple way to remember them: low and falling is bad news for you, high and rising is good news.

With `soundLibrary` on in `speech` (the default): the mod's settings menu (`F2`, or `LT` and `RT` held then `View`) adds a
Hear the sounds group at the end of Sounds and volume. Moving to a row plays that sound and says its name and what it means; `Enter` or `A`
plays it again, and `F3` or `R3` reads the full description. A row plays even when its sound is off in the game; it
then says "off", and the description says which settings turn it on.

## Turn the sounds off or change their volume

1. Find the mod's settings folder: `User\Mods\metaphor.accessibility` inside your Reloaded-II folder.
   `[NEEDS VERIFICATION]` The folder is checked in the game later.
2. In it, create or open the text file `settings.json`.
3. Put in it, keeping any other settings already there, with a comma between each:

   ```json
   { "soundCues": true, "soundCueVolume": 60 }
   ```

4. To turn the sounds off, change `true` to `false`. To change how loud they are, change `60` to a whole number from 0,
   silent, to 100, the loudest. Save the file.

In the settings menu there is one row, "Sound cue volume", and 0 means off: it has no row for `soundCues`. A file with
`"soundCues": false` shows 0 there, and raising the volume sets `soundCues` back to `true`.

The change applies at once, and the mod says "Sound cues: on" or "Sound cues: off", or "Sound cue volume:" and the new
number. You don't need to restart the game.

If a value can't be used, such as a volume of 120 or the word "off" instead of `false`, the mod uses the default:
sounds on, at volume 60.

Each sound can also be turned off or made quieter on its own: see the sounds in
[the settings reference](settings.md#sounds).
