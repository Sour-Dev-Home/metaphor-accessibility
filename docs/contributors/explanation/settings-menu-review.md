# The F2 settings menu: a human-factors review

A review of the mod's own settings menu (F2) for blind players who hear it one row at a time, and a proposal to
reorganise it ([#1174](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1174)). Read from `main` at
`3eba16df` on 2026-11-30. Nothing here is decided: it ends with questions for the maintainer.

## Today

### How the rows are built

[`PlayerSettings.Rows`](../../../src/Metaphor.Core/Settings/PlayerSettings.cs) lists the four General rows, then each
feature group's toggles in `[SettingKey]` `Order`, then that group's choices, then the Sounds rows, the Limits rows and
the read-only Keys rows. A section over 15 rows splits into its rows' declared sub-groups (#1098, #1123).
[`SettingsMenuWiring`](../../../src/Metaphor.Features.Menus/SettingsMenuWiring.cs) hides the Settings menu row itself,
puts "Replay tips" in Mod settings and keys (ADR 0029), and appends the Sound library rows (on by default) and the
Setup row (only while `firstLaunchSetup`, testing, is on). A testing row says "Name, testing, off".

Because choices come after toggles, **every choice is last in its sub-group**: Speaker names, Positions and Battle hit
detail are the rows the [new-player path](new-player-path-chapter-1.md#stage-2-learning-the-mod) puts first.

### Counts

| Section › sub-group | Rows | Testing |
|---|---|---|
| General | 4 | 0 |
| Speech › Dialogue | 13 | 5 |
| Speech › Menus | 29 | 11 |
| Speech › Battle | 35 | 20 |
| Speech › Tutorials and notices | 9 | 3 |
| Speech › Mod settings and keys | 8 | 4 |
| Field › Finding things | 11 | 5 |
| Field › Guidance | 7 | 3 |
| Field › Enemies and controls | 4 | 1 |
| Field › Sound and walls | 9 | 8 |
| Field › Map cursor | 5 | 5 |
| Report | 2 | 0 |
| Sounds | 10 | 0 |
| Limits | 24 | 0 |
| Keys (read-only) | 48 | 0 |
| Sound library (preview actions) | 16 | 0 |
| Setup (only while setup is on) | 1 | 0 |
| **Total** | **234** (235 with Setup) | **65** |

Keys is the count the [settings reference](../../players/reference/settings.md#keys) lists; `SettingsMenu.KeyRows`
drops fixed, hidden and duplicate entries, so F2 may say fewer.

### Every row, in F2's order

Toggles unless marked; † is testing (off in a release); every other toggle defaults on. Purposes and defaults are in the
[settings reference](../../players/reference/settings.md), generated from the same code; this list gives only the
spoken names and types.

- **General:** Voiced lines (choice: auto), Update check, Sound cues, Sound cue volume (number: 60).
- **Speech › Dialogue:** Dialogue, Term names, More term names†, Name stand-in†, Button names, Choice count, Choice
  delay, Window close stop, Dialogue keys, Message log†, Narration†, Movie subtitles†, Speaker names (choice: unvoiced
  lines only).
- **Speech › Menus:** Menus, Return to title question, Brightness question†, Skip scene question†, Menu prompts†, Quick
  menu help†, Quick menu help on focus†, Item menu, Item and gear descriptions†, Calendar, Quest list, Follower list,
  Archetype Tree, Level-up points†, Save slots, Save slot details†, Learned setting values, Settings help, Name entry,
  Name read-back, Name entry A as Enter†, Equipment menu†, Equipment rank†, Skill menu, Party menu, Travel map, System
  menu, Shop menu, Positions (choice: always).
- **Speech › Battle:** Battle hits, Battle outcomes, Battle target cursor†, Battle hit numbers only†, Battle targeted
  enemy first†, Battle enemy list†, Battle number reset†, Battle enemy keys, Battle enemy pad chords, Battle enemy max
  HP, Battle HP and MP key†, Battle lists, Battle skill costs†, Battle Synthesis list†, Battle affinities, Battle
  affinities found only, Battle list views, Battle item tabs, Battle order menu, Battle confirm prompts†, Battle party
  screen†, Battle banners, Battle banner names, Battle turn line†, Battle move names†, Battle start, Battle start stun†,
  Battle end†, Battle rewards†, Battle formation†, Battle reward EXP†, Battle enemy looks†, Battle command wheel†,
  Battle results text†, Battle hit detail (choice: summary).
- **Speech › Tutorials and notices:** Place names, Autosave notice, Update notice, Tutorials, Tutorial list†, Tutorial
  guidance†, Tutorial key hint†, Load message, Welcome.
- **Speech › Mod settings and keys:** First-launch setup†, Settings menu layout†, Settings menu quiets the game†, Sound
  library, Key help, Menu keys on open†, Controller buttons stop speech, Replay tips (action).
- **Field › Finding things:** Nearby list, Nearby categories, Where am I, Reach callouts, Camera tilt, Nearby height†,
  Compass directions†, Scan by direction†, Distance tiers†, Landmarks†, Pickups.
- **Field › Guidance:** Guidance beep, Guidance pause, Route pings†, Objective guidance, Corner advice, Turn pings†,
  Auto-walk†.
- **Field › Enemies and controls:** Stun callouts, Shoulder hold or tap, Enemy awareness†, Field strike callouts.
- **Field › Sound and walls:** Sonar†, Wall tones, Navigation sound files†, Behind muffle†, Height pan†, Blocked bump
  sound†, Near-field pan glide†, Sharper centre pan†, Head-shadow far ear†.
- **Field › Map cursor:** Map cursor†, Map cursor north up†, Hear from the map cursor†, Walls stop the map cursor†,
  Auto-walk to the map cursor†.
- **Report:** Mark key, Silent screen list.
- **Sounds:** for each of Ally hit, Enemy hit, Mark, Enemy noticed and Enemy gave up, "<name> sound" (toggle) and
  "<name> sound volume" (number: 100).
- **Limits** (numbers): Camera down limit, Camera up limit, Camera level margin, Wall tone range, Wall tone volume,
  Route ping volume, Shoulder tap length, Status hold time, Command wheel hold time, Sonar volume, Sonar mode (0 to 2),
  Sonar sounds per kind, Sonar sounds at once, Sonar loop seconds, Sonar spacing, Navigation sound set (1 to 2), Sonar
  sound length, Sonar loudest volume, Sonar quietest volume, Guidance beep volume, Other sounds volume, Behind muffle
  angle, Turn ping angle, Nearby list range.
- **Keys:** each rebindable action and its binding, read-only; changed in `settings.json`.
- **Sound library:** Enemy hit, Ally hit, Mark, Enemy noticed, Enemy gave up, Guidance beep, Sonar: person, object and
  exit, Wall ahead, left, right and behind, Route ping: straight, around a corner and no path.
- **Setup:** Run the first-launch setup again (action).

## What players have told us

- **Lengths were the first complaint:** "Speech has 92 rows" in the by-ear session of 2026-11-29 led to sub-groups
  (#1098, decided in a grilling that day: declared sub-groups over about 15 rows, PgUp and PgDn between them).
  Sections, sub-groups and first-focus positions then passed by ear (#1123, #1138).
- **Volume was the next:** every default sound rose by 10 (#1151), and the library's wall previews were too quiet
  (#1084). Volume lives in four places today (General, Sounds, Limits, Sound library).
- **Changing one row can surprise:** switching Distance tiers off silenced the wall tones (#1155); Replay tips closed
  F2 without a word (#1152).
- **What a new player needs first** is listed in the [new-player path](new-player-path-chapter-1.md#stage-2-learning-the-mod):
  voiced lines, speaker names, positions, sound volume, then sonar and pickups, then battle hit wording. Today those
  rows sit at General 1 and 4, Dialogue 13 of 13, Menus 29 of 29, Sound and walls 1 of 9, Finding things 11 of 11 and
  Battle 35 of 35.
- **Presets exist only in the installer:** None, Some and Most, by how much of the screen the player sees (#663,
  #1114, `Install-SettingsPreset` in `scripts/player/MetaphorInstall.psm1`). They only turn things off and never turn
  on a testing feature.
- We have no usage counts; "frequent" below means the new-player path's list and what by-ear sessions changed.

## Review

| Principle | Source | Today | Verdict |
|---|---|---|---|
| Frequent settings first | [Android](../../raw-sources/android-settings-guidelines-2026-11-30.md): "Place frequently used settings at the top"; [NN/g](../../raw-sources/nngroup-progressive-disclosure-2026-11-30.md): "disclose everything that users frequently need up front" | Order follows code `Order`; choices land last; Update check is row 2 | Fails |
| Progressive disclosure, at most 2 levels | [NN/g](../../raw-sources/nngroup-progressive-disclosure-2026-11-30.md): "beyond 2 disclosure levels typically have low usability"; [Android](../../raw-sources/android-settings-guidelines-2026-11-30.md): hide rarely used settings under "Advanced" | One level holds everything: pan shaping, sonar spacing and dependents sit beside Dialogue on/off | Fails |
| Task-based grouping | [XAG 114](../../raw-sources/xag-114-ui-context-2026-11-30.md): groups "meaningfully and uniquely labeled" | Sections follow the file's objects: "Speech" (what the mod does) holds battle, menus, dialogue and the menu itself; "Limits" mixes volumes, timings and angles | Partly: the sub-groups are task-shaped, the sections aren't |
| List length for linear listening | [Android](../../raw-sources/android-settings-guidelines-2026-11-30.md): "more than 10-15 items can be overwhelming" | Battle 35, Menus 29, Keys 48, Limits 24, Sound library 16 | Fails; worse by ear, since a row can't be skipped until heard (reasoning, not measured) |
| Front-load the distinguishing word | [NN/g](../../raw-sources/nngroup-first-two-words-2026-11-30.md): "Users typically see about 2 words"; [Android](../../raw-sources/android-settings-guidelines-2026-11-30.md): "most important text of your label first" | 34 Battle rows start with "Battle" inside the Battle sub-group; "Sound" rows end in "sound" and "sound volume" | Fails for Battle and Sounds |
| Consistent value wording | [WCAG 3.2.4](../../raw-sources/wcag-consistent-identification-2026-11-30.md); [XAG 114](../../raw-sources/xag-114-ui-context-2026-11-30.md): "consistent iconography, labeling, or text" | Sonar mode and Navigation sound set say numbers for choices; "testing" comes before the value; units unsaid on numbers | Fails |
| Defaults are the design | [NN/g](../../raw-sources/nngroup-power-of-defaults-2026-11-30.md): users "rarely utilize fancy customization features" | Defaults are "everything on", which suits a blind player; 65 rows' real default is "testing, off" | Good, except Testing |
| Testing rows in the player's view | Same sources: rows the player can't use are noise in a linear list | Half the feature toggles (65 of 128) say "testing, off"; Field › Sound and walls is 8 of 9 | Fails |
| Presets carry most players | [The Last of Us Part II](../../raw-sources/tlou2-accessibility-presets-2026-11-30.md): a vision preset "Configures all the recommended settings", and options can be tweaked after | Installer only; F2 can't apply or say one | Gap |

Other findings:

- **Two off switches for one thing.** `Sonar` (toggle) and `Sonar mode` 0 both turn the sonar off; `Sound cues` and
  `Sound cue volume` 0 both silence the sounds.
- **Read-only rows in an editing menu.** 48 Keys rows can't be changed in F2 (the new-player path's "Not filed yet").
- **Dependents speak when their parent is off.** "Battle enemy max HP" is listed with Battle hits off; its row doesn't
  say it does nothing.
- **Developer rows up front.** Report (Mark key, Silent screen list) and Update check are for reporting, not play.

### Top five problems

1. **Too long and too flat:** 234 rows at one level; four sub-groups or sections over 24 rows.
2. **Testing noise:** 65 rows say "testing, off" to a release player who can't use them.
3. **The rows a new player needs are last:** choices sit at the end of their sub-group, behind 12 to 34 toggles.
4. **Volume and timing are scattered:** volume across four sections; Limits splits each slider from its feature.
5. **Names and values lose the first words:** "Battle …" ×34, numbers for choices, "testing" before the value.

## Proposal

### Rules

1. **Tasks, not code groups.** A section is what the player is doing (talking, menus, battle, exploring, hearing,
   controls, help). A feature's sliders sit right after its toggle; Limits goes away.
2. **Three levels of disclosure, two in the menu.** Essentials (in Start), common (each section's top), advanced
   (behind one "Show advanced settings" row, off). Testing rows show only while "Show features being tested" is on
   (off in a release, on in a by-ear session as `session.ps1` already does for the features).
3. **Order within a section:** the section's master switch, then choices, then the most used toggles, then dependents
   right after their parent. Dependents of an off parent say "needs <parent>" after the value.
4. **At most about 12 rows per sub-group** at the default level; a longer one splits.
5. **Names front-load the distinguishing word** and drop the section's own word: "Hits", not "Battle hits", inside
   Battle; "Ally hit", not "Ally hit sound", inside Sounds.
6. **Values:** a toggle says on or off; a choice says words, never numbers; a number says its unit once ("40
   degrees", "300 milliseconds", "70 percent"); qualifiers come after the value: "Sonar, off, testing".
7. **One control per meaning:** fold `Sonar mode` into the Sonar row (off, always, while held), and let master volume 0
   stand for "Sound cues off" or keep only the toggle.
8. **The file doesn't change.** Only the menu's order and spoken names move; `settings.json` keys stay as the
   reference lists them, so no player's file breaks.

### Proposed tree

Counts are at the default level, with advanced and testing rows hidden; "+n" is what "Show advanced" adds.

- **Start** (8): Preset (choice, see below), Voiced lines, Speaker names, Positions, Mod sound volume, Battle hit
  detail, Replay tips, Run setup again. *Why:* the new-player path's list, reachable in one Down at a time from the first
  row F2 opens on.
- **Dialogue and story** (9, +4): Dialogue, Choice count, Choice delay, Window close stop, Dialogue keys, Term names,
  Button names, Place names, Autosave notice; advanced: Name stand-in, More term names, Narration, Movie subtitles
  until they pass. *Why:* place names and autosave are heard during story, not as "notices".
- **Menus** (11, +18): Menus, Item menu, Skill menu, Party menu, Save slots, Shop menu, Travel map, Calendar, Quest
  list, Archetype Tree, Name entry; advanced: questions, prompts, help lines, read-backs and the rest. *Why:* each
  screen's master first; per-screen detail is rarely changed.
- **Battle**, split by moment: **Hits and enemies** (8: Hits, Outcomes, Enemy keys, Enemy pad chords, Max HP,
  Affinities, Affinities found only, Status hold time), **Lists and orders** (6: Lists, List views, Item tabs, Order
  menu, Command wheel hold time, Skill costs when passed), **Turns and results** (4: Banners, Banner names, Start, and
  the turn, end and reward rows as they pass). *Why:* 35 rows become three groups under 12, named for when they speak.
- **Exploring** (sub-groups as today, renamed): **Finding things** (6 + their range: Nearby list, Nearby list range,
  Nearby categories, Where am I, Reach callouts, Pickups), **Guidance** (4: Guidance beep, Objective guidance,
  Guidance pause, Corner advice), **Walls and sonar** (Wall tones with Wall tone range; Sonar with its mode when
  passed), **Enemies** (Stun callouts, Field strike callouts), **Camera** (Camera tilt with its three limits, advanced).
  Advanced: pan shaping, muffle, turn pings, height and sonar timing. *Why:* each slider sits by its feature.
- **Sounds and volume** (about 12, +11): Mod sound volume (also in Start), Sound cues, Sonar volume, Guidance beep
  volume, Wall tone volume, Route ping volume, Other sounds volume, Settings menu quiets the game, then **Hear the
  sounds** (the 16 library rows as their own sub-group); advanced: per-cue on and volume, sonar loudest, quietest and
  sound set. *Why:* "how loud" is one task, today in four places.
- **Controls and keys** (5, +48): Controller buttons stop speech, Shoulder hold or tap, Shoulder tap length, Name entry
  A as Enter, then one "Keys are changed in settings.json; F1 says them" row; the 48 key rows advanced until keys can
  change in F2. *Why:* read-only rows don't belong in the default list.
- **Help and tips** (6, +3): Key help, Tutorials, Welcome, Load message, Update check, Update notice; advanced: Menu
  keys on open, Settings menu layout, Tutorial list. *Why:* everything that teaches the mod, together.
- **Reporting** (advanced, 2): Mark key, Silent screen list.
- **Features being tested** (only while shown): each testing row in its own section, marked, so a tester finds it
  where it will live.

Top level, in one line: **Start · Dialogue and story · Menus · Battle · Exploring · Sounds and volume · Controls and
keys · Help and tips** (Reporting and testing only when shown). About 75 rows at the default level, from 234.

### Presets in F2

One "Preset" choice at the top of Start, with the installer's three (#663) plus Custom:

- **Full** (installer None): every passed feature on. **Some sight** and **Most sight**: the installer's lists.
- **Custom**: said once any row differs from the chosen preset; choosing a preset again asks Yes or No before it
  overwrites.
- A preset never turns on a testing feature and never touches Positions (as `Install-SettingsPreset` today), and the
  full or brief speech choice of the first-launch setup (#876) stays its own row.

Most players then change at most the Start rows. This needs one source of truth for the preset lists, shared by the
installer and the mod.

## Open questions for the maintainer

1. Testing rows: hidden in a release behind "Show features being tested", or gone from F2 altogether?
2. Advanced: a row in F2 that reveals them, or settings-file only for the finest tuning (pan shaping, sonar timing)?
3. Is the Start list right, and should it be fixed or learn from what the player changes?
4. Sections by task while the file keeps `speech` and `field`: acceptable that the menu and file differ?
5. Should dependents of an off parent hide, or stay and say "needs …"?
6. A Preset row in F2: wanted, and should picking one ask before overwriting custom changes?
7. Keys: hide the 48 read-only rows until F2 can change keys, or file that work (new-player path "Not filed yet")?
8. Sound library: fold into Sounds and volume as "Hear the sounds", or keep its own section?
9. Merge `Sonar mode` into the Sonar row, and `Sound cues` into master volume?
10. Rename the Battle rows without "Battle", accepting that key help and docs quoting old names change too?
