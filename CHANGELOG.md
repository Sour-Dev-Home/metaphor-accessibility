# Changelog

What changed for players, newest first. It lists only what you would notice in the game or the installer. How the mod
is built is in [the contributor docs](docs/contributors/README.md). The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Lines tagged `[NEEDS VERIFICATION by ear]` have not been heard in the game with a screen reader yet. The maintainer
checks them in the first game session and removes the tag.

New entries wait as files in [changelog.d](changelog.d/README.md) until a release joins them under a version below.

## Unreleased

## 0.0.1-unstable.7 - 2026-12-03

### Added

- **Speech policy, testing.** With `speech.policy` on, your own moves and keys cut what is being said, while notices,
  callouts, help lines, the target line and battle events wait their turn and are dropped after 5 seconds of waiting;
  an enemy noticing you or an ambush cuts anything but dialogue, and a line said again within 2 seconds is said once,
  except keys and dialogue (#1326). Covers the first set of lines; the rest follow. [NEEDS VERIFICATION by ear]
- **Opened chests as objects (testing).** With `openedChests` on, a chest you have already opened is said as "Object"
  under Examine instead of "Chest, in reach", and the sonar still sounds it so you don't walk into it (#1306).
  [NEEDS VERIFICATION by ear]
- **People in the reach callout, testing.** With `field.peopleReach` on, a person you come up to is said like a door
  or chest: "Testa, in reach", or "Person, in reach" without a name; someone walking along with you isn't (#1168).
  `[NEEDS VERIFICATION by ear]`
- **Party levels.** With the testing setting Party levels on, each member on the camp Party screen says their level
  after their name (#1101).
- **Battle results say the EXP gained (testing).** With `battleRewardExp` on, the money line as the results close
  starts with the EXP and archetype EXP the battle gave, in words a screen reader says clearly: "Gained 1067
  experience, 467 archetype experience, 444 money, …" (#1092).
- **Battle results said while the results screen is up (testing).** With `battleResultsScreen` on, the rewards line
  comes from the screen's own numbers as it opens, not after it closes; the old line stays the fallback (#1092).
- **Graphics settings say their values.** Graphics Quality, Rendering Scale and Anti-Aliasing now say their setting,
  such as Custom, 100% or SMAA (#1087). Ambient Occlusion and Texture Quality say theirs with the testing setting on.
- **Things to check as examine points (testing).** With `checkPrompts` on, something the game stores as a person but
  prompts you to check, such as a shop's igniter, is said as "Something to examine" under Examine in the nearby list,
  not as a person (#949). [NEEDS VERIFICATION by ear]
- **Examine points (testing).** With `examinePoints` on, the places the game lets you examine, such as a shop window,
  a flower bed or the Luxurious Inn you can't enter, are listed under Examine in the nearby list by the game's name for
  them, even where nothing else stands (#949). [NEEDS VERIFICATION by ear]
- **Equipment gear names and stats.** With `equipmentMenu` on, the list of gear to swap in says each row's item, not
  only its position, and the details key on a slot or a list row says the item's stats (ATK and HIT, or DEF and EVA)
  before its description (#923, #932). [NEEDS VERIFICATION by ear]
- **A sound for each enemy, testing.** With `speech.battleHitSlotSounds` on and hits saying only their number, an
  enemy's hit plays its own sound in the centre: one quick note for the first enemy, two for the second, up to six,
  each a little higher (#855). `[NEEDS VERIFICATION by ear]`
- **The cutscene "Skip?" question works in Release, and from Escape.** With `speech.skipSceneQuestion` on, the
  question is said when Start or Escape opens the skip menu, no longer only in development builds (#809).
  `[NEEDS VERIFICATION by ear]`
- **Field Result box and "Battle!", testing.** With `fieldResult` on, defeating a field enemy says what it gave:
  "Result: 47 experience, 23 archetype experience, 63 money and 92 MAG". With `battleBegins` on, a battle that starts
  without an ambush, as after a field strike, says "Battle!" (#696). `[NEEDS VERIFICATION by ear]`
- **Enemy sight zones (testing).** With `field.sightZones` on, a soft sizzle from a field enemy's side when you come
  near the edge of what it can see before it has noticed you, louder the nearer you are, so you can sneak up behind it
  for the first strike or keep clear. It stops once the enemy notices you (#693). [NEEDS VERIFICATION by ear]
- **Names for things to examine (testing).** With `examineNames` on, a thing the nearby list says as something to
  examine takes the name the game gives the examine point beside it, such as "Shop Igniter" or "Unidentified Corpse"
  (#687). Names in the names table still come first. [NEEDS VERIFICATION by ear]
- **Names for people and doors (testing).** With `peopleNames` on, a person in the nearby list is called by the name
  the game gives them rather than "Person"; with `doorNames` on, a door is "Door to" the place the game says it leads
  (#687). Someone or a door the game gives no name keeps the plain word, and the names table still comes first.
  [NEEDS VERIFICATION by ear]
- **New archetypes are said (testing).** With `newArchetype` on, a member awakening to or learning an archetype says
  "New archetype for Strohl: Warrior". Development builds only until heard in a session (#625) [NEEDS VERIFICATION by
  ear].
- **Battle's Analyse screen speaks (testing).** With `battleAnalyse` on, Analyse says the enemy's name, its level, HP
  and the affinities you have found (with `battleAffinities` on), its skills as you move, the new enemy when you
  switch, and on the details key the skill's description and the enemy's spoils. The enemy's
  race isn't read yet (#255) [NEEDS VERIFICATION by ear].
- **Status page, testing.** With `speech.statusPage` on, Y on the camp Party list says "Status", the member's name,
  level, HP, MP and St, Ma, En, Ag and Lk, and LB and RB say the same for each member you switch to (#218, #156).
  [NEEDS VERIFICATION by ear]
- **Equipment says which gear is equipped.** With `equipmentMenu` on, the list of gear for a slot says "equipped" on
  the item the character is wearing, which the screen marks with an E (#217). [NEEDS VERIFICATION by ear]
- **Shop item descriptions, testing.** In the shop's Buy and Sell lists, the details key (F, or R3 on the pad) reads the
  focused row's description. Off by default; turn on `shopDescriptions` (#197).
- **Shop prices and quantities, testing.** Each Buy and Sell row says its price and how many you own, and the quantity
  step says the count and the total as you change it (development builds only until heard). After a purchase or sale
  it says the total and the money left. Off by default; turn on `shopValues` (#197).
- **Calendar month, testing.** The Calendar says the month it shows when it opens ("Calendar, month 6, …") and when
  the month changes. Off by default; turn on `calendarMonth` (#193).
- **Strike in reach (testing).** With `field.strikeReach` on, a short bright cue from the enemy's side when a field
  enemy comes within reach of your strike in front of you, so attacking then lands the first strike (#186).
- **Battle spoils and level-ups, testing.** With `battleResultsScreen` on, the results line ends with the items the
  screen shows, such as "Spoils: Healing Herb, 2 Copper Ore". With `battleLevelUps` on, each member who leveled up is
  said after a won battle: "Strohl leveled up, 11 to 12" (#166). `[NEEDS VERIFICATION by ear]`
- **Battle skill Weak tag, testing.** The battle skill list says "Weak" after a skill whose element is a weakness you
  have found on the enemy you are targeting, such as "Agi, 4 MP, Weak, 2 of 6" (any weakness with `battleAffinitiesFoundOnly` off). Turn it on with `battleSkillWeak` in
  the settings file's `speech` object (#165). `[NEEDS VERIFICATION by ear]`
- **Battle says a new condition (testing).** With `battleConditions` on, a hit that gives an enemy or party member a
  new condition says it by the game's own name, "Second enemy, Poison"; one the game has no name for is said by
  number, "Enemy, new condition 3" (#164) [NEEDS VERIFICATION by ear].
- **Item menu counts, testing.** The Item screen's list says how many of each item you hold after its name, such as
  "Healing Herb, 3, 2 of 12". Off by default; turn on `itemMenuCounts` (#158). `[NEEDS VERIFICATION by ear]`
- **Status page stats with equipment, EXP and conditions, testing.** With `speech.statusPage` on, the Status page's St
  to Lk now include what equipment adds, as the page shows them, followed by the character's EXP and any conditions
  (#156). ATK, DEF and EXP to the next level aren't said yet. [NEEDS VERIFICATION by ear]
- **Item names in lines, testing.** A line that names an item ("I handed the flask of Parchwater to Edeni.") says the
  item instead of "item". Off by default; turn on `moreTermNames` (#83).

### Changed

- **On by default after the by-ear check.** People in the reach callout, door names, names for things to examine, the
  Field Result box, "Battle!", the battle target cursor, item menu counts, Skill menu Synthesis needs and the status
  page are now on by default; they are no longer testing.
- **Button names follow your bindings.** Tutorial text that shows a button icon now says the button you have bound to
  that action, so Lock On moved to RB says RB (#1229). If the bindings can't be read, or several actions that share the
  icon were moved to different buttons, it says the default button.
- **A field chain kill says "Chain hit, defeated".** It was "Chain defeated", which sounded cut off (#1154).
- **The default wall noise is about 2 dB louder.** The noise hum was a little quiet even at the top wall volume.
  The pad and tones keep their level (#1085).
- **Menu prompts removed.** The testing setting `speech.menuPrompts` is gone: menu screens no longer say "Which item?",
  "Change whose gear?", "Whose skill?" or "Who shall join you in battle?" when they open (#907). A leftover value in
  your settings file is ignored.
- **A stunned enemy's skipped turn is said short.** In place of "Bow Scourge Malmorta cannot move due to Stun!" the
  battle banner says "Second enemy is stunned", by the enemy's place, or "Enemy stunned" when its place isn't known
  (#772). `[NEEDS VERIFICATION by ear]`
- **Smoother enemy sight-zone sounds (testing).** `field.sightZoneSound` picks what the sight-zone warning plays: swell
  (the default: a breathy rush over a soft D major chord, rising and falling every 2 s), pulse (a soft tone that swells
  in and out), thump (a muted heartbeat-like double thump) or sizzle (the first sound). All play at the same level, and
  the warning now starts about 1000 units outside an enemy's sight, up from 500 (#693). `[NEEDS VERIFICATION by ear]`
- **Shop, four fixes (testing, `shopValues`).** The details key on a Buy or Sell row now says a weapon's or armour's stats
  ("Attack 299, Accuracy 99.") before the description; the Buy/Cancel and Sell/Cancel box keeps its row names when you
  move or come back from the quantity step; the quantity box says its starting count and total when it opens; and a
  quantity line is said only when the count or the price changes (#197).
- **More buttons said by name.** Game text that shows a button icon now says RB for the local map and Y for Gallica's
  help, and the battle command wheel's controller line says Item on Menu and Pass on RB (#109, #1094). These are the
  default bindings; a remapped pad still hears them.

### Fixed

- **Weak tag and affinities with the Analyse-all ability.** Once the follower ability that unlocks Analyse data for
  all enemies is yours, the battle skill list's "Weak" and the enemy affinity lines count every affinity of an enemy it
  covers as found, as the screen does, not only those hit in battle (#1409). `[NEEDS VERIFICATION by ear]`
- **Lines said together are all heard on the Windows voice.** With the OneCore voice (no screen reader running), a
  burst of lines, such as the battle results and each rank-up, or a list row and its description, played only its last
  line; now each is said in turn (#1327). `[NEEDS VERIFICATION by ear]`
- **Both lines of a corner exchange are said.** Two different scripted lines opened a millisecond apart are an
  exchange and both are said; the same line twice, or a scripted line and a party bark for one event, say the first
  only (#1325, #926). `[NEEDS VERIFICATION by ear]`
- **Voiced party lines in the field's corner no longer talk over the voice.** Lines such as "We've been spotted!"
  follow the Voiced lines setting; with `auto` and English voice they aren't read (#1245). `[NEEDS VERIFICATION by ear]`
- **Battle results no longer say wrong EXP, money and MAG (testing).** The line after "Victory" summed the enemy
  tables, which isn't what the game awards; money and MAG are now said once, from the purse, as the results close
  (#1092).
- **Return to Title from the System menu asks its question.** The yes/no dialog now says the Return to Title
  question before Yes and No, as the quick menu's already did (#1089). `[NEEDS VERIFICATION by ear]`
- **"Enemy noticed you" covers more chases (testing).** With `field.enemyAwareness` on, the cue now also plays when an
  enemy goes straight into an attack without the game's discovery step, and the enemy-sight-zone warning goes quiet then
  too (#649). `[NEEDS VERIFICATION by ear]`
- **Analyse and the enemy lines say the affinities the game shows (testing).** Found affinities now come from the
  game's own record, so ones found in earlier battles or sessions are said too, not only those this session saw
  (#255) [NEEDS VERIFICATION by ear].
- **Mastery lines name the member.** After a member masters an archetype, "name's mastery has resulted in continued
  growth!" now says that member, the main character speaks under the name you typed rather than "Protagonist", and
  "Max HP increased by value!" leaves out the amount it can't read yet (#108). `[NEEDS VERIFICATION by ear]`
- **Shop icons and mastery notices are quieter.** A shop icon says nothing instead of "shop" before a facility's name,
  and the mastery notice no longer starts with the main character's name as a speaker (#108).
  `[NEEDS VERIFICATION by ear]`

## 0.0.1-unstable.6 - 2026-11-30

### Added

- **Change keys in F2** (testing, off by default): under Controls and keys, a row for each mod key says where it
  works; `Enter` or `A`, then the new key, changes it, and a key another action uses in the same place asks to swap
  them. `Delete` or `X` puts a key back, and "Reset all keys" puts them all back. Settings files now take any key,
  such as `"Space"`, `"Numpad3"` or a Windows code like `"0xBA"` (#1166).
- **First-time tips are said once.** The menus' keys, behind the testing setting `menuKeysOnOpen`, now say on the
  first opening only, not every one. The mod remembers which tips it has said in `tipsHeard` in the settings file, and
  the settings menu's "Replay tips" row makes them say again (#1109). With an NVDA that reports speaking (its `NvdaController3`
  interface), ZoomText or the Windows voices, a tip is remembered only once spoken in full, so one cut off
  by the next line is said again next time; with JAWS or an older NVDA it is remembered when queued. `[NEEDS VERIFICATION by ear]`
- **Name entry: A as Enter, testing.** Behind `nameEntryPadEnter`, pressing A on the pad on the name entry screen also
  presses Enter once, so a name can be finished with only a controller (#1106, ADR 0028). `[NEEDS VERIFICATION by ear]`
- **Settings values on focus, testing.** With `settingsValues` on, most System settings rows, the Sound volumes and
  Graphics' brightness say their current value as the cursor reaches them, before any change, with on/off rows saying
  On or Off (#1087) [NEEDS VERIFICATION by ear].
- **Layered sonar sounds.** Sound set 3 (`soundSet` 3) plays the sonar in three layers an octave apart: a
  long low tone for exits, a swelling bell hum for objects and two mallet notes for people. Exits now sound every
  second loop (`sonarExitEvery`), and `sonarPitch` moves every sonar sound up or down by up to 6 semitones for when it
  clashes with the music (#1085). [NEEDS VERIFICATION by ear]
- **Controller buttons stop ongoing speech.** Pressing a controller button stops whatever announcement is being read
  before what that button opens is spoken, excluding triggers (`LT` and `RT`) and held chord buttons (`LB` and `RB`).
  Heard in the game on 2026-11-29; the setting `padSpeechStop` is now on by default (#1036).
- **Near-field pan glide, sharper centre pan and head-shadow far ear** (testing: `field.nearFieldPan`,
  `field.sharpCentrePan`, `field.headShadow`): close things glide smoothly across stereo as you walk past, straight
  ahead aligns more sharply, and the far ear stays quieter, slightly delayed and low-passed instead of silent (#1035)
  [NEEDS VERIFICATION by ear].
- **Tutorials say what the mod says there.** Behind the testing setting `tutorialGuidance` (off by default), the last
  page of some chapter 1 tutorial pop-ups ends with "From the mod:" and what the mod says on that screen or system.
  The game turns a pop-up's pages where the mod can't hook, so these follow the last page instead of being pages of
  their own (#1030). `[NEEDS VERIFICATION by ear]`
- **Menus say the mod's keys as they open.** Behind the testing setting `menuKeysOnOpen` (off by default), opening the
  menus says the mod's keys that work in menus, with your bindings, after the first screen's line (#1029).
  `[NEEDS VERIFICATION by ear]`
- **Map cursor options** (testing, each its own setting, off by default): north up, so the arrows move it north, west,
  south and east whatever the camera does; hear the sonar and wall tones from the cursor; walls stop it, saying Wall;
  and `H` while it is out walks you to it with auto-walk (#1028).
- **Battle move names, testing.** Behind `battleMoveNames`, the skill a battle's move banner shows is said by name as
  it is used, before its hits, an enemy's or the party's own (#954). `[NEEDS VERIFICATION by ear]`
- **The L3 hold time in battle is a setting.** `limits.battle.statusHold` sets how long `L3` is held before it says
  the party's status instead of reaching the game; 300 milliseconds by default (#941).
- **Battle item counts, testing.** The battle item list says how many of each item you hold after its name, such as
  "Robust Remedy, 11, 1 of 14". Turn it on with `battleItemCounts` in the settings file's `speech` object (#937).
  `[NEEDS VERIFICATION by ear]`
- **Archetype Tree details:** on the tree, the details key (F, or R3 on the pad) says whether the focused archetype is
  studied, or the game's requirement line and the archetypes it needs (#933). [NEEDS VERIFICATION by ear]
- **The nearby list's range is a setting.** `field.nearbyRadius` in `limits` sets how many steps the nearby list
  looks, 5 to 60, 30 by default as before, and shows in the settings menu (#931). `[NEEDS VERIFICATION by ear]`
- **Blocked bump sound** (`field.blockedBump`): a low thud when a move key or the left stick is held in free
  roam for 0.4 seconds with no movement, repeating at most once a second (#929).
- **Continuous field sonar and A/B sound sets** (testing: `field.sonar`, `field.soundFiles`): steady stereo voices for
  up to the 3 nearest people, objects and exits (at most 2 of a kind) with voice-like murmur, shimmer and draft
  timbres, warm wall pads, distance and height shaping, `always` / `held` / `off` modes (`field.sonarMode`), A/B sound
  sets (`field.soundSet`) and `F5` reload (#928) [NEEDS VERIFICATION by ear].
- **The game can go quieter while the mod's settings menu is open.** Its volume in Windows' per-app mixer drops to about
  a third and comes back on close; if the game ends while it's lowered, the next start puts it back. Being tested
  behind `settingsMenuQuietGame` (#927). `[NEEDS VERIFICATION by ear]`
- **Equipment item names:** while testing, a slot's item list says each item's name before its position, from the
  names the game fetches for the rows on view (#923). [NEEDS VERIFICATION by ear]
- **Narration and day count.** With the new `narration` setting (testing, off by default), the day count ("1 day
  remains") and the arrival narration are said, with no speaker and after the line being said, not over it. #908
  [NEEDS VERIFICATION by ear]
- **Menu help lines and descriptions, while tested (off by default)**: the Item and Equipment screens say their prompt
  when they open; F, or R3 on the pad, reads the quick menu row's help line, an item's or worn gear's description, and a
  Settings row's help line, all from text the game already fetched; the quick menu can say its help after each row
  (#907, #560). `[NEEDS VERIFICATION by ear]`
- **A sound library in the settings menu plays each mod cue with its name.** Behind the testing setting
  `soundLibrary`, a Sound library section in the F2 settings menu lists every mod sound cue and plays it on focus or
  Enter/A with its spoken name and meaning (#906, #651). `[NEEDS VERIFICATION by ear]`
- **Landmarks, testing.** Behind `landmarks`, the four nearest named exits on the map, however far, each give a quiet
  chime in turn every few seconds, so you can tell which way they are (#905). `[NEEDS VERIFICATION by ear]`
- **Front and back, and height, in the navigation sounds (testing).** The sonar, wall tones and route pings are
  brighter, reaching up to about 12 kHz, each family in its own colour. `field.behindMuffle` makes those sounds and the
  guidance beep duller and a little quieter when they come from behind; `field.turnPings` plays the sonar's last ping
  and a recent route ping again when you turn the camera; `field.heightPan` moves a sound nearer the centre the farther
  above or below you it is. The angles are `field.behindMuffleDegrees` and `field.turnPingDegrees` in `limits`
  (#903, #839, #650). `[NEEDS VERIFICATION by ear]`
- **Movie subtitles.** With the new `movieSubtitles` setting (testing, off by default), the subtitles of animated
  cutscenes, such as the opening movie, are said in order, with no speaker and after the line being said, not over
  it. #888 [NEEDS VERIFICATION by ear]
- **Dialogue keys: stop, who, line.** Behind the testing setting `dialogueKeys`, in dialogue `P` stops the speech, `O`
  says who is speaking and `U` says the line on screen, even with the reader off (#879). `[NEEDS VERIFICATION by ear]`
- **A map cursor with bookmarks, testing.** Behind `mapCursor`, hold `V` and use the arrow keys, or hold `LB` and push
  the right stick, to move a cursor over the map 5 steps at a time; it says what is there, open floor or wall, and how
  far and which way it is from you, and goes back to you when you let go. While it is out, `B` (`LB` with `R3`)
  bookmarks the spot for this map, `K` and `J` jump to this map's bookmarks, and `G` guides you there with the beep.
  Bookmarks are kept in `map-bookmarks.json` beside the settings file (#877). `[NEEDS VERIFICATION by ear]`
- **A short spoken setup on the first launch.** Behind the testing setting `firstLaunchSetup` (off by default), after
  the welcome the mod says its speech works, asks for full or brief speech (positions on or off) with `Enter` or `A`
  and `Escape` or `B`, saves it, and says where the mod's settings and key help are. The settings menu's Setup section
  runs it again, and is the only way in when the setting is turned on after the first launch (#876).
  `[NEEDS VERIFICATION by ear]`
- **The last session's log is kept.** Starting the game keeps the previous `report-log.txt` as
  `report-log.previous.txt`, so a bug you report after restarting is still in the log (#872).
- **A help key, testing.** `F1`, or `LT` and `RT` held then `Y`, says the mod's keys that work where you are, in
  dialogue, a menu, the field, a battle or the settings menu, with their current bindings. Turn it on with `keyHelp`
  in the settings file's `speech` object (#868). `[NEEDS VERIFICATION by ear]`
- **Battle item tabs, testing.** The battle item list says its tab's name when it opens and when `LB` or `RB`
  switches tabs. Turn it on with `battleItemTabs` in the settings file's `speech` object (#851).
  `[NEEDS VERIFICATION by ear]`
- **Navigation sound files (testing):** with `field.soundFiles` on, the sonar, wall tones and route pings play the
  mod's own sound files from `data/sounds`, which now ship with the mod, instead of plain tones; a missing or damaged
  file plays its tone (#841). [NEEDS VERIFICATION by ear]
- **Route pings.** Each step in the nearby list plays a ping from the place's direction: two high notes when the way is
  straight, two rising notes from the next corner when it bends, one low note when there is no path (#831). Testing:
  `routePings`. `[NEEDS VERIFICATION by ear]`
- **Wall tones.** A low steady tone for each wall near you, ahead, behind, left and right of the screen, louder as the
  wall nears; silent, and said once, on maps with no walking map. The sonar waits while the guidance beep guides or a
  route ping sounds, and the wall tones play softer then (#830). Testing: `wallTones`. `[NEEDS VERIFICATION by ear]`
- **Camera tilt warning.** The field says "Camera looking down" or "Camera looking up" when the camera tilts past a
  limit you can set, "Camera level" when it comes back, and "where am I" ends with the camera's tilt (#828). Testing:
  `cameraTilt`. `[NEEDS VERIFICATION by ear]`
- **Field sonar.** The field plays a short tone for the people, objects and exits nearby, a pitch for each kind, from
  the side it is on screen and louder when nearer: one at a time, cycling through what's nearby, nearest first. Set
  `field.sonarPings` in the settings file's `limits` to hear the nearest few in a row instead (#827). Testing: `sonar`.
  `[NEEDS VERIFICATION by ear]`
- **Clearer bug reports.** `report-log.txt` now starts with one line per part of the mod (speech, settings, sounds,
  updates, hooks and the game tables it reads) saying how it started and how long the slow steps took, names each
  value the mod can't map yet once, and replaces the names you typed for your characters with `<name>`, as it already
  did your user name. A new page explains how to find Windows' own crash details for the game without admin rights:
  [Find crash details](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/find-crash-details.md)
  (#824).
- **The Tutorials list says each tutorial's title.** System > Tutorials says each row's title and place ("Walking
  About, 3 of 23"), and a tutorial pop-up's last page ends with the key that says the mod's keys for where you are
  (#806). Still being tested: the `tutorialList` and `tutorialKeyHint` settings are off for now.
  `[NEEDS VERIFICATION by ear]`
- **Save slots say their date and playtime.** Behind the testing setting `saveSlotDetails`, each save and load slot
  says its in-game date and playtime, read from its save file without changing it, and the details key (R3, or F)
  adds the weekday and time of day. The place and level aren't read yet (#773, #934). `[NEEDS VERIFICATION by ear]`
- **Stunned field enemies are said.** When an enemy near you in the field is stunned, the mod says "Enemy stunned"
  once, so you know it can be struck into a battle with the advantage. Testing, off by default:
  `field.stunCallouts` (#772). `[NEEDS VERIFICATION by ear]`
- **Battle's Order menu is read.** The menu LB opens in a battle says Party, Tactics or Escape and its position as you
  move, and its Tactics submenu says each tactic's name (#771). Testing: `battleOrderMenu`.
  `[NEEDS VERIFICATION by ear]`
- **Enemy HP keys in battle, for testing.** With the `battleEnemyKeys` setting on, `K` and `J` step to the next or
  previous enemy hit and say its HP, such as "Second enemy, 50 of 300", and `L` says every enemy's in one line. With
  `battleEnemyPad` on, `LB` held with D-pad `Down`, `Up` or `Left` does the same. `F` and the right stick press stay
  with the game in battle (#767). `[NEEDS VERIFICATION by ear]`
- **Duplicate key or pad-chord bindings are caught.** When two actions in the same place are bound to the same key or
  button chord in `settings.json`, at launch or on reload, the mod speaks and logs the clash once, keeps the first
  action bound, and leaves the later one unbound until fixed (#755).
- **A spoken settings menu, testing.** `F2`, or `LT` and `RT` held then `View`, opens the mod's own settings on any
  screen: each setting says its name and value, `Left` and `Right` change it and save it to `settings.json` at once,
  and `F` or `R3` says what it does. The game gets no input while it is open. Turn it on with `settingsMenu` in the
  settings file's `speech` object (#754). `[NEEDS VERIFICATION by ear]`
- **The System menu and the shop are named.** The in-game System menu says each row (Load, Save, Tutorial, Story, Config,
  Return to Title) and the shop's top menu says Buy, Sell, Appraise or Listen. Buy and Sell rows say their item's
  name where it is known (not weapons or armour yet); prices and counts are not read. Opening a quest no longer says
  "1 of 9" (#733, #736, #197, #194). `[NEEDS VERIFICATION by ear]`
- **Dialogue choices say how many options, not all of them.** When a choice opens, the mod says "Choice, 3 options"
  and then the focused option, instead of reading every option at once. Move the cursor to hear the others (#730).
- **Field sounds wait while the game takes over.** The guiding beep and "in reach" call-outs go quiet when a menu,
  dialogue or cutscene starts, and the beep picks up again toward the same thing when you can walk again, unless you
  are on another map by then (#702). The beep waits a second after you can walk again, so a pause between the lines of
  a scene doesn't bring it back (#709). Whether a scripted walk quiets them too isn't known yet.
- **Scan by direction:** hold RB and push the right stick to hear the nearest thing that way, such as "Left: Chest,
  3 steps left"; the camera stays still. On the keyboard, U says the nearest thing ahead, left, right and behind.
  Still being tested, so it's off unless you turn on `field.stickScan`
  ([#701](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/701)). [NEEDS VERIFICATION by ear]
- **Compass directions:** the nearby list can say compass points, such as "north-east", that stay the same however
  the camera turns. North is the top of the game's map. Still being tested, so it's off unless you turn on
  `field.compass` ([#700](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/700)). [NEEDS VERIFICATION by ear]
- **Battle enemy looks, testing.** Behind `battleEnemyLooks`, `I` in a battle says what the enemy the enemy keys are
  on looks like, from descriptions written for the mod and keyed by the enemy's name, or by its enemy id for a variant
  that looks different; none are written yet, so it says the name and "no description yet" (#699).
  `[NEEDS VERIFICATION by ear]`
- **Nearby categories, and names for things that aren't people.** In the field, `]` and `[` move the nearby list
  between Everything, People, Doors and exits, Chests and items, Enemies and Examine; `N`, the steps and `G` keep to
  the category (#697). Contributors can name a thing on a map, such as a display case that talks, so the list says
  its name and kind instead of "Person" (#687). `[NEEDS VERIFICATION by ear]`
- **Field strikes are said.** Behind the testing setting `fieldStrikes`, a strike that takes HP from a field enemy says
  "Hit", and one that takes the last says "Defeated" (#696). `[NEEDS VERIFICATION by ear]`
- **Battle banners are read.** The short banner during a turn, such as a boss powering up, "Attack rose!", "Not
  enough MP!" or "Gained one Turn Icon!", is read once, after the hits. A name in it isn't read yet. The setting
  `speech.battleBanners` turns it off (#692, #661). `[NEEDS VERIFICATION by ear]`
- **The game's message log says where you are.** Behind the testing setting `messageLog`, opening the message log
  says its name and the focused line's position, and each move the new position; the lines' words are still to come
  (#685). `[NEEDS VERIFICATION by ear]`
- **Closing a conversation stops its line.** When you close the dialogue window before a line has finished, the line
  stops, as a screen reader stops when you move away. What the next screen says still plays (#676).
- **The installer says where the mod is.** At the end of an install it says the mod's folder, naming your own folders
  ("your AppData folder, Local, Programs, Reloaded-II, ...") instead of reading out the path, and that `uninstall.cmd`
  in that folder removes the mod (#675). `[NEEDS VERIFICATION by ear]`
- **The install check says the mod's version.** `check-install.ps1`, which the installer also runs at the end, now says
  "The mod is version ..." for the copy in Reloaded-II's mods folder, so you can hear which one you have (#674).
  `[NEEDS VERIFICATION by ear]`
- **The installer asks how much of the screen you can see.** None keeps every part of the mod on. Some keeps menus,
  dialogue and battle on, without the automatic call-outs in the field, the corner advice or the guidance beep. Most
  says only what is hard to read, such as tutorials, battle numbers and affinities, with the mod's sounds off. Any
  setting can still be changed afterwards, and an install over an earlier one keeps your settings unless you choose to replace them (#663).
  `[NEEDS VERIFICATION by ear]`
- **The load message can be turned off.** `speech.loadMessage` set to `false` leaves out "Metaphor accessibility
  loaded" as the game starts. A line saying the mod is off, or that part of it couldn't start, is always said.
  ([#661](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/661))
- **The current mission.** When the main mission changes, the mod says `Mission:`, its title and its current
  objective, once you're back in the field, and `L` says it after the place name. After a save load, `L` names the
  area as well as the region, such as "Principality of Oceana, Forsaken Tower" (#658, #742, #743).
- **Guide me to the objective.** Behind the testing setting `objectiveGuidance`, `O` starts the guidance beep toward
  the current objective's marker on the map, placed from the game's own minimap data, or a hand-written waypoint; on a
  map the game gives no minimap it says "Objective guidance isn't ready for this area" (#652).
  `[NEEDS VERIFICATION by ear]`
- **Nearby height:** the nearby list can say "above" or "below" for a thing on another level, such as up a flight of
  stairs. Still being tested, so it's off unless you turn on `field.nearbyHeight`
  ([#650](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/650)). [NEEDS VERIFICATION by ear]
- **Enemy awareness sounds (testing):** with `field.enemyAwareness` on, a sharp sound from the enemy's side and
  "Enemy noticed you" when a field enemy notices you, and a falling sound when it gives up (#649). Which enemy states
  mean this is still a guess. [NEEDS VERIFICATION by ear]
- **Doors and chests in reach.** Walking up to a door or chest says "Door, in reach" on its own, once, where the
  game's action prompt would show; it's said again after you move away or turn and come back (#644).
  `[NEEDS VERIFICATION by ear]`
- **Sound cues can overlap and come from the left or right.** Two cues at once both play, and the mod can now hold a
  steady tone that moves and changes pitch, ready for guidance and wall sounds (#637). `[NEEDS VERIFICATION by ear]`
- **A status key.** In a battle, H, or L3 on the pad, pressed on its own, says each party member's HP, then the
  enemies' (#631). Outside a battle both keys reach the game as before, so L3 still recentres the world map.
  `[NEEDS VERIFICATION by ear]`
- **Ambushed battles are named (testing).** A battle the enemy starts by striking first says "Ambushed"
  (`speech.battleStart`, off until heard). The player's own advantage isn't told apart yet (#626).
  `[NEEDS VERIFICATION by ear]`
- **The level-up point screen, testing.** It says its heading and each stat's name, and `F` or `R3` reads the stat's
  description. Turn it on with `levelUpPoints` in the settings file's `speech` object (#624).
  `[NEEDS VERIFICATION by ear]`
- **The game-over screen is read.** Its voiced line is spoken, then "Fantasy is Dead. Press A to continue." once the
  voice ends; if you last used the keyboard it says "Press Space to continue" (#623). `[NEEDS VERIFICATION by ear]`
- **"Save complete" is read.** The small pop-up after saving is spoken (#622). `[NEEDS VERIFICATION by ear]`
- **A welcome on first launch.** The first time the game starts with the mod, the title screen says which version is
  running and that `N`, `L` and `G` are the field keys, once (#617). `[NEEDS VERIFICATION by ear]`
- **The mod is in Installed apps.** The install adds it to Installed apps in Windows Settings, for your user only and
  without admin rights; Uninstall there runs the mod's own uninstall, which also removes the entry (#614).
  `[NEEDS VERIFICATION by ear]`
- **An installer exe beside the zip.** Each release also carries one file, `metaphor-accessibility-VERSION-installer.exe`:
  open it and it says a welcome line, checks the files it carries ("Download checked"), and runs the same spoken
  installer as the zip, in its window. A damaged download says "This download is damaged" and installs nothing. It is
  not signed yet, so Windows warns before it runs (#608). `[NEEDS VERIFICATION by ear]`
- **Yes and No buttons.** The installer asks each question in a small window with Yes and No buttons, which your
  screen reader reads, instead of asking you to type an answer. Where it can't find the game, you choose
  `METAPHOR.exe` in Windows' Open window (#607). `[NEEDS VERIFICATION by ear]`
- **One file to open after extracting.** The zip's top level holds `Install Metaphor accessibility.cmd` beside the
  mod's folder: extract the zip and press Enter on it, with no search through the mod's files (#604).
  `[NEEDS VERIFICATION by ear]`
- **A mark key for reports.** Press `F8` when something goes wrong: two short clicks, and a numbered marker with the
  time goes into `report-log.txt`. The log also lists each screen and menu move the mod said nothing for. Nothing is
  sent anywhere. The Alpha feedback form asks when you pressed it (#597). `[NEEDS VERIFICATION by ear]`
- **Key Configuration bindings, testing.** Behind `keyConfigBindings`, the game's Key Configuration page says each
  action with its key or mouse button and its place, the device tab's name when you switch, the "press a key" prompt
  when you rebind, and only the new key once it is set (#589, #564). Controller bindings aren't named yet.
  `[NEEDS VERIFICATION by ear]`
- **Corner advice (testing).** `field.cornerAdvice` says the advice Gallica and the party give in the top-left corner
  as you roam, with the speaker's name, after the line before it (#587). `[NEEDS VERIFICATION by ear]`
- **Hear the name typed so far.** Behind the testing setting `nameReadBack`, R3 on the name entry screen reads back the
  name typed so far (#585). `[NEEDS VERIFICATION by ear]`
- **Update notice.** Once per game start the mod asks GitHub for its newest release, and the title screen says "A
  newer version of the mod is available:" and the version when there is one. It sends nothing about you;
  `"checkForUpdates": false` in `settings.json` turns it off. See
  [Turn off the update check](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/turn-off-the-update-check.md) (#576). `[NEEDS VERIFICATION by ear]`
- **Brightness question, testing.** With `speech.brightnessQuestion` on, B on the Screen Brightness setting says the
  dialog's question, "Confirm brightness?", before Yes and No (#562). `[NEEDS VERIFICATION by ear]`
- **Autosave notice (testing).** `speech.autosaveNotice` says "Autosaving" when the game autosaves in the field,
  after the dialogue or line before it (#543). `[NEEDS VERIFICATION by ear]`
- **Battle confirm prompts:** Retry says its question, then Yes or No; the other confirm prompt says "Confirm" then Yes or No
  (#262, #257). Testing setting `battleConfirms`. [NEEDS VERIFICATION by ear]
- **Battle skill costs and Synthesis list, testing.** Behind `battleSkillCosts`, the battle skill list says each
  skill's HP or MP cost after its name, such as "4 MP". Behind `battleSynthesis`, the Synthesis list says each
  Synthesis by name, with its turn icons and cost when both settings are on (#692, #260). `[NEEDS VERIFICATION by ear]`
- **Battle formation, testing.** Behind `battleFormation`, a battle says "row changed" with the member when a party
  member moves between the front and back row (#259). `[NEEDS VERIFICATION by ear]`
- **Battle party screen, testing.** Behind `battlePartyScreen`, the battle Order menu's Party screen says each
  member's name, HP and MP (#258). `[NEEDS VERIFICATION by ear]`
- **Knock-outs are said.** The hit that takes a party member to 0 HP adds "knocked out" ("Strohl 40, knocked out"), one
  that defeats an enemy adds "defeated", and a heal from 0 HP adds "revived" (#254). `[NEEDS VERIFICATION by ear]`
- **Battle enemy keys from the targeted enemy (testing).** With `speech.battleEnemyTarget` and
  `speech.battleEnemyList` on, `K`, `J` and `L` start from the enemy the target cursor is on, and from the first enemy
  when there is no target yet (#253). `[NEEDS VERIFICATION by ear]`
- **The battle turn line.** As each side's turn starts, the mod says "Your turn, 4 actions" or "Enemy turn"
  (`speech.battleTurnLine`) (#252).
- **The battle command wheel, read aloud.** Behind `battleCommandWheel`, `C` in a battle says the command
  wheel's commands with the keyboard key for each, and `LB` held with D-pad `Up` says them with the controller's
  buttons. `LB` with D-pad `Up` no longer steps to the enemy before; `J` still does (#252).
- **Sound cues can be turned off and their volume set.** The mod can now play short sounds of its own, explained in
  [sound cues](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/reference/sound-cues.md); `soundCues` and `soundCueVolume` in `settings.json` control
  them. The battle hit sounds arrive with spoken battle hits (#247, #636). `[NEEDS VERIFICATION by ear]`
- **The Archetype Tree, testing.** The character pick says each character, and the tree says each archetype its
  cursor reaches, with its line and rank. Turn it on with `archetypeTree` in the settings file's `speech` object
  (#220). `[NEEDS VERIFICATION by ear]`
- **Party menu is on.** The camp Party screen says its name and each member with their position; the setting
  `partyMenu` is now on by default. Heard in the game on 2026-11-29 for the Party screen; Status and Tactics still
  need work (#218).
- **The Equipment screen says names.** Each character row says the member and their archetype ("Strohl, Warrior, 2 of
  8"); in the slot list the first row says the archetype and the others their slot and what is worn in it ("Weapon,
  Broadsword, 2 of 5"); and taking an item another character wears asks the game's own question before the
  character's place. The list of items for a slot is still said by place (#217). `[NEEDS VERIFICATION by ear]`
- **The Item screen says each item and tab.** Opening the list says "Item", the tab and the focused row; each row says
  its item name and its place ("Tonic, 2 of 12"), including on the weapon, armour, gear and accessory tabs and after a
  wrap to the end, and switching tabs says the tab's name. Choosing who uses an item names each party member after the
  protagonist. Quantities are not said yet (#216). `[NEEDS VERIFICATION by ear]`
- **Skill menu is on.** The camp Skill screen says its name, each character and skill by name with its position, and
  the Archetype or Synthesis tab when it changes. Heard in the game on 2026-11-29; the setting `skillMenu` is now on by
  default (#215).
- **The Followers list says each follower.** Each row says the follower's name, their archetype and their place in the
  list. The rank and the rank-up notice aren't read yet (#199). Still being tested: the `followerList` setting is off
  for now. `[NEEDS VERIFICATION by ear]`
- **The quest list says each quest's name.** Each row says the quest's name and its place ("Wolf Hunt, 1 of 4"), and
  opening a quest says its name and description. Its state and deadline aren't read yet (#194). Still being tested:
  the `questList` setting is off for now. `[NEEDS VERIFICATION by ear]`
- **The Calendar says the day.** Opening the Calendar says "Calendar, Waters Day, day 12 of 30", and each move says the
  weekday and the day you land on (the five weekdays are as heard in a test session). The month, events and discounts
  aren't spoken yet (#193). `[NEEDS VERIFICATION by ear]`
- **Auto-walk:** while the guidance beep guides, H, or LB with Y on the pad, walks you toward it; any button, key or
  stick you press stops it, as do arriving, a line, a menu, a battle or a new area. It needs a controller connected.
  Still being tested, so it's off unless you turn on `field.autoWalk`
  ([#184](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/184)). [NEEDS VERIFICATION by ear]
- **A beep that guides you to something nearby.** In the field, `G`, or `LB` with the D-pad's Right, starts a
  repeating beep toward the thing you last stepped to, or the nearest you aren't already at: from its side, higher
  ahead, faster as you near it. It says when you reach it; press again to stop (#183). `K` and `J` step through the
  nearby list from the keyboard. `[NEEDS VERIFICATION by ear]`
- **What is near, and where am I.** In the field, `N` says the people, doors, chests and enemies near you, nearest
  first, with rough steps and a direction from the camera, as on screen (#686); `LB` with the D-pad's Down and Up
  steps through them. `L`, or `LB` with Left, says the place name the game last showed (#181). `[NEEDS VERIFICATION by ear]`
- **How a battle ended (testing).** "Victory", "Escaped" or "Defeated" as a battle ends (`speech.battleEnd`, off
  until heard). The results screen's EXP, money and spoils aren't read yet (#166). `[NEEDS VERIFICATION by ear]`
- **Battle affinities and reward EXP, testing.** Behind `battleAffinities`, the enemy keys and the target cursor add
  the affinities you have found by hitting that enemy with a skill this session, such as "weak to Fire, resists Ice";
  turn `battleAffinitiesFoundOnly` off to hear them all. Behind `battleRewardExp`, the rewards line adds the beaten
  enemies' EXP and archetype EXP from the game's tables (#164, #255, #166). `[NEEDS VERIFICATION by ear]`
- **Tutorial pop-ups say what they are.** When a tutorial opens, the mod reads its title, how many pages it has, and
  its first page. Each page you turn to is read as "Page 2 of 3" and its text (#118). `[NEEDS VERIFICATION by ear]`
- **Buttons named in tutorials.** Behind the testing setting `buttonNames`, the dash, dodge and Fae Sight buttons say
  RT, B and LT on a controller, and button icons say "key" after keyboard input (#109). `[NEEDS VERIFICATION by ear]`
- **No more gaps where the screen shows a skill, an item or a button.** Text that names a skill or a status condition
  now says its name, as after "Required Skill:". Items, Archetypes, attributes, buttons and other icons, which the mod
  can't name yet, say what kind of thing goes there ("item", "button") instead of leaving a gap, as does the action a
  new key binding clashes with (#108, #109, #564). `[NEEDS VERIFICATION by ear]`
- **A name the mod can't read says "name".** Behind the testing setting `nameStandIn`, a line's name tag whose name
  can't be read says "name" instead of leaving a gap (#107). `[NEEDS VERIFICATION by ear]`
- **Levels for positions, battle hits and speaker names.** `speech.positions` is `always` (as before), `firstFocus` or
  `never`; an older `true` or `false` still works. `speech.battleHitSpeech` is `summary` (as before), `numbers` or `both`;
  the last two are testing and work only with `battleHitNumbers` on, else they act as `summary`. `speech.speakerNames` is `onChange` (as before), `always` or `never`. All
  three are in the settings menu (#664). `[NEEDS VERIFICATION by ear]`
- **Settings for positions, enemy max HP and sound volumes.** `speech.positions` and `speech.battleEnemyMaxHp` leave out
  "of total" and "of max HP"; `limits.cues` sets the sonar, guidance beep and other sounds' volumes under
  `soundCueVolume`. Where am I says the camera tilt as its own line, and the tilt warning adds "press right stick to
  recenter" on the controller. Ctrl+R reads the typed name back, and the name question says it (#664, #854, #852, #856,
  #828, #585, #850). `[NEEDS VERIFICATION by ear]`
- **Save and load slots are read.** Each slot says "Slot 3"; the load list's first row says "Autosave". The place,
  playtime and whether a slot is empty aren't read yet (#622). `[NEEDS VERIFICATION by ear]`
- **Battle target cursor (testing).** With `speech.battleTargetSpeech` and `speech.battleEnemyList` on, moving the
  target cursor to an enemy says it with its HP and place: "Second enemy, 840 of 1320, 2 of 3" (#253).
  `[NEEDS VERIFICATION by ear]`
- **Battle start stun.** Behind `battleStartStun`, a battle that starts with enemies stunned says how many:
  "All 3 enemies stunned" (#772, #626).
- **Battle results text (testing).** With `battleResultsText` on, a won battle's results screen text, such as
  "Purification Result", is said once after "Victory", and the money line from `battleRewards` now says how much you
  hold: "Gained 240 money, 1240 in all, and 30 MAG" (#921).
- **Battle reserve list, testing.** Behind `battlePartyScreen`, the allies you can swap in from the Order menu's Party
  screen are said by name with their position (#922). `[NEEDS VERIFICATION by ear]`
- **Battle party swaps, testing.** Behind `battleFormation`, swapping a reserve ally in says who came in for whom:
  "Strohl, in for Hulkenberg" (#258). `[NEEDS VERIFICATION by ear]`
- **Battle banner names and rewards (testing).** `speech.battleBannerNames` says who a banner is about ("Bow Scourge
  Malmorta cannot move due to Stun!"), and `speech.battleRewards` says the money and MAG a won battle gave ("Gained 240
  money and 30 MAG"). EXP and spoils aren't read yet (#739, #166). `[NEEDS VERIFICATION by ear]`
- **Battle's skill and item lists are read**: "Skills" or "Items" as the list opens, then each skill or item's name
  and "n of total" as you move. F, or R3 on the pad, reads the focused one's description (#247). Past the first
  screen each row keeps its own name as the list scrolls; one whose name isn't known is said by its position.
  `[NEEDS VERIFICATION by ear]`
- **Battle hits are read.** Each hit says its damage, such as "34", or "34 healed". After the action, one line says
  who changed: party members by slot, such as "Ally 1 89, Ally 2 120", and each enemy with its HP left, numbered when
  there are several. Misses and blocked hits aren't read yet, and names aren't known yet (#247).
  `[NEEDS VERIFICATION by ear]`
- **Battle enemy list, turn counts, HP and MP key, hit numbers only (testing).** `speech.battleEnemyList` numbers a
  battle's enemies from its start and lets `K`, `J` and `L` take in every enemy, hit or not ("First enemy, 840 of 1320,
  1 of 3"). The turn line now cuts in ahead of queued hits, and a change in the turn icons mid-turn says the new count
  ("2 actions, 3 half"). `speech.battleHpMp` adds `M` for the party's HP and MP, and `speech.battleHitNumbers` says
  each hit's number alone with the hit sound placed left to right by enemy (#750, #252, #695, #692, #855).
  `[NEEDS VERIFICATION by ear]`

### Changed

- **More features on by default, and new sound defaults.** These passed by ear on 2026-11-30 and are now on in a
  normal install: the battle turn line, start stun, command wheel and Synthesis list, the item and gear descriptions,
  the blocked bump and the sonar (mode Always). Navigation sound set 3 is the default (was 1), wall sound is noise (was tone), and the sonar sounds 2 of a kind (was 1) (#1165, #1085).
- **Sound library on by default.** The settings menu's Sound library section, which plays every mod sound cue with its
  name and meaning, passed by ear on 2026-11-29; the setting `soundLibrary` is now on by default (#1165).
- **Navigation sound files on by default.** The designed navigation sounds (set 1 unless you change it) passed by ear
  on 2026-11-29, so `soundFiles` is now on by default. The sonar's first-time tips name the sound you hear: the active
  set's, or a plain tone with the files off (#1165).
- **The settings menu is sorted by task.** F2's sections are now Start, Dialogue and story, Menus, Battle, Exploring,
  Sounds and volume, Controls and keys, and Help and tips; Start repeats the settings a new player changes most. Rarely
  changed rows wait behind "Show advanced settings", off by default. A feature being tested says so after its value and
  is listed last in its group, and a setting whose parent is off says "needs" and the parent's name. `settings.json`
  keeps its keys (#1174). `[NEEDS VERIFICATION by ear]`
- **Pickups are on.** Things to pick up on the ground are listed in the nearby list as "Item" and sound in the sonar as
  objects; one you have taken drops out on the next press or scan. Heard in the game on 2026-11-29; the setting
  `field.pickups` is now on by default (#1156).
- **Every sound is 10 louder by default.** The sound cue volume, the sonar's loudest and quietest levels, the wall tones,
  the route pings and the sound library rows are each up 10 (capped at 100). Volumes you have set yourself stay (#1151).
- **F2's long sections have groups.** Speech and Field are split into groups such as Battle, Dialogue or Map cursor:
  `Page Down` and `Page Up`, or `RT` and `LT`, jump between groups and say each one's name, and the position counts
  within the group. `Shift` with `Page Down` and `Page Up`, or `RB` and `LB`, still jump a whole section (#1098).
  `[NEEDS VERIFICATION by ear]`
- **The battle status key is B.** It was H, which the mod kept from the game in a battle, so H raises your defences
  (Guard) again. L3 held stays the pad's status button. On the pad, `LB` with D-pad Left steps to the enemy before,
  and every enemy's HP moves to `LB` with D-pad Right.
  ([#1007](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1007)) [NEEDS VERIFICATION by ear]
- **The mod's settings menu runs one way everywhere.** Left turns a setting off, picks the first choice or lowers a
  number; Right turns it on, picks the last choice or raises it; neither wraps past an end. Enter, or A on the pad,
  turns a setting over. A layout line on opening, naming the sections and their keys, is being tested behind
  `settingsMenuIntro` (#959, #927). `[NEEDS VERIFICATION by ear]`
- **Exits to one place are one row.** When two exits in the nearby list lead to the same place, the list says it once,
  at the nearest, such as "Dorm, 2 ways, nearest 3 steps ahead". It applies to exits the names table names (#956).
  `[NEEDS VERIFICATION by ear]`
- **Half actions are counted as their own unit.** The battle turn line says "0 actions, 1 half action" or "3 half
  actions" rather than "1 half" (#936).
- **Enemy HP without the maximum says just the number.** With `battleEnemyMaxHp` off, an enemy's HP line says
  "First enemy, 840" instead of "840 left" (#854). `[NEEDS VERIFICATION by ear]`
- **Holding LB or RB works again, testing.** In a menu, such as a battle's item list, `LB` and `RB` reach the game at
  once, so its tabs page as usual. Where the mod's chords work, in a battle and in the field, a held `LB` or `RB` stays
  the mod's until you let go, however long you hold it, so you can keep it down while you press the D-pad again and
  again. Let go without pressing anything else, and the game gets a tap, as before. The tap's length is
  `shoulders.tapLength` in the settings file's `limits` (#835). `[NEEDS VERIFICATION by ear]`
- **LB and RB wait until you let go.** In the field and in a battle, `LB` (and `RB` in the field) reaches the game
  when you let go, so the mod's chords, `LB` with `RB` for the reader and `LB` with the D-pad, no longer open the
  popularity ranking, the map or Tactics, and the chord's D-pad press no longer reaches the game either (quick save,
  the memorandum). Tapped alone, they still open them. The battle's `LB` chords (`battleEnemyPad`) are on by default
  now (#811).
- **The mission line reads its objective as its own sentence:** "Mission: The Final Battle. Put an end to the
  kingdom's madness", with no colon read out between them (#743). [NEEDS VERIFICATION by ear]
- **Where am I goes broad to narrow.** `L` says the region, then the area, such as "Principality of Oceana, Forsaken
  Tower", also after loading a save in a dungeon (#742). `[NEEDS VERIFICATION by ear]`
- **Battle banner names are on by default.** A battle banner says who it is about, such as "Bow Scourge Malmorta
  cannot move due to Stun!", without switching `battleBannerNames` on (#739). Heard by ear on 2026-11-24.
- **The guidance beep leads around walls.** It now points at the next turn of a walking route over the map's walkable
  area, not straight through buildings, and plans again if you stray or get stuck. Where it can't find a route it
  points straight and says "No path found, pointing straight" once (#690). `[NEEDS VERIFICATION by ear]`
- **A new objective is spoken too.** When the mission box's objective moves on under the same main mission, the mod
  says the mission line again, once, back in the field (#658). `[NEEDS VERIFICATION by ear]`
- **Reporting a problem is linked from the start.** The README, the player docs and the release notes point to the
  report steps. The Alpha feedback form's log box now says to paste the log's text or attach the file, and to use
  `report-log.previous.txt` after a restart (#597).
- **Fourteen more features are on by default.** Dialogue keys, corner advice, the guidance pause, the shoulder hold or
  tap, objective guidance, wall tones, field strike callouts, the autosave notice, the Archetype Tree, the settings menu,
  key help, settings help, battle item tabs and battle affinities no longer need switching on (#879, #587, #702, #811,
  #652, #830, #696, #543, #220, #754, #868, #560, #851, #164). All but battle affinities were heard by ear.
- **Might not work yet:** battle affinities (#913) and "Couldn't escape!" (#256) couldn't be checked by ear and ship
  untested. "Couldn't escape!" is a battle banner, so it is on with `battleBanners`.
- **Twelve more tested features are on by default.** The return to title question, choice delay, button names, name
  read-back, camera tilt, battle Order menu, battle list views, Item menu, quest list, Followers list, battle start and
  battle banners are heard by ear and no longer need switching on (#810, #814, #109, #585, #828, #771, #737, #216,
  #194, #199, #626, #692).
- **Six more tested features are on by default.** The learned System setting values, stun callouts, the enemy HP keys
  `K`, `J` and `L`, the shop menu, the window close stop and term names are heard by ear and no longer need switching
  on (#770, #772, #767, #736). The pad's enemy chords are still being tested.
- **Five tested features are on by default.** Save slots, the Calendar's day grid, the System menu's rows, battle
  knock-out and defeat outcomes, and "Choice, N options" are heard by ear and no longer need switching on (#622, #193,
  #733, #254, #730). The Calendar's events and month, and a revive outcome, are not checked yet.
- **Speaker names: new default "unvoiced lines only"; movie subtitles only for a different voice language.** A voiced
  line no longer says its speaker (the repeat key still does); unvoiced lines keep the name on change. With
  `speech.movieSubtitles`, a cutscene's subtitles are read only when the voice is Japanese, after the line and never
  over it (#1153, #1150). `[NEEDS VERIFICATION by ear]`
- **The sonar reaches a little farther and far things sound quieter.** It has its own range, 40 steps by default
  (`sonarRange`), while the nearby list keeps 30; volume now drops fastest close by, down to 14 at the edge
  (`sonarQuietest`). A testing beat grid (`sonarGrid`) gives each sound its own turn so none play at once (#1085).
  `[NEEDS VERIFICATION by ear]`
- **The sonar is slower and quieter.** One sound per kind (two by default since #1085), once every 3 seconds, each about half a second
  long and fading in and out, at most volume 60. Seven new settings (`sonarPerKind`, `sonarVoices`, `sonarLoop`,
  `sonarSpacing`, `sonarLength`, `sonarLoudest`, `sonarQuietest`) turn it back up (#1110).
- **The settings menu has fewer, shorter rows.** Sonar is one row that says off, always or while held, and the sound
  volume at 0 stands for the old "Sound cues" switch. Battle rows lose the leading "Battle": "Hits", not "Battle hits".
  Your settings file keeps working as it is (#1174).
- **Designed sonar sounds, testing.** With `soundFiles` on, sound set 1 plays a soft mallet for people, a bell for
  objects and a low plucked string for exits, and the enemy gave-up cue rings and bends down; set 2 keeps the earlier
  sounds (#1085).

### Fixed

- **F2 fixes from the by-ear session.** Choosing a preset is one write, so it reads back as itself and says only its own
  result (#1198). "Replay tips" and the other rows that close F2 keep A or Enter from the game until it is let go, and
  "Hear the key list" reads with F2 open (#1199). "Navigation sound set" is now "Sound set" (#1201).
- **The objective key works in the first open areas.** `O` now guides to the point that leads on in areas like the
  one before the first enemy area, and in an area with no marker at all it says "No marker here; explore to
  continue" (#1097). `[NEEDS VERIFICATION by ear]`
- **Command wheel on R3, testing:** holding `R3` in a battle says the command wheel; a quick press still reaches the
  game's Auto Battle. The hold time is `battle.commandWheelHold`, 400 ms by default (#1094).
- **F2 keeps typed text from the game.** With the settings menu open on a name entry screen, letters no longer reach the
  name, and the name's Enter hint stays quiet (#1086). `[NEEDS VERIFICATION by ear]`
- **Field sounds after review** (testing): overlapping loud sounds are softly limited instead of crackling, the
  guidance beep and route pings stay on their side at a nearby corner, the blocked bump no longer thuds while standing
  still after a pad is unplugged, `F5` reloads the sound files without pausing the game, enemy alerts get the
  head-shadow far ear, and each `F8` mark notes the sound set and sonar voices in the report log (#928, #929, #1035).
- **Corner advice says one line per event.** When the scripted and the party bark open within 5 milliseconds of each
  other, only the first is said (#926). `[NEEDS VERIFICATION by ear]`
- **Battle status on the pad:** hold L3 to hear the party's HP; a tap reaches the game again, so Retry works (#925).
- **Battle Synthesis list, testing:** the turn cost says the 2 icons the screen shows, not the table's 1 (#924).
- **Menu prompts finish.** "Which item?" and "Change whose gear?" are no longer cut off by the first row's line. Part of [#923](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/923). [NEEDS VERIFICATION by ear]
- **Battle party screen, testing:** each member's row is said too, "front row" or "back row" (#922).
- **Battle reward EXP comes as you win, for every enemy.** With `battleRewardExp` on (testing), the EXP is said as
  "Victory" plays rather than with the money after the results close, and an enemy the mod couldn't tell apart by name
  or HP no longer leaves the EXP out: each enemy is known by the game's own table id (#921).
- **Battle skill list after Analyze:** opening a member's skills after looking at an enemy with Analyze says the
  member's own skills from the first row, not the enemy's (#920). [NEEDS VERIFICATION by ear]
- **A route to a door or chest in a wall no longer says "No path found".** When the cell nearest the target is on
  the wall's far side, the guide tries the other cells around the target until one the player can reach, and a target
  whose height matches no floor near the player (an objective on a raised floor) takes the nearest cell at any height
  (#918, #919). `[NEEDS VERIFICATION by ear]`
- **Equipment says the current archetype.** With `equipmentMenu` on, the character list and the archetype slot say
  the character's own archetype, such as an advanced one, not only its line (#857). `[NEEDS VERIFICATION by ear]`
- **Typing a name no longer fires the mod's keys:** a T or an R in a name at new game turned the dialogue reader off or
  asked for a repeat. While the name entry screen is up, the letter, digit and bracket keys go to the game only (#807).
  [NEEDS VERIFICATION by ear]
- **The game-over screen names the key you'd press.** With Button Display on Auto, it now says "Press Space to
  continue" after keyboard input and "Press A" after pad input, following the buttons the game draws, where it could
  say A on a keyboard (#778). `[NEEDS VERIFICATION by ear]`
- **System settings say On and Off.** With learned setting values on, the System page's on/off rows say Off or On instead
  of 0 or 1, and Button Display says Auto or Type 1 to 4 instead of 0 to 4 (#770). `[NEEDS VERIFICATION by ear]`
- **The reader key works outside dialogue.** `T`, or `LB` with `RB`, now turns the reader off and on in the field and
  over a tutorial pop-up, so a reader turned off before a pop-up can be turned back on (#769).
  `[NEEDS VERIFICATION by ear]`
- **Each battle numbers its enemies afresh.** A battle fought soon after another no longer goes on from its count
  ("Seventh enemy"); its enemies are numbered from the first again (#750). Testing: `battleNumberReset`.
  `[NEEDS VERIFICATION by ear]`
- **Battle lists name their rows after a wrap.** Moving up from the first row of a battle skill or item list to the
  last, and on up from there, now says each row's name, not only its position, also right after switching item tabs
  (#737). Testing: `battleListViews`. `[NEEDS VERIFICATION by ear]`
- **The shop's lists and confirm are named.** Buy says each weapon and armour's name, which were said by place; Sell
  says each tab's name as it opens and as you switch tabs, which were silent; Buy no longer opens on "Sell All"; and the
  purchase's confirm says Buy or Cancel instead of "1 of 2" (#736). `[NEEDS VERIFICATION by ear]`
- **Load list name:** a screen reusing a closed menu's cursor is no longer named for the closed menu (#732).
- **Wall tones are heard.** The steady hum was too quiet to hear: `field.wallVolume` now
  defaults to 90 (was 50), and a wall's loudness falls in a straight line over the range instead of dropping off
  near the wall (#1155). `[NEEDS VERIFICATION by ear]`

### Removed

- **Distance tiers is removed.** The testing setting `distanceTiers` and its pings are gone: volume follows the
  distance curve everywhere, and wall noise plays whenever Wall sound is noise. A settings file that still has
  `distanceTiers` loads fine and the key is ignored (#1211).

## 0.1.0 - not released yet

The first early-access release. It is for the Steam version of Metaphor: ReFantazio on PC, single-player only.

### What works

- **Dialogue is read aloud.** The mod sends the text of the dialogue window to your screen reader, or to Windows'
  own voice when no screen reader is running. `[NEEDS VERIFICATION by ear]`
- **Reply choices are read aloud**, and the focused choice is read as you move through them. `[NEEDS VERIFICATION by ear]`
- **Voiced lines.** You choose whether a line the actors speak is also read: the speaker's name only, the full line, or
  nothing. The default reads the name for English voice and the full line for Japanese voice. See
  [Change how voiced lines are read](docs/players/how-to/change-how-voiced-lines-are-read.md).
- **Repeat and switch off.** While the dialogue window is open, X (or `R` on the keyboard) repeats the last line, and
  LB plus RB together (or `T`) turns spoken dialogue on or off. `[NEEDS VERIFICATION by ear]`
- **The title menu and the main menu are read**, and list screens say "item, n of total" as you move. This is early;
  see the limits below. `[NEEDS VERIFICATION by ear]`
- **A spoken installer** (`install.ps1`) does the whole setup and says each step:
  - it finds the game and installs Reloaded-II 1.31.0, the .NET 9 Desktop Runtime and the Visual C++ Redistributable
    if they are missing;
  - every download is the pinned version and is checked against a recorded hash before it is used;
  - it asks in plain words before it starts and before each download, and says what to type;
  - it refuses to run as administrator, and if User Account Control is turned off it says so and asks before going on;
  - when Windows' Controlled folder access blocks a write, it names that as the cause;
  - it puts a shortcut called "Metaphor ReFantazio with accessibility" on your desktop, and ends with a check of the
    install. Run it again to update the mod;
  - `uninstall.cmd` removes the mod, its settings, its shortcut and its entry for the game, and asks before
    removing a Reloaded-II it installed. It keeps the runtimes.

  `[NEEDS VERIFICATION by ear]` The installer's spoken wording. See
  [Install the mod](docs/players/how-to/install-the-mod.md).
- **A signed download.** CI builds the zip, rebuilds it to compare, and signs it with an attestation. See
  [Check a download](docs/players/how-to/check-a-download.md) to verify yours before you install it.

### What does not work yet

- Most menus are not read: the title menu, the main menu and reply choices are the only screens so far.
- Battle is not read.
- There is no help finding your way around the field (walking, interactions, the map).
- Only the Steam version is supported, on the game build the notes name. A game update can stop the mod from
  loading; it then does nothing rather than guess.
- Only NVDA has been planned for; other screen readers are untested.

### Credits

All changes so far come from the maintainer. The ideas and code this project borrows from other projects are credited
in [CREDITS.md](CREDITS.md).
