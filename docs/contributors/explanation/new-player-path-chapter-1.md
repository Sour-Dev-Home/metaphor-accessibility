# A new blind player's path through Chapter 1

One story from download to the end of Chapter 1, so the gaps for v0.1.0, "Chapter 1 playable blind"
([ADR 0016](../../adr/0016-release-by-chapter.md), tracker #546, gate #627), show up in the order a player meets them
(#1158). Numbers are issues and PRs on `Sour-Dev-Home/metaphor-accessibility`. States are as of 2026-11-30, `main` at
`11f58a77`; by-ear results are the maintainer's sessions on game build `548ddc95…` (Steam 18330018), cited by issue.

Game facts come from two saved inventories, cited by row: **P** is
[the pilot inventory](../../raw-sources/chapter1-interaction-inventory-2026-11-20.md) (a public video, build unknown,
times accurate to about a minute) and **O** is
[the own-capture inventory](../../raw-sources/chapter1-opening-inventory-own-capture-2026-11-20.md) (build
`548ddc95…`). Anything neither shows is `[NEEDS VERIFICATION]`.

**Status** means: **works**, built and on by default, with a by-ear pass or nothing left open; **partly**, some of it
built, or built but testing (off in a release), or failed by ear; **missing**, nothing speaks it yet.

## Stage 1: first contact

1. **Finding the mod.** The [player docs](../../players/README.md) point to the releases page; the newest is the
   pre-release `v0.0.1-unstable.5`, so there is no stable download to find yet (#468).
2. **Installing.** The spoken installer asks each question in a Yes or No window and installs Reloaded-II, the
   runtimes, the mod and a desktop shortcut ([install the mod](../../players/how-to/install-the-mod.md)). Its by-ear
   install and uninstall passed on 2026-11-21 (#572, #573). The single-file exe (#608) is unchecked by ear; signing is
   #609. Last, two questions pick a preset by how much of the screen the player sees (#663, #1114).
3. **First launch.** The mod says "Metaphor accessibility loaded" (or why it's off), then once, on the title screen,
   a welcome naming N, L and G (#617). That welcome is still `[NEEDS VERIFICATION]` by ear in the install page. The
   first-launch setup that asks full or brief speech (#876) is testing, so a release player never hears it.

## Stage 2: learning the mod

- **Tips teach as you go** ([ADR 0029](../../adr/0029-first-time-tips-live-in-a-persisted-store.md), #1099, #1109,
  #1141, #1143). One queued sentence the first time each trigger happens: the menu keys on the first menu, the F2 menu,
  each sonar sound kind, the world map and the battle command wheel. By ear 2026-11-29: sonar tips pass, a tip cut off
  is said again; the first-menu tip is unconfirmed. "Replay tips" works but closes F2 silently (#1152).
- **The F2 settings menu** is on by default (`settingsMenu`, [settings](../../players/reference/settings.md)).
  Sections, sub-groups (PgUp and PgDn, LT and RT) and first-focus positions passed by ear 2026-11-29 (#1123, #1138).
  Keys are listed but change only in the file (no issue yet). The sound library (#906) is on by default; its previews play at
  the sonar's volume (#1136), and every default is to rise by 10 (#1151).
- **Help keys.** F1 says the keys for the current place (#868, testing); F8, or View and Menu held for a second on the pad (#1167), marks a moment for a report.
  Tutorial pop-ups can end with "From the mod:" (#1030, testing).
- **Settings a new player needs, in order** (a proposal for the maintainer): the reader toggle (`T`, or LB and RB);
  how voiced lines are read (`voicedLines`, `speakerNames`, #1153); full or brief positions (`positions`, set by #876);
  sound volume (`soundCueVolume`, #852); then the field aids (`sonar`, `pickups`) at the first field, and battle
  wording (`battleHitSpeech`) at the first battle. Everything else can wait for a tip.

## Stage 3: Chapter 1, beat by beat

The chapter runs from the opening to the first boss and the first bond (#546). The pilot notes two bond moments, the
mentor at about 1:19 and the first ally at about 1:47 (P scope note); both are listed. The beat order follows P's
timestamps, with O for the opening.

| # | Beat (source) | The player must | The mod says or plays | Carried by | Status |
|---|---|---|---|---|---|
| 1 | Title screen and menu (O 2, 3) | Press a button, pick New Game | "Main menu, New Game, 1 of 4" | menus | works ([keys](../../players/reference/keys-and-speech.md#what-works-and-what-doesnt-by-chapter)) |
| 2 | Opening ink-style dialogue under a role name (O 10) | Advance lines | Each line with the shown speaker | dialogue, #81 | works; shown-name by ear pending (#81) |
| 3 | Name entry (O 11) | Type a name, confirm | Prompt, typed letters, read-back, the confirm question | #585, #850 | partly: keyboard Enter ends typing, the pad's A doesn't (FAIL 2026-11-29, #1106, #1139, #930; [finding](../../findings/name-entry-enter-keyboard-read-logged.md)) |
| 4 | Difficulty select, five levels with a description (O 13) | Pick one | The list (#540) | menus | partly: descriptions and the new-game notices unchecked (#953) |
| 5 | Animated cutscene; Menu opens "Skip?" (O 14, P 1) | Watch or skip | Subtitles only when the voice language differs (#888, #1150, testing) | movieSubtitles | partly: "Skip?" PASS on the pad in Debug (2026-12-01); Release and Escape by ear pending (#809) |
| 6 | Voiced dialogue with the fairy companion (O 15, P 4, 6) | Advance lines | Unvoiced lines in full; names off on voiced lines (#1153) | dialogue | partly: name over the voice FAILED 2026-11-29 (#1091); fix merged in #1157, by ear pending |
| 7 | Paged tutorial pop-ups (O 20) | Read and page | Title, page count, each page; "From the mod:" after some | tutorials, #1030 | partly: tutorialGuidance testing |
| 8 | First field, the desert, with the companion's top-left lines (O 21, 22, P 5) | Walk to the objective | N, K, J, L, G; mission line (#658); sonar and wall tones; pickups | field, #823 | partly: sonar kinds can't be told apart (FAIL, #1100, #1085); pickups pass (#1156) but the obtained banner is silent (#542); corner lines silent (#587); area name (#586) |
| 9 | Main menu during play: save, load, Return to Title (O 23) | Save, check, back out | "Menu, Equipment, 3 of 9"; save slots with details (#773) | menus | partly: Return to Title's question unread (FAIL, #1089); slots #622 |
| 10 | Reply choices (P 14, 19; O 17) | Pick an answer | "Choice, N options", then each option with its position | dialogue, #814 | works |
| 11 | The capital and the recruitment office: crowds, a desk item, the evening (P 8, 11 to 13) | Find the queue, take an item | People in the nearby list; mission line | field | partly: talking objects vs people (#687); loot banner (#542); time of day after v0.1.0 (#192) |
| 12 | First battle, results, level-up points (P 20 to 22) | Pick commands and targets, win | Start line, hits and outcomes (on), turn line and command wheel (testing), results, level-up rows | battle, #247 | partly: target not spoken (#253); results text early (#1092, #166); level-up testing (#624); no by-ear win yet (#163) |
| 13 | Awakening: a new archetype (P 28) | Wait | Nothing yet | #625 | missing ([finding](../../findings/archetype-learned-slots-and-awakening-static.md)) |
| 14 | Mentor's study and the "New Bond" card (P 34 to 36) | Wait, advance | Dialogue; the card is silent | #199 | missing |
| 15 | Map travel to the mines (P 37, 38) | Pick go, pick the destination | The travel selection (#545) | menus | works |
| 16 | Forest road: autosave, a field enemy, a pre-emptive strike (P 39 to 41, 46) | Find the tunnel, strike first | Autosave notice (#543); enemy awareness (#649, testing); "Hit" and "Defeated" (#696); advantage banners (#626) | field, battle | partly: no way forward (O: "No objective marker", #1097); field Result box (#696); false "Hit" while fleeing (#1154) |
| 17 | The peddler: buy, sell, listen (P 42) | Buy supplies | Shop rows and prices (#195, #196) | menus | partly: quantity step left (#197; [finding](../../findings/shop-rows-quantity-and-rank-up-notice-static.md)) |
| 18 | The dark mine (P 45) | Walk through in the dark | Nearby list, guidance beep (#183), wall tones | field | partly: route pings (#831), way-forward (#1097), sonar (#1100) |
| 19 | Captain boss with two soldiers (P 47 to 51) | Target weak points, win | As beat 12; Analyse affinities as words (#255); move names (testing) | battle | partly: targets (#253), the rest of Analyse (#255), turn icons (#695) |
| 20 | The ally's bond plaque (P 53) | Wait or confirm | Nothing yet | #199, #1093 | missing; whether #1093's screen is this one is `[NEEDS VERIFICATION]` |
| 21 | First Archetype Tree visit with its tutorial (P 55, 56) | Read, pick a node | Tree focus (#220) | menus | partly: description and requirements (#933), details (#219) |
| 22 | Equipment (P 57) | Change gear | Slots; worn item named | #217, testing | partly: other gear rows say positions only (by ear 2026-11-29, #217, #923) |
| 23 | Back to the study, the exit (P 54, 58) | Advance, walk out | Dialogue | dialogue | works |

Tally: 5 works, 15 partly, 3 missing.

## Gaps, ranked

Ranked by how hard each one stops a blind player from finishing the chapter.

1. **Testing features are off in a release.** The chapter leans on testing settings (sonar, turn line, command
   wheel, battle end and rewards, level-up, Equipment, first-launch setup, cutscene subtitles); a release player gets
   none of them. Needs a Chapter 1 sweep: pass each by ear, then flip it. No issue yet (#627 is the run, not the flip).
2. **No way forward in open areas** (beats 16, 18): #1097, with #831 and #183.
3. **Sonar sounds can't be told apart** (beats 8, 18): #1100, #1085, #1155.
4. **Battle targets aren't spoken, and no blind win yet** (beats 12, 19): #253, #163, #252.
5. **Bond and awakening screens are silent** (beats 13, 14, 20): #199, #625, #1093.
6. **The pad can't finish name entry** (beat 3): #1106, #930.
7. **Obtained items aren't said** (beats 8, 11): #542.
8. **Unread questions:** Return to Title (#1089); "Skip?" (#809) awaits a Release and Escape check by ear.
9. **Battle results and level-up** (beat 12): #1092, #166, #624.
10. **Equipment rows unnamed** (beat 22): #217, #923.
11. **Names over voiced lines** (beat 6): #1091; fix merged, by ear pending.
12. **Field strikes:** the Result box (#696) and a false "Hit" (#1154).
13. **Companion's corner lines and the area name** (beat 8): #587, #586.
14. **Shop quantity** (beat 17): #197.
15. **Analyse page and turn icons** (beat 19): #255, #695.
16. **New-game screens audit** (beat 4): #953.
17. **Learning the mod:** Replay tips silent (#1152), sound volume (#1151), welcome unchecked by ear (#617).

### Not filed yet

For the maintainer to file or drop:

- A Chapter 1 sweep that passes each testing feature by ear and turns it on (gap 1).
- Changing a key from the F2 menu rather than the file.
- People said on approach, as doors and chests are ([keys](../../players/reference/keys-and-speech.md#in-the-field)).
