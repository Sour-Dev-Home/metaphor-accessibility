# Keys and what the mod speaks

> **Draft for testers.** Written against the stable release `v0.1.0` and the code on `main` after it. Where they differ, the line says which. Lines marked
> `[NEEDS VERIFICATION]` have not been heard in the game with a screen reader yet.

Every key and button the mod adds, and what it speaks where. The mod reads no mouse input. A press counts when the key
goes down, not while it is held, and a key already held when a window opens does nothing. Every key and button can be
moved, and every part of the mod turned off, in the settings file: see [the settings reference](settings.md). If two
actions in the same place are bound to the same key or pad chord in `settings.json`, the mod says and logs the clash
once, keeps the first action bound, and leaves the second unbound until you change it. Where the mod uses a key it hides
that press from the game, only in the situation named; elsewhere the key does its usual job in the game.

With `padSpeechStop` on in `speech` (the default): pressing a controller button stops whatever announcement is being
read before what that press brings up is said. Triggers (`LT` and `RT`) and held chord buttons (`LB` and `RB`) do not
stop speech.

To stop the mod's speech from the keyboard, use your screen reader's own stop key, `Ctrl` in NVDA. The mod has no key
of its own for this, except `P` while a dialogue window is open. When the mod speaks through NVDA or JAWS, the screen
reader owns that speech, so its stop key should cut the mod's lines. When the mod has fallen back to Windows' own voice
(see [troubleshooting](../how-to/troubleshoot.md)), the mod speaks itself and your screen reader's key should not cut
it. `[NEEDS VERIFICATION]` By ear: `Ctrl` with NVDA on, and with the fallback voice.

## Keys and buttons

