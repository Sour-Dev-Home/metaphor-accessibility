# Sound cues

The mod plays a few short sounds of its own, so you know what happened before the screen reader finishes a sentence.
Most last less than a fifth of a second, and all play alongside your screen reader's speech. This page lists every
sound and what it means.

`[NEEDS VERIFICATION by ear]` The sounds have not been heard in the game yet.

## The sounds

| Sound | What it means | What it sounds like |
|---|---|---|
| Ally hit | Someone in your party was hit. It plays just before the damage number is read. | Two low notes going down, like "uh-oh". |
| Enemy hit | An enemy was hit. It plays just before the damage number is read. | Two high notes going up, quicker and brighter. |
| Placed hit (`battleHitSpeech` numbers or both) | Which enemy or party member a hit was on, when hits say only their number, or both the summary and the sound. | The ally or enemy hit sound, from the left for the first enemy or party member through to the right for the last. |
| Guidance beep | The way to what you asked the mod to guide you to in the field ([keys](keys-and-speech.md#in-the-field)). | A short beep that repeats: from the side the thing is on, high ahead and low behind, about once a second far away and five times a second close. |
| Sonar (testing: `sonar`) | Up to the 3 nearest people, objects and exits in the field, at most 2 of a kind, within `field.nearbyRadius`. | Continuous steady sounds fixed to each thing's side (`field.sonarMode`: `1` always on, `2` while `Z` or `LB` with `X` is held, `0` off): a voice-like murmur for people, a shimmer for objects and a soft draft for exits, quieter and duller farther away, higher above you and lower below, ducked under the guidance beep and route pings. |
| Wall tones (`wallTones`) | A wall, or the edge of where you can walk, near you in the field. | A warm steady tone for each side with a wall within about three steps, louder as it nears: highest ahead, lower left and right, lowest behind. Softer while the guidance beep or a route ping plays. |
| Blocked bump (testing: `blockedBump`) | You held a move key or the left stick in the field for 0.4 seconds without moving, against a wall, person or prop. | A short low thud, at most once a second until you move again. |
| Route ping (testing: `routePings`) | The way to the place you just stepped to in the nearby list. | One ping from the way to go: two quick high notes when it is straight, two rising notes from the next corner when the way bends, one low note when there is no path. |
| Sound files (testing: `soundFiles`) | The sonar, wall tones and route pings, played from the mod's generated sound sets in `data/sounds` (`field.soundSet`: `1` or `2`; `F5` reloads from disk). | Voice-like murmur, shimmer and draft loops for the sonar, warm pads for the walls, struck notes for route pings. A missing or damaged file plays its plain tone. |
| Enemy noticed (testing: `enemyAwareness`) | A field enemy near you noticed you. The mod also says "Enemy noticed you". | Two quick high notes leaping up, from the enemy's side. |
| Enemy gave up (testing: `enemyAwareness`) | A field enemy that noticed you gave up the search. | Three lower notes falling, from the enemy's side. |
| Mark | You pressed the mark key, F8, and the mod wrote a marker to its report log. | Two short high clicks on the same note. |

A simple way to remember them: low and falling is bad news for you, high and rising is good news.

Testing, with `soundLibrary` on in `speech`: the mod's settings menu (`F2`, or `LT` and `RT` held then `View`) adds a
Sound library section at the end. Moving to a row plays that sound and says its name and what it means; `Enter` or `A`
plays it again, and `F` or `R3` reads the full description. `[NEEDS VERIFICATION by ear]`

## Turn the sounds off or change their volume

1. Find the mod's settings folder: `User\Mods\metaphor.accessibility` inside your Reloaded-II folder.
   `[NEEDS VERIFICATION]` The folder is checked in the game later.
2. In it, create or open the text file `settings.json`.
3. Put in it, keeping any other settings already there, with a comma between each:

   ```json
   { "soundCues": true, "soundCueVolume": 50 }
   ```

4. To turn the sounds off, change `true` to `false`. To change how loud they are, change `50` to a whole number from 0,
   silent, to 100, the loudest. Save the file.

The change applies at once, and the mod says "Sound cues: on" or "Sound cues: off", or "Sound cue volume:" and the new
number. You don't need to restart the game.

If a value can't be used, such as a volume of 120 or the word "off" instead of `false`, the mod uses the default:
sounds on, at volume 50.

Each sound can also be turned off or made quieter on its own: see the sounds in
[the settings reference](settings.md#sounds).