| What it does | Keyboard | Controller | When it works |
|---|---|---|---|
| Repeat the last dialogue line in full | `R` | `X` | A dialogue window is open |
| Stop the speech | `P` | `LT` and `RT` held, then D-pad `Down` | A dialogue window is open |
| Say who is speaking, even with automatic speech off | `O` | `LT` and `RT` held, then D-pad `Left` | A dialogue window is open |
| Say the line on screen, without its speaker, even with automatic speech off | `U` | `LT` and `RT` held, then D-pad `Up` | A dialogue window is open |
| Describe what is on screen, a scene's description (with scene descriptions on) | `F3` or `.` | `R3` | A dialogue window is open, or a scene or movie is playing. With nothing to read, a short, quiet knock |
| Turn automatic speech on or off | `T` | `LB` and `RB` held together | A dialogue window or a menu is open |
| Say what is near, nearest first | `N` | `LB` held, then `L3` | Walking in the field |
| Guide you to the current objective | `O` | `LB` held, then `Menu` | Walking in the field |
| Say the nearest thing ahead, left, right and behind, only the ways with something, or "Nothing around" | `U` | `RB` held, then `R3` | Walking in the field |
| Step to the next thing on that list | `K` | `LB` held, then D-pad `Right` | Walking in the field |
| Step to the previous thing | `J` | `LB` held, then D-pad `Left` | Walking in the field |
| Say where you are | `L` | `LB` held, then D-pad `Up` | Walking in the field |
| Describe the area | `P` | `LB` held, then `View` | Walking in the field |
| Say what the whole area holds, not only what is near: doors gone through or not, chests opened, people and, with `areaOverviewShops` on, how many are shopkeepers; nothing with `areaOverview` off | `6` | `RB` held, then `Y` | Walking in the field |
| Tell me more: describe the area, then its doors and exits, nearest first, with where each leads, what kind of shop it is and whether you have been through it; the doors only with `areaOverview` on; nothing with `areaDescription` off | `F3` or `.` | `RB` held, then `X` | Walking in the field |
| Guide you to the nearest chest not yet opened or item not yet taken in the whole area (testing: `collectables`) | `F4` or `,` | `RB` held, then `B` | Walking in the field |
| Say the chests and items left in the whole area, nearest first (testing: `collectables`) | `F10` or `5` | `RB` held, then `L3` | Walking in the field |
| Say the nearest enemy's fight: each enemy's level and what it is weak to (testing: `enemyWeaknesses`) | `Home` | `LB` held, then `A` | Walking in the field |
| Guide you to a nearby thing with a beep | `Y` | `LB` held, then D-pad `Down` | Walking in the field |
| Walk you to the thing you picked on the nearby list | `H` | `Y`, with `LB` held | Walking in the field |
| Next or previous nearby category | `]` and `[` | `RB` held, then D-pad `Down` and `Up` | Walking in the field |
| Hold to hear the sonar in held mode | `Z` held | `LB` held, then `X` | Walking in the field |
| Turn the sonar on or off, saying "Sonar on" or "Sonar off" | `End` | `LB` held, then `B` | Walking in the field |
| Send a scan pulse: what is around you pings once each, nearest first, from its side (testing: `scanPulse`) | `PageDown` | `LT` and `RT` held, then `X` | Walking in the field |
| Reload the navigation sound files | `F5` | none | Walking in the field |
| Move the map cursor | `V` held, then the arrow keys | `LB` held, then the right stick | Walking in the field |
| With the map cursor out: bookmark its spot, jump to a bookmark, guide there | `B`; `K` and `J`; `Y` | `R3`; D-pad `Right` and `Left`; D-pad `Down`, with `LB` held | Walking in the field |
| With the map cursor out and `cursorWalk` on: auto-walk there (testing) | `H` | `Y`, with `LB` held | Walking in the field |
| Read more of the focused menu entry | `F3` or `.` | Right stick press (`R3`) | A menu is open |
| Read back the name you typed | `F4` or `Delete` | `R3` | The name entry screen |
| Jump the pin to the next or previous place, nearest first | `U` and `Y` | `LB` held, then D-pad `Down` and `Up` | The travel map |
| Jump the pin to the objective's place, or the next objective's when this one has no map | `O` | `LB` held, then `Menu` | The travel map |
| Follow the highlighted quest with `O` instead of the story, saying its name and next step; again on that quest, go back to the story (testing: `followQuest`) | `P` | `LB` held, then `X` | The quest list |
| Jump the cursor to the next or previous archetype, in tree order | `U` and `Y` | `LB` held, then D-pad `Down` and `Up` | The Archetype Tree |
| Say each party member's HP and the enemies hit so far | `B` | `L3` | In a battle |
| Step to the next enemy and say its HP; with `battleEnemyList` on, say the targeted enemy's HP, place and affinities | `K` | `LB` held, then D-pad `Down` | In a battle |
| Step to the previous enemy | `J` | `LB` held, then D-pad `Up` | In a battle |
| Say every enemy's HP in one line | `L` | `LB` held, then D-pad `Right` | In a battle |
| Say the party's HP and MP | `M` | `LT` and `RT` held, then D-pad `Right` | In a battle |
| Say what the enemy looks like; `F3` is the "tell me more" key here, as in menus and dialogue | `I`, `F3` or `.` | `LB` held, then `Y` | In a battle |
| Say party member 1, 2, 3 or 4, by party slot | `1`, `2`, `3` and `4` held; a tap of `1` to `3` is the game's | `LB` held, then `X`, `A`, `B` and `Menu` | In a battle |
| Change what the party member keys say: everything, HP only, MP only, ailments only | `'` for the next, `;` for the one before | `LB` held, then `View` for the next | In a battle |
| Say the command wheel's commands and their keys | `F6` or `9` | `LB` held, then D-pad `Left`; or hold `R3` | In a battle |
| Let a movie paused for its description go on (`movieCuePauses`) | `Enter` or `Space`, or the details key `F3` or `.` | `A`, or the details key, right stick press (`R3`) | An animated cutscene waiting at a described moment |
| Pause a movie and hear its latest minor detail (`movieCuePauses`) | The details key, `F3` or `.` | The details key, right stick press (`R3`) | An animated cutscene playing, after a minor detail has passed |
| Flag the last scene description: too long, wrong, missing something, too early, too late ([flag key](#flag-key-report-a-scene-description)) | `8` | `LT` and `RT` held, then `A` | During or up to 30 seconds after a scene description |
| Note a moment for your report ([mark key](#mark-key-note-a-moment-for-your-report)) | `F8` or `\` | Hold `LT` and `RT`, then press `Menu`, for 1 second | Anywhere in the game |
| Open or close the mod's settings ([settings menu](#settings-menu-change-a-setting-by-ear)) | `F2` or backtick | `LT` and `RT` held, then `View` | Anywhere in the game |
| Say the mod's keys that work here | `F1` or `/` | `LT` and `RT` held, then `Y` | Anywhere in the game |
| Say the game's keys for this screen, with your bindings, then the mod's | `F11` or `Backspace` | `LT` and `RT` held, then `B`, except in the mod's settings menu, where `B` closes it | Anywhere in the game |

With `keyHelpList` on (testing), the help key opens a list instead of saying one line: the actions that work where you
are, the most useful first, with the keys of the device you last used and their place in the list, such as "Next thing
nearby: K, 2 of 20". `Up` and `Down`, or the D-pad, move one action at a time and go round at the ends. `Escape`, your
own cancel button, or the help key or chord again closes it. While it is open the game gets no key or button, but it
isn't paused, so in the field enemies still move. It closes by itself, and says "Key list closed.", when a battle or
scene starts, the map or the screen changes, you leave the game's window or the controller you drive it with stays unplugged for a second. In the timed
run it doesn't open, and the help key says its one line. "Hear the key list" in the settings menu still reads every key.

The screen keys (`F11`) know chapter 1's screens: the field, a battle, dialogue, the main menu, the game's settings, the
travel map, the name entry, the Archetype Tree and its details page, Party, Status, Equipment, the Calendar, an opened
quest, the Followers screen, the shop's lists and quantity box, and any other menu. The game's keys for the field, a
battle, dialogue and the camp and shop screens come from the game's own prompt lists, the rest from Key
Configuration. They aren't read from the bar on screen, so the field's list
names every prompt it can show, some of them for later chapters, and a screen may show a key they leave out. They name the mod's keys for that screen only; `F1` also says
those that work anywhere. With `screenKeysOnOpen` on, a menu screen says the game's keys the first time it opens, in the button names of the device you last used (the mod's are
a first-time tip too); "Replay tips" says them again.

**Laptop keys.** Many laptops need `Fn` for the F-keys, so each F-key action a player uses has a second key that works
as it is, with nothing to hold or turn on: `/` for the keys here (`F1`), backtick, the key above `Tab`, for the settings
(`F2`), `.` to tell me more (`F3`), `Delete` to read the name back and `,` to guide you to a chest (both `F4`), `9` for
the command wheel (`F6`), `\` to mark a moment (`F8`), `5` for the chests and items left (`F10`) and `Backspace` for this
screen's keys (`F11`). Each is a key of its own: F2 changes it or clears it like any other, so clearing the
F-key leaves it. If you had already given one of these keys to another action, your key keeps it and the second key
is off. The punctuation keys are where the US layout puts them.
On the name entry screen the punctuation keys and `Backspace` type, so there use `F1`, `F2`, `F8` and `F11`; `Delete`
reads the name back. Reloading the sound files (`F5`), for people changing the mod, has no second key. The idea comes
from aradix85's [game-accessibility-mod-primer](https://github.com/aradix85/game-accessibility-mod-primer) (CC BY 4.0).
`[NEEDS VERIFICATION]` By ear with NVDA on, that the game does nothing with any of them.

In the field, `J`, `K` and `L` are the mod's keys, so they no longer turn the game's camera from the keyboard. This is
on purpose: the right stick and Reset Camera (`0`) still turn and reset it. The command wheel moved from `C` (the game's
Back in a battle) to `F6`, and the guidance beep from `G` (the game's Fae Sight) to `Y`; a key you saved keeps its
value.

`F3` is the "tell me more" key everywhere: in dialogue it describes the scene, in a menu it reads the focused entry's
details, in the field it describes the area and then its doors and exits, and in a battle it says what the enemy looks
like. On the controller it is `R3` in dialogue, scenes, movies and menus only: in the field `R3` resets the game's
camera, and in a battle a tap of `R3` is the game's Auto Battle and a hold the command wheel, so the field keeps `RB`
with `X` and a battle `LB` with `Y`. `P` (`LB` with `View`) and `I` (`LB` with `Y`) still say the area and the enemy's look alone. With
`areaArrival` on (testing), an area's description is also said once, the first time you arrive there.

The rows above are in the code on `main`; the `v0.1.0` section of [`CHANGELOG.md`](../../../CHANGELOG.md) says what shipped in
that release. Where a menu entry has no spoken details yet, the details key says "No more details".
`[NEEDS VERIFICATION]` All of the table by ear in the game, with a supported game build.

### Mark key: note a moment for your report

`F8` on the keyboard, anywhere in the game: when something was wrong or the mod said nothing, press it. The mod plays
two short clicks and writes a numbered marker with the time to `report-log.txt`, such as `mark number=2
session=0:12:03`, so whoever reads your report finds that moment. The game never sees `F8` while the mark key is on.
On the controller, hold `LT` and `RT`, then press `Menu`, and keep all three down for 1 second: the same two clicks and the same marker, once per hold; a tap does nothing. The game never sees `Menu` for this, and does not see `LT` and `RT` while the chord forms. (Before `v0.1.0`, the chord was `View` and `Menu`.) Whether the game uses `F8` for anything is `[NEEDS VERIFICATION]`; you can move the
mark key and the chord in the settings file (`report.markKey`, `report.markButtons`).

### Flag key: report a scene description

`8` on the keyboard, anywhere in the game, with `descriptionFlags` and `sceneDescriptions` on: during a scene
description or up to 30 seconds after it, press `8` once to flag it as too long, twice as wrong, three times as
missing something, four times as too early, five times as too late, six times to clear the flag; each press gives you another 30 seconds. The mod says the flag and writes it to `report-log.txt` with the
scene and the description's place in it, such as `description-flag scene=e01_007_001 anchor=orientation
entry=orientation kind=too-long`, with the time in the movie for a description that has one; the last flag written for a description is the one that counts. With no description that recent it
says "No description to flag". The first description you hear with the setting on ends with a one-time tip naming
the key. The game never sees `8` while the setting is on; move it with `dialogue.flagKey`.
`[NEEDS VERIFICATION]` By ear.

The mod also lists in the same log each screen and each menu move it said nothing for, by the screen's name inside the
game's code, the position and the list's length, at most 200 a session. Both only write to the log; nothing is sent
anywhere.

### Settings menu: change a setting by ear

It is on by default (`settingsMenu`, [settings](settings.md)). Press `F2`, or hold `LT` and `RT` and press `View`, on any screen. The mod says "Mod
settings", the section and the first setting. `Up` and `Down` move, and each setting says its name and value. `Left`
and `Right` change it, with `Shift` for bigger steps on a number, and the mod saves it to `settings.json` at once and
says "saved". `F3` or `R3` says what the setting does. The sections follow what you are doing: Start, Dialogue and
story, Menus, Battle, Exploring, Sounds and volume, Controls and keys, and Help and tips. Start holds the few settings
a new player changes most; each is also in its own section. The long sections are split into groups such as Hits and
enemies or Map cursor. `Page Down` and `Page Up`, or `RT` and `LT`, jump to the next or previous group, and the mod
says its name; in a short section they jump a whole section. `Shift` with `Page Down` and `Page Up`, or `RB` and `LB`,
jump to the next or previous section. The position, such as "3 of 12", counts within the group. Some rarely changed
settings are listed only while "Show advanced settings", in Start and in Help and tips, is on. A feature still being
tested says so after its value: "Sonar, off, testing"; it is listed last in its group. A setting that needs another one
on says so while that one is off: "Outcomes, on, needs Hits". Keys are listed too, in Controls and keys.
While "Change keys in F2" is on (the default), each action there also has a "your pad
chords" row: press `A`, hold the buttons you want and let go, and the mod says them back, such as "Enemy before, LB and
Y, saved". Each action takes up to two; `B` pressed alone cancels, and `X` clears them, leaving the action's own keys
([settings](settings.md#keys)). `[NEEDS VERIFICATION]` By ear in the game. With `soundLibrary` on (the default), Sounds and volume ends with Hear the sounds,
which plays each mod sound cue with its name and what it means. `Escape` or `B` closes the menu. While it is
open, the game gets none of your keys or buttons. `[NEEDS VERIFICATION]` By ear in the game.

### First-launch setup: full or brief speech

With `firstLaunchSetup` on (the default) in `speech`: the first time the game starts with the mod, after the welcome on the
title screen, the mod says that its speech works and asks how much lists and menus say. `Enter` or `A` picks full,
which says positions such as "3 of 37"; `Escape` or `B` picks brief, which says just the name. The mod saves your
answer (the `positions` setting) and says which keys open the mod's settings and say the keys where you are. Any other
key or button skips the setup. While it asks, the game gets none of your keys or buttons. To run it again, open the
mod's settings, which open on Start, and press `Enter` or `A` on "Run the first-launch setup again".
If you turned the setting on after your first launch, the welcome has already been said, so the setup runs only from
that row. `[NEEDS VERIFICATION]` By ear in the game.

## What is spoken where

### Dialogue

- Each line is read when its window opens. Automatic speech off silences what the mod says by itself: dialogue
  lines, menus, battle and the field's lines. What you ask for still speaks: the keys, the settings menu, the load
  message and the settings message.
- Turning it off says how to turn it on again, in the buttons of the device you used last, such as "Automatic speech
  off: press LB and RB to turn it on." While it is off, each time the menus open it says "Automatic speech is off: press
  LB and RB to turn it on." once. It is on again at every launch.
- `R` or `X` with no line yet says "No dialogue to repeat". `T` or `LB` and `RB` says "Automatic speech on" or
  "Automatic speech off".
- With `dialogueKeys` on (the default): `P` stops whatever the mod is saying. `O` says the speaker's name, or "No speaker",
  and `U` the line without its speaker; with no line on screen, both say "No line on screen". Whether the game uses
  `P`, `O` or `U` in dialogue is `[NEEDS VERIFICATION]`; you can move them in the settings file.
- With `messageLog` on (the default): opening the game's message log says "Message log, " and the newest line, then each
  move the new line: its speaker, its words and its position, such as "Gallica: Let's go. 28 of 29". A line whose
  words can't be read says its position only, such as "Line 28 of 29".
- Reply choices: when they appear, "Choice, N options" and not the options themselves, or with the `choiceCount` setting off, "Choose:" and the options. Moving the cursor speaks the option and its position, such
  as "Option, 2 of 3".
- Lines the voice actors speak follow your voiced-lines setting: the speaker only, the full line, or nothing. The default
  says the name for English voice and the full line for Japanese voice
  ([change how voiced lines are read](../how-to/change-how-voiced-lines-are-read.md)).

### In the field

- `N` says up to 8 people, doors, chests and items, each with its name or kind, then how far and which way, such as
  "Chest, 4 steps ahead-left". Ahead means the way the camera looks, so left and right are the screen's. "In reach"
  means you can probably use it from where you stand and face. With nothing near: "Nothing nearby".
- `K` and `J`, or the pad's `LB` and D-pad `Right` and `Left`, step through the same list, such as "2 of 5. Door, 9 steps
  behind"; after 10 seconds without a step it starts again at the nearest.
- `]` and `[` move the list to the next or previous category, and say it and how many are near, such as "Doors and
  exits, 2 nearby". The categories are Everything, People, Doors and exits, Chests and items, Enemies and Examine.
  Everything holds all but enemies; they are only in Enemies. With `nearbyPlaces` on (testing), Places in this area comes
  last: every door and exit however far, each with a town shop's kind and whether you have been through it, such as "1 of
  9. Door to Old Anvil, weapon shop, not visited, 40 steps ahead". Step to one, then press `Y` to be guided there. Use it
  for the shops the area map shows only as icons.
  `N`, the steps and `Y` then keep to that category. On the controller, hold `RB` and press D-pad `Down` or `Up`.
- `L` says the place you are in, such as "Principality of Oceana, Forsaken Tower", or "Place not known yet", then the
  current main mission: "Mission:", its title and its current objective. The mod also says a new mission by itself
  once you're back in the field.
- `P`, with `areaDescription` on, says a short description of the place you are in, written by the mod's
  contributors, or the place's name when it has none yet. Chapter 1's areas from the Mountain Forest Camp to the
  mine's rest area have drafts written from map data, not yet heard; the shops and the roads before the Nord
  Forest Trail have none yet. `F3`, or `RB` and `X`, the "tell me more" key, says the same, then the area's doors and
  exits with `areaOverview` on (below); with `areaDescription` off it does nothing.
- With `areaArrival` on (testing), the first time you arrive in an area its description is said by itself, once,
  after you can move, behind what is being said. An area with no description yet says nothing until one is written. The mod
  remembers the areas described between sessions in `visited-areas.json` in its config folder; it can't tell one save from another.
- `6`, or `RB` and `Y`, with `areaOverview` on (the default), says what the whole area holds, however far: "This area: 2
  doors, 1 not visited; 3 chests, 1 opened; 4 people." It counts doors and exits, chests, items, people, enemies and
  things to examine, and leaves out a kind with none. Chests count as opened only with `openedChests` on, and people
  leave out passers-by while `hidePassersBy` is on. With `areaOverviewShops` on too (testing), people say how many
  of them are shopkeepers, "4 people, 1 of them a shopkeeper": a person standing where someone whose talk opens a shop
  stands, by the game's own scripts. With the shopkeeper away, someone else standing at the stall may be counted.
  With `questPeople` on (testing), people also say how many give a quest you can take now or take one you're on, "4
  people, 1 quest giver, 1 takes a quest", and the nearby list says it after the person's name: "Name, quest giver, 4
  steps ahead". The bounty clerk counts for bounties. `F3`, or `RB` and `X`, says the area's description and then (with `areaDescription` on) each door and exit, nearest first, as the nearby list does, with "visited"
  or "not visited": "Doors: Door to Inn, 3 steps ahead, visited." A door to one of a town's shops says its kind, "weapon
  shop", "armour shop", "general store" or "magic shop", after its name. The ways out that aren't doors, such as a
  street's end, are "Exit to" the place they lead to, while the story leaves them open; one-time ways are left out. A door counts as visited once you go through it
  either way. The mod remembers this between sessions, per area, in `visited-exits.json` in its config folder; it
  can't tell one save from another, so a new game starts with the doors of the last one.
- `F4`, or `RB` and `B`, with `collectables` on (testing), starts the guidance beep toward the nearest chest not yet
  opened or item not yet taken anywhere in the area, however far, and says "Guiding to" it; the auto-walk key then
  walks you there. With none left it says "Nothing left to find here"; with guidance off, "Guidance is off".
  `F10`, or `RB` and `L3`, says them all, nearest first, with distance and direction: "Chests and items, 2: Chest, 4
  steps ahead. Item, 30 steps behind-left." Chests count as opened only with `openedChests` on (the default); with it
  off every chest is listed.
- `Home`, or `LB` and `A`, with `enemyWeaknesses` on (testing), says the fight the nearest field enemy starts: each enemy
  in it with its level and what it is weak to, resists, nulls, repels or drains, weaknesses first: "Enemy, level 6, weak
  to Fire." Several of one enemy are counted ("2 enemies, level 4, …"), and an enemy's name is said in place of "Enemy"
  once the game has shown it. Every affinity is said, found or not. With none near it says "No enemy nearby"; before
  the enemy tables are read, "Enemy data not read yet". `[NEEDS VERIFICATION]` that the fight said is the one a strike
  starts.
- `O`, with objective guidance on (`objectiveGuidance`, the default), guides you to the current objective's nearest marker, with the same beep
  as `Y`. Press `O` again while guidance runs to stop it: "Guidance off" (#1445). When the mod must first compare the
  ways to several places, it says "Finding the way", then what it found; `O` again drops that too (#2040). When the
  marker is on another floor and nothing there can be walked on, it starts no beep and says "The objective is on a
  floor above, no path found" (or "below"), or "No path found to the objective" on the marker's own floor (#2048).
  On days the game leaves to you, with no place to go for the story, it says "Your time is free; no set place to go" and
  leaves guidance to something you picked on (#2111).
- Testing, with `followQuest` on: on the game's quest list, `P`, or `LB` held then `X`, follows the highlighted quest:
  "Following", the quest's name, then its next step, such as "Next: talk to the giver". `O` then leads to that step
  instead of the story's: the giver (the bounty clerk for a bounty) until you take it, then its target, or the area it
  is in when only that is known, then whoever takes it in. Where the step isn't in the area you are in, `O` says so,
  such as "Talk to the giver, not in this area", and the travel map's `O` jumps to its area. A quest that ends at a
  follower's rank-up says so instead of leading. Press it again on that quest to go back to the story: "Back to the
  story". When the quest is done, `O` goes back by itself: "Quest done, back to the story". The choice lasts until the
  game closes; after loading a save where the quest is finished, `O` quietly follows the story again (#2240).
- Testing, with `objectiveNeeds` on: where a dungeon stage needs something done first, `O` leads to the nearest thing
  left and says how many, such as "Lever, 2 left", "Talk to everyone here, 3 left" or "Sneak enemies left: 5". At it
  already: "Already at the objective:", then the same words (#2410).
- While guidance leads you, with `shutDoors` on (the default), a shut door just ahead on the way, or where it leads,
  is said once each time you start guidance: "Shut door ahead", or "Shut door ahead, marked locked". With `gateWaits`
  on (testing) the same line adds what the door waits for, such as "Waits for a switch, 12 steps north" (#2056).
- `Y`, or `LB` and D-pad `Down`, guides you to the thing you last stepped to, or to the nearest thing you aren't
  already at if you haven't stepped in the last 10 seconds. At it already: "Already next to", then the name. Otherwise
  "Guiding to", then the name, and a short beep repeats: from the left or right as the thing lies, higher ahead and
  lower behind, faster as you get closer. Walk so the beep is high and in the middle. "Reached", then the name, when
  you get there. Press again to stop: "Guidance off". It goes quiet in a battle, a menu or a dialogue, and comes back
  once you can walk again. A scene or another map ends it, with "Guidance off"; with `guidanceResume` on (the default) it
  carries on by itself after those too: "Guiding to the objective again", with a new route from where you stand. A thing
  you picked carries on only on the same map and while it's still there. Guidance to the objective also carries on past
  "Reached the exit that leads on", on the next map, and stays quiet until then. In an area with no objective it says so
  once, such as "No objective marker in this area", and carries on where there is one. Meanwhile `O` says why each
  time you press it, and `Y` stops it (#2111).
  Pressing a guide key while guidance is still coming back keeps it on: you hear the "again" line, or "Finding the way",
  at once. Loading a save or going to the title screen ends it. Auto-walk never starts again by itself (#2073).
  The beep points at the next
  turn of a walking route around walls, and plans again if you stray or get stuck; with no route it points straight
  and says "No path found, pointing straight" once (#690). When the route breaks off before the thing, it says "No full
  path found, guiding part of the way" and leads as near as your side goes (#2021). When the thing lies past the ground
  you can walk on, such as a marker inside a building, it says "Nearest walkable point to", then the name, once you get as
  close as the ground goes, and the beep carries on; a door there is the usual way on (#1871). It plays only while sound
  cues are on.
- `H`, or `Y` with `LB` held (`autoWalk`, on by default): walks you to the thing you last stepped to on the nearby list,
  starting the beep there: "Guiding to", then the name. With nothing stepped to in the last 10 seconds it walks to
  what the beep already guides to ("Walking to", then the name), else to the current objective; with none of those,
  "Pick something from the nearby list first". Any button, key or left stick push stops it: "Auto-walk off" (#184).
  The left stick already held when you start it doesn't; let it go and push it again to take over (#2132). The right
  stick turns the camera and the walk goes on, steering by the beep as the view turns (#2147).
- With no key, with `enemyClose` on (testing): a field enemy that isn't stunned coming within 8 steps
  (`limits.field.enemyCloseRange`), or about to see you, says "Enemy close", then its side, such as "Enemy close,
  left", once; "Clear" once every enemy has moved away. While auto-walk walks it says "Auto-walk paused, enemy close"
  and its side instead, and auto-walk stands still until the enemy has gone, then says "Clear, auto-walk on" and walks
  on. An enemy that stays near keeps it waiting: the walk key or chord stops it as usual, and you walk on yourself. It
  speaks only in the mine's sneak-past for now (map 145), where being seen sends you back to its start, and in three
  later sneaking stretches (maps 212, 215 and 217), where being seen starts a fight, each from the scene that starts it
  to the one that ends it; if the mod can't read the story's progress, anywhere on that map (#2144, #2384). `[NEEDS VERIFICATION]` By ear.
- With no key: walking up to a door, chest or thing to pick up says "Door, in reach", "Chest, in reach" or "Item, in
  reach" once, after anything being said. Move away or turn, then come back, and it says it again. A new callout cuts off the one being said instead of
  waiting behind it. People are said this way too (`peopleReach`): "Testa, in
  reach", or "Person, in reach" without a name.
- With no key, testing (`sidePaths`): walking along a corridor says "Opening on the left" or "Opening on the right"
  where a way leads off it, "Path forks" at a junction and "Dead end ahead" where the floor ends a few steps ahead
  with no door or exit there, once per spot until you move well away from it. Open rooms, small ones such as shops, and
  bends stay quiet, and so does it while anything is
  being said. It reads the area's walking map, which leaves out some boxes and props, so a box in the way is not a
  dead end. `sidePathSound` set to cue plays a short sound instead ([sound cues](sound-cues.md)).
  `[NEEDS VERIFICATION]` By ear, in the Nord Mines and a town street.
- Distances are rough steps: treat them as near or far.
- With `mapCursor` on (the default): holding `V` says "Map cursor" and puts a cursor on you. Each arrow key moves it 5
  steps, up being ahead on screen, and says what is there, such as "Door, open, 5 steps ahead" or "Wall, 10 steps
  left": a bookmark, a map icon or the objective's marker, the nearest thing, and open floor or wall once the area's
  walking map has loaded. Let go and it is back on you. Bookmarks are kept per area in `map-bookmarks.json`, beside
  the settings file. `[NEEDS VERIFICATION]` By ear, and whether the game uses `V`, `B` or the arrows in the field.
  Its options, each its own testing setting: `cursorNorthUp` moves it north, west, south and east whatever the camera
  does and says compass points ("Map cursor, north up"); `cursorListener` plays the sonar and wall tones from where it
  is; `cursorWalls` stops a move just short of a wall and says "Wall" first; `cursorWalk` makes auto-walk's key walk
  you to it. Closed doors don't stop it yet.

### In a battle

- The enemy HP keys `K`, `J` and `L` are on (`battleEnemyKeys`), and so are the pad's `LB` chords
  (`battleEnemyPad`, [settings](settings.md)). `LB` tapped alone opens Tactics when you let go. They know only the
  enemies hit so far in this battle, numbered by the order they were first hit.
- `K` and `J`, or `LB` with D-pad `Down` for the next and `Up` for the one before, step to the next or previous enemy and say its HP bar in
  eighths, as the game shows it, never the number: "Second enemy, about 3 eighths left", "full", "nearly full" or
  "defeated". An enemy the target cursor has named is said by that name, such as "Feral Hundo, about 4 eighths left",
  unless another enemy in the battle has the same name. With no enemy hit yet: "No enemy hit yet". The status key
  says the enemies the same way.
- With `battleCommandWheel` on (the default): `F6` says the command wheel's commands with the keyboard key for each,
  "Archetype E, Melee F, Guard H, ...", and `LB` with D-pad `Left`, or `R3` held for 400 ms, says them with the
  controller's buttons. A quick `R3` press still reaches the game as Auto Battle, as you let go; the setting
  `commandWheelHold` sets how long a hold is.
- `L`, or `LB` with D-pad `Right`, says every enemy's HP in one line.
- With `battleObjective` on (the default): in a battle with an objective of its own, the status key (`B`, or `L3` held) ends
  with it, "Objective:" and the game's words.
- With `battlePartyKeys` on (the default): holding `1`, `2`, `3` or `4`, or `LB` with `X`, `A`, `B` and `Menu`, says party
  members 1 to 4 by party slot, "Strohl 89 of 120 HP, 30 MP, back row, Poison", or "Third ally, knocked out", or "Slot 4
  empty". `1`, `2` and `3` are also the game's Retry, Status and Auto-Battle, so they share: hold one for 200 ms
  (`sharedKeys.holdTime`) to hear the member, or tap it for the game's command. `4` is no battle key of the game's, so
  it speaks at once. Rebound in F2 to a key the game doesn't use in a battle, a slot key speaks at once too; F2 refuses
  a key the game holds or repeats, such as the movement keys or the arrows.
  Whether the slots match the Party screen's rows is still to be checked by ear. `'` and `;`, or `LB` with `View` for
  the next, change what they say and the mod says the new choice, "HP only"; `View` goes round, so it reaches every
  choice. It stays in the settings file (`battlePartyDetail`). Under `LB`, `Y` and the D-pad stay the enemy keys' and
  `RB` the dialogue reader's, so the party keys take the other face buttons and `Menu`. The number keys stay the
  game's (1 Retry, 2 Status, 3 Auto-Battle). Buffs and debuffs aren't read yet.
- With `battleActionLines` on (the default): the move's name and the target you chose are said as the move starts, "Skill on
  Spear Foe", or "on all enemies", and the line after its hits gives only the result, "533 damage, weak", or "Missed".
  A basic attack, which the game shows no name for, is said as "Attack" with its first hit, "Attack on Spear Foe"; one
  by a guest who has no command panel, with `battleMemberTurn` on, says who: "Grius: Attack".
  An enemy's move says its name as it starts and its target with the result. The result gives the numbers, then what
  stands out. A status every enemy hit shares is said once, "All weak", and the bars of several enemies are one summary
  by place, "537, 526, 516. All weak. First 2, second 3, third 2 eighths." Places follow the mod's enemy order, as
  the enemy keys number them, not the screen yet. A hit on one enemy the target cursor has named, when the start didn't
  name it, says the name, "Feral Hundo, 69, defeated"; bars stay by place. Each result is said 0.4 seconds after the
  action's last hit,
  before the next turn's lines. A hit that does no damage says what it was after the numbers, "First ally missed" or
  "Enemy nulled". A party member healed during or just after an attack on enemies gets their own
  line after it, such as "Basilio healed 26". The first three damage lines of a session say "damage" after the number
  ("Enemy, 25 damage"), then the short form, and one tip says once ever: "The skill and target are said as a move
  starts, the damage after its hits. Eighths are the enemy's health left." `[NEEDS VERIFICATION]` By ear.
- A stunned enemy's skipped turn is said short: "Second enemy is stunned", by the enemy's place, or "Enemy stunned"
  when its place isn't known. `[NEEDS VERIFICATION]` By ear.
- With `battleRewardExp` on (the default): as the results close, the money line starts with what the battle gave, such as
  "Gained 1067 experience, 467 archetype experience, 1559 MAG, and 444 money".
- With `battleAnalyse` on (the default): the Analyse screen says the enemy's name, level and HP, and its skills as you
  move. With `battleAffinities` on it adds the affinities you have found. The enemy's race isn't read yet. `F3` there
  says the focused skill's description and the enemy's spoils, not the enemy's look; `I` still says the look. `[NEEDS VERIFICATION]` By ear.
- As the target cursor moves, the mod says the name of the enemy it is on. Not
  yet its HP or its place in the line.
- With `battleEnemyList` on (the default): the keys know every enemy in the battle from its start, hit or not, and a step
  ends with its place, such as "First enemy, about 6 eighths left, 1 of 3". An enemy not hit yet says "not hit yet".
  `K`, or its pad chord, no longer steps: it says the enemy the target cursor is on, or was last on, with its HP,
  place and the weaknesses and resistances you know, the same each press. Before any target in this battle it says
  "No enemy selected". With `battleAffinities` or `battleEnemyLooks` on as well, the enemy keys say an enemy by its
  name even before the target cursor has been on it, unless another enemy in the battle has the same name.
  `[NEEDS VERIFICATION]` By ear.
- With `battleEnemyTarget` on (the default) as well: after the target cursor moves, `J` says the enemy the cursor is on,
  then steps on, and `L` starts from it. With no target yet in this battle, they start from the first or last enemy.
- With `battleHpMp` on (the default): `M` says each party member's HP and MP.
- With `battleEnemyLooks` on (the default): `I`, or `F3` (the "tell me more" key, unless a menu entry has the focus or a dialogue line is up), says what the enemy the keys are on looks like, from descriptions written
  for the mod. None is written yet, so for now it says the enemy's name and "no description yet".
- In a battle the game keeps `F` (Wield Arms) and a quick right stick press (auto-battle).
- The command wheel's controller line says the default buttons, Item on Menu and Pass on RB, even if you've remapped
  them in the game's Key Configuration.

### Menus

The mod adds no cursor keys: use the game's own. It speaks what the game's cursor does.

- Title menu: the item with its position, and "Main menu" in front the first time, such as "Main menu, New Game, 1 of
  4".
- The menu during play: "Menu, Equipment, 3 of 9", then each move, such as "Party, 4 of 9". The entries, in order:
  Skill, Item, Equipment, Party, Follower, Quest, Calendar, Memorandum, System. The names are the mod's own wording, as
  the game draws them as pictures.
- With `partyLevel` on (the default): on the Party screen, each member's level after their name.
- With `statusExpToNext` on (the default): a member's Status page says the EXP to their next level, such as "15985 EXP to
  next level", instead of their total EXP. ATK and DEF aren't said yet.
- The System menu's row for the game's settings is called "Settings". The game's own settings screens say their values
  as you move, such as Custom, 100% or SMAA in Graphics.
- With `storyList` on (the default): the System menu's Story list says "Story" as it opens, then each entry's title and
  position, such as "Death of a King, 1 of 42". Off, "Story" and the position alone. Opening an entry says its title,
  page count and first page, like a tutorial pop-up, then each page as you turn to it, "Page 2 of 2" and its text; `R`
  or `X` says the page again. `[NEEDS VERIFICATION]` By ear: that the pop-up's title matches the entry opened.
- With `memorandumList` on (the default): the Memorandum list says "Memorandum" as it opens, then each entry's title and
  position. Off, "Memorandum" and the position alone. The tabs aren't said yet. `[NEEDS VERIFICATION]` By ear: that
  each title matches the entry on screen.
- With `archetypeTreeList` on (the default): on the Archetype Tree, the travel map list's keys (`U` and `Y`, or `LB` with
  the D-pad) move the cursor from archetype to archetype in tree order, one lineage after another, and say each one's
  name, the rank the character has earned in it or "not studied", and its position, such as "Brute, rank 12, 5 of 12".
  One the screen shows as "Unknown" is said as "Unknown" and its position; `F3` or `R3` there starts with what unlocks
  it ("Unlock Condition, Maria rank 5"). It wraps with "First" or "Last". Whether one not studied can be studied yet
  isn't said. `LB` alone switches character when you let it go, not as you press it, so the chord stays on the same
  character. `[NEEDS VERIFICATION]` By ear.
- Buttons the game's text shows as icons are said by name, such as RB, Y, Menu, or the command wheel's Item and Pass.
- Any other menu screen: the position and the list's length, such as "4 of 8", or the position alone when the length
  can't be read.
- With `menuKeysOnOpen` on (the default): as the menus open, after the first screen's line, the mod's keys that work in
  menus, with your bindings, such as "Keys in menus. Read the focused item's details: F3, or R3 on the pad." Not on the
  title screen. `F1` says them at any time. The game's own button prompts at the bottom of the screen aren't read yet.
  `[NEEDS VERIFICATION]` By ear.
- With `tutorialGuidance` on (the default): after the last page of some chapter 1 tutorial pop-ups, "From the mod:" and what
  the mod says on that screen or system, such as what it says in the field or on the save screen.
  `[NEEDS VERIFICATION]` By ear, and which tutorials have it.
- Coming (on `main`, not in a release yet): settings rows by name, the settings confirm questions, the key configuration
  grid's column and row, and tutorial pop-ups (their title, how many pages, and the first page; each page you turn to is
  read as "Page 2 of 3"). `[NEEDS VERIFICATION]` By ear.

### Braille

There is no braille setting. Each announcement goes to your screen reader's speech and braille together, where it
supports that, and to speech alone where it doesn't.

## What works and what doesn't, by chapter

The game has no chapters: "chapter" is the mod's own word for one of the game's main missions. Chapter 1 runs from a
new game to the end of the first main mission, when you arrive in Grand Trad.

The mod is not tied to a chapter yet. In any part of the game, with `v0.1.0` or the code on `main`:

Works:

- Dialogue, reply choices and the dialogue keys.
- The title menu, the menu during play and most other menu lists.
- What is near, where you are, and guidance to the objective, in the field.
- Battles: each hit, the command wheel, the enemy keys, the party keys and the results.
- The key that reads a name you typed back, the update notice, and the voiced-lines and sound cue settings.

Not yet: shops, the "New entry" pop-ups, and more listed in [Known issues](known-issues.md).

This list is kept in step with each release's notes in [`CHANGELOG.md`](../../../CHANGELOG.md), which also lists what
is on `main` and not yet released. A per-chapter list starts when the first chapter is played through blind.

## Related

- [Install the mod](../how-to/install-the-mod.md)
- [Troubleshoot the mod](../how-to/troubleshoot.md)
- [Sound cues](sound-cues.md)
