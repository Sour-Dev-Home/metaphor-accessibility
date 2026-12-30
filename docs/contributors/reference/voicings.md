# Voicings

Every place the mod speaks, one row each, for the speech policy in [#1326](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1326)
and the choice of where the repeat key extends in [#1305](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1305).
Kind and class are those of #1326's decisions (interrupt: Navigation, Key, Dialogue; queue: Notice, Callout, Help,
Target, BattleEvent, Popup, Status; urgent: Urgent; Status from #1485). "Interrupts today" is the call's `Interrupt` flag in the code; "repeat" is
whether the repeat binding says it again today (the last dialogue line, `PopupOnScreen`, `BattleResultsOnScreen`, and, from
#1305's first round and behind the testing settings `repeatLoot` and `repeatRow`, `LootOnScreen` and `FocusedRowOnScreen`, and the testing `repeatMoreScreens`;
see [Repeat's reach](#repeats-reach)).
Wording is the mod's own or its shape; game text is never quoted. Source paths are under `src/`; lines are as of
`aec36067` (game build: not applicable, no engine claim is made here).

## Metaphor.Core

| Feature | Screen or scene | Says | When | Kind | Class | Interrupts today | Repeat | Source |
|---|---|---|---|---|---|---|---|---|
| Core | Any, at start | Loaded line, with dev opt-ins and missing globals; or unsupported or could not start | The mod finishes loading | Notice | queue | yes | no | Metaphor.Core/Announcements/LoadMessage.cs:25 (said at ModStartup.cs:56) |
| Core | Any | "Speech moved to <reader>", "Speech is back on <reader>", Windows voice fallback | The speech backend switches | Notice | queue | no | no | Metaphor.Core/Announcements/SpeechMoves.cs:122 |
| Core | Any | Key clash lines | Settings file reloaded with a key clash | Notice | queue | no | no | Metaphor.Core/Settings/SettingsReloader.cs:83, :108 |
| Core | Any | "<setting> volume: n.", "Keys changed.", "Voiced lines: ...", "Update check: on/off.", "Sound cues: on/off.", clashes | Settings file reloaded with changes (first line interrupts) | Notice | queue | first yes, rest no | no | Metaphor.Core/Settings/SettingsReloader.cs:174 |
| Core | Any | A first-time tip's sentence | A tip's trigger first happens (all tip rows below use it) | Help | queue | no | no | Metaphor.Core/Settings/TipStore.cs:101 |

## Metaphor.Features.Battle

| Feature | Screen or scene | Says | When | Kind | Class | Interrupts today | Repeat | Source |
|---|---|---|---|---|---|---|---|---|
| Battle | Battle start | "Ambushed" | Start wipe plays the ambush animation | Urgent | urgent | no | no | Metaphor.Features.Battle/BattleLayoutLines.cs:33 |
| Battle | Battle start | Other start-wipe line (from the layout) | Start wipe plays a known layout | BattleEvent (?) | queue | no | no | Metaphor.Features.Battle/BattleLayoutLines.cs:77 |
| Battle | Battle end | "Victory", "Escaped", "Defeated" | The turn panel plays its ending | BattleEvent | queue | no | no | Metaphor.Features.Battle/BattleLayoutLines.cs:116 |
| Battle | Battle start | "All n enemies stunned" / "n of m enemies stunned" | Start wipe, from the enemies' condition bits | BattleEvent | queue | no | no | Metaphor.Features.Battle/BattleStartStun.cs:82 |
| Battle | Battle | Move or skill name | The move banner shows | BattleEvent | queue | no | no | Metaphor.Features.Battle/MoveNames.cs:53 |
| Battle | Battle | Item name | The item banner shows | BattleEvent | queue | no | no | Metaphor.Features.Battle/ItemBanners.cs:60 |
| Battle | Battle | Situation banner (boss warning, stat change, waiting, fleeing, "Not enough MP!", turn icons) | The in-turn banner shows | BattleEvent | queue | no | no | Metaphor.Features.Battle/BattleBanners.cs:156 |
| Battle | Battle | Stun-skip line | The stun-skip banner shows | BattleEvent | queue | no | no | Metaphor.Features.Battle/BattleBanners.cs:146 |
| Battle | Battle | "<unit>, <number>" hit line | A hit lands | BattleEvent | queue | no | no | Metaphor.Features.Battle/HitLines.cs:219 |
| Battle | Battle | "<move>: <numbers>. <exceptions>." action line, its own set, lasting (#1449, testing) | An action ends: the next banner, a turn, a command panel, the battle's end | BattleEvent | queue | no | no | Metaphor.Features.Battle/ActionLines.cs:155 |
| Battle | Battle | "<unit>, <condition>" (the game's name) or "<unit>, new condition n" | A hit sets a new condition | BattleEvent | queue | no | no | Metaphor.Features.Battle/NewConditions.cs:108 |
| Battle | Battle | "Your turn, n actions" / "Enemy turn" | A turn starts (a battle's first queues; with action lines every one queues, #1449) | BattleEvent | queue | first no, else yes | no | Metaphor.Features.Battle/TurnLine.cs:170 |
| Battle | Battle | "<unit>, row changed" | A party member's formation bit flips | BattleEvent | queue | yes | no | Metaphor.Features.Battle/FormationWatch.cs:134 |
| Battle | Target select | "<enemy>, hp of max, n of total, <affinities>" | The target cursor moves to an enemy | Target | queue | yes | no | Metaphor.Features.Battle/TargetLine.cs:89 |
| Battle | Results | Results screen messages | Fetched by the results screen, once each | BattleEvent | queue | no | no | Metaphor.Features.Battle/BattleResultsText.cs:108, :135 |
| Battle | Results | "Gained n money and n MAG" | The purse rises after a win | BattleEvent | queue | no | yes | Metaphor.Features.Battle/BattleRewards.cs:304 (held lines :329, :421) |
| Battle | Results screen | "Gained ...", then "Spoils: <item>, n <item>" (unnamed: "unnamed item") | The results screen is set up (`battleResultsScreen`) | BattleEvent | queue | no | yes | Metaphor.Features.Battle/BattleRewards.cs:271 (spoils' names Metaphor.Features.Battle/SpoilNames.cs) |
| Battle | Level-up screen | "<name> leveled up, n to m" | After a win, levels changed | BattleEvent | queue | no | no | Metaphor.Features.Battle/MemberLevelUps.cs:165 |
| Battle | Rank-up screen | "<name>'s archetype ranked up, n to m" | After a win, ranks changed | BattleEvent | queue | no | no | Metaphor.Features.Battle/ArchetypeRankUps.cs:169 |
| Battle | Order > Party | "Party, <name>, HP, MP, row, n of total" then each row | Entering and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Battle/PartyScreenFocus.cs:124, :162 |
| Battle | Party > Reserve | "Reserve, <name>, n of total" then each row | Entering and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Battle/ReserveScreenFocus.cs:71, :96 |
| Battle | Battle | Each enemy hit so far, "name, hp left" | Enemy next or previous key (K, J) | Key | interrupt | yes | no | Metaphor.Features.Battle/BattleEnemyHp.cs:248 |
| Battle | Battle | Each party member, "name HP of max, MP" | HP and MP key (M) | Key | interrupt | yes | no | Metaphor.Features.Battle/BattleHpMp.cs:36 |
| Battle | Battle | Party then hit enemies, HP | Status key (B) or L3 held | Key | interrupt | yes | no | Metaphor.Features.Battle/BattleStatus.cs:89 |
| Battle | Battle | The command wheel, each command with its key | Wheel key (C) or pad chord | Key | interrupt | yes | no | Metaphor.Features.Battle/CommandWheel.cs:81, :85 |
| Battle | Battle | How to hear the command wheel | First time in a battle | Help | queue | no | no | Metaphor.Features.Battle/FirstBattleTip.cs:100 |

## Metaphor.Features.Dialogue

| Feature | Screen or scene | Says | When | Kind | Class | Interrupts today | Repeat | Source |
|---|---|---|---|---|---|---|---|---|
| Dialogue | Dialogue | "Name: line" or the line alone | A line shows (voiced lines per setting) | Dialogue | interrupt | yes (a narration notice queues) | yes | Metaphor.Features.Dialogue/DialogueAnnouncer.cs:139 |
| Dialogue | Dialogue | The speaker's name alone | A voiced line, speaker changed, names always on | Dialogue | interrupt | yes | no | Metaphor.Features.Dialogue/DialogueAnnouncer.cs:135 |
| Dialogue | Dialogue | "Choice, n options" or "Choose: a; b" | A choice opens | Dialogue (?) | interrupt | no | no | Metaphor.Features.Dialogue/DialogueAnnouncer.cs:273 |
| Dialogue | Reply choice | "<option>, n of total" | Each focus move (the first queues) | Navigation | interrupt | yes (first no) | no | Metaphor.Features.Dialogue/ChoiceFocus.cs:115 |
| Dialogue | Dialogue | The last line, or "No dialogue to repeat" | Repeat binding (X or R) | Key | interrupt | yes | yes | Metaphor.Features.Dialogue/DialogueControls.cs:218 |
| Dialogue | Dialogue | "Dialogue reader on/off" | Reader toggle binding | Key | interrupt | yes | no | Metaphor.Features.Dialogue/DialogueReader.cs:39 |
| Dialogue | Dialogue | The speaker, or "No speaker" / "No line on screen" | Speaker key | Key | interrupt | yes | no | Metaphor.Features.Dialogue/DialogueContextKeys.cs:187 |
| Dialogue | Dialogue | The line, or "No line on screen" | Line key | Key | interrupt | yes | no | Metaphor.Features.Dialogue/DialogueContextKeys.cs:191 |
| Dialogue | Message log | "Message log, " then "Speaker: words n of total", or "Line n of total" when unread | Opening and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Dialogue/MessageLogFocus.cs:66 |
| Dialogue | Game over | "Fantasy is Dead. Press <key> to continue." | The game-over screen shows | Notice (?) | queue | yes | no | Metaphor.Features.Dialogue/GameOverScreen.cs:74 |

## Metaphor.Features.Field

| Feature | Screen or scene | Says | When | Kind | Class | Interrupts today | Repeat | Source |
|---|---|---|---|---|---|---|---|---|
| Field | Field | "<enemy> noticed you" | A field enemy notices the player or starts a chase | Urgent | urgent | no | no | Metaphor.Features.Field/EnemyAwareness.cs:162 |
| Field | Field | "Enemy stunned" | A field enemy becomes stunned | Callout | queue | no | no | Metaphor.Features.Field/StunCallouts.cs:78 |
| Field | Field | "Defeated" / "Chain hit, defeated" | A field enemy's HP reaches 0 | Callout | queue | no | no | Metaphor.Features.Field/FieldStrikes.cs:247 |
| Field | Field | "Door, in reach" / chest | A door or chest comes into reach | Callout | queue | yes | no | Metaphor.Features.Field/ReachCallouts.cs:89 |
| Field | Field | "Camera looking down/up" | The camera tilts past its limit | Callout | queue | no | no | Metaphor.Features.Field/TiltWarning.cs:136 |
| Field | Field | "Opening on the left/right", "Path forks", "Dead end ahead" | Walking a corridor toward a side path, junction or dead end (testing, #2170) | Callout | queue | no | no | Metaphor.Features.Field/SidePaths.cs:222 |
| Field | Field | "No wall tones on this map" | Wall tones on a map with no navmesh | Callout | queue | no | no | Metaphor.Features.Field/WallTones.cs:226 |
| Field | Field | Corner advice, with the speaker | The game opens a corner advice line | Callout | queue | no | no | Metaphor.Features.Field/CornerAdvice.cs:197 |
| Field | Field | The main mission's title (or objective) | The mission or objective changes | Status | queue | no | no | Metaphor.Features.Field/MissionLine.cs (#1485) |
| Field | Field | The HUD date and time of day | First free roam, or the date or time of day changes | Status | queue | no | no | Metaphor.Features.Field/HudDate.cs (#1485) |
| Field | Field | What the timed run asks | Each try at the timed run on map 146 starts | Urgent | urgent | no | no | Metaphor.Features.Field/TimedRunLine.cs (#2042) |
| Field | Field | Auto-walk or beacon "No path" text | Guidance ends with no route | Callout | queue | no | no | Metaphor.Features.Field/Beacon.cs:313 |
| Field | Field | "Reached <name>" | Guidance reaches its target | Callout | queue | yes | no | Metaphor.Features.Field/Beacon.cs:309 |
| Field | Field | "Guiding to <name>" | Guidance starts | Key | interrupt | yes | no | Metaphor.Features.Field/Beacon.cs:184 |
| Field | Field | "Guiding to <name> again", "Guidance off", "Already at the objective" (or "the exit that leads on"), or why this area has no objective | Guidance carries on, or can't, after the game took control; a save is loaded or left; interrupts when it answers a guide key | Callout | queue | no | no | Metaphor.Features.Field/BeaconAgain.cs (#2073) |
| Field | Field | "Guidance off" | Player cancels guidance | Key | interrupt | yes | no | Metaphor.Features.Field/Beacon.cs:192 |
| Field | Field | Guide or objective toggle result | Guide or objective key | Key | interrupt | yes | no | Metaphor.Features.Field/FieldControls.cs:296 |
| Field | Field | Nearby list, category, one thing, or place | Nearby, category, next, previous, identify, place keys | Key | interrupt | yes | no | Metaphor.Features.Field/FieldControls.cs:319 |
| Field | Field | Date line, then tilt line, after the place line | Place key, HUD date on; camera tilted | Key | queue (later lines) | no | no | Metaphor.Features.Field/FieldControls.cs (#192) |
| Field | Field | "Auto-walk off", "Start the guidance beep first" | Walk key or any press that stops it | Key | interrupt | yes | no | Metaphor.Features.Field/AutoWalk.cs:188 |
| Field | Field | Four directions, or the nearest thing that way | RB and right stick (each new eighth) | Key | interrupt | yes | no | Metaphor.Features.Field/StickScan.cs:89, :130 |
| Field | Field | "Sounds reloaded, set n" | Sonar reload key | Key | interrupt | yes | no | Metaphor.Features.Field/SonarControls.cs:162 |
| Field | Map cursor | "Map cursor", position, "Wall. ...", bookmarks, "The cursor is at you", "Guidance is off", "Can't read the field" | Cursor key (V), moves, bookmark key (B) | Key | interrupt | yes | no | Metaphor.Features.Field/MapCursor.cs:593 (callers :387-:536) |
| Field | Field | What the sonar's sound is and how its key works | First time each kind sounds | Help | queue | no | no | Metaphor.Features.Field/SonarTips.cs:19 |

## Metaphor.Features.Menus

| Feature | Screen or scene | Says | When | Kind | Class | Interrupts today | Repeat | Source |
|---|---|---|---|---|---|---|---|---|
| Menus | Title | "Main menu", item, "n of total" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/TitleMenuFocus.cs:99 |
| Menus | Title | Title menu prompt | The title screen opens | Navigation (?) | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/TitleMenuFocus.cs:84 |
| Menus | Title | Version and the help key | First launch, title opens | Notice | queue | no | no | Metaphor.Features.Menus/WelcomeMessage.cs:60 |
| Menus | Title | Speech question (full or brief) | First launch, after the welcome | Help | queue | no | no | Metaphor.Features.Menus/FirstLaunchSetup.cs:245 |
| Menus | Title | The chosen answer | First-launch answer | Key | interrupt | yes | no | Metaphor.Features.Menus/FirstLaunchSetup.cs:274 |
| Updates | Title | "Mod update available: <version>." | Title screen, once per launch | Notice | queue | no | no | Metaphor.Features.Updates/UpdateNotice.cs:141 |
| Menus | Main menu | "Menu", entry, "n of total" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/MainMenuFocus.cs:39 |
| Menus | Quick menu | "name, n of 8" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/QuickMenuFocus.cs:75 |
| Menus | Quick menu | The row's help line | Details key, or on focus when set | Help | queue | no | no | Metaphor.Features.Menus/QuickMenuHelp.cs:65 |
| Menus | System menu | "System", row, "n of total" | Entering and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Menus/SystemMenuFocus.cs:58 |
| Menus | Tutorials list | "Tutorials", title, "n of total" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/TutorialListFocus.cs:56 |
| Menus | Tutorial pop-up | "title, n pages", then "Page n of m. text" | A tutorial pop-up opens or turns a page | Popup | queue | yes | yes | Metaphor.Features.Menus/TutorialPopups.cs:128 |
| Menus | Field | The place name | The map name strip shows a new area (once per change) | Status | queue | no | no | Metaphor.Features.Menus/FieldMapName.cs (#1485) |
| Menus | Area map | "Map", the area, "Press <button> to close" | The map opens from the field (`areaMap`) | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/AreaMapScreen.cs (#2025) |
| Menus | Area map row | The place and "2 of 6" | The map's cursor settles on another row (`areaMap`, testing) | Navigation | interrupt; queued on opening | yes | yes (`repeatRow`) | Metaphor.Features.Menus/AreaMapScreen.cs (#2525) |
| Menus | Field | "Autosaving" | The autosave notice shows | Status | queue | no | no | Metaphor.Features.Menus/AutosaveNotice.cs (#1485) |
| Menus | Field | "Got <item>" | The item-get banner shows | Notice | queue | no | no | Metaphor.Features.Menus/ItemGetNotice.cs:143 |
| Menus | Item window (loot, a chest's contents) | The item's description, after "Got <item>" (the last item's, with several) | The item window opens (not a field pickup) | none yet | queue | no | yes (`repeatLoot`), for 30 seconds | Metaphor.Features.Menus/ItemGetNotice.cs:143 |
| Menus | Post-battle | The new archetype sound, then "New archetype for <member>: <name>"; several members gaining one archetype at once say "New archetype: <name>", several archetypes "New archetypes: <name>, <name>" | A member gains an archetype; learns within 0.25 seconds are one line (#625) | Notice | queue | no | no | Metaphor.Features.Menus/NewArchetypeNotice.cs:73 |
| Menus | Camp > Item | Tab, row, count (`itemMenuCounts`), position | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`) | Metaphor.Features.Menus/ItemFocus.cs:105, :129, :209 |
| Menus | Camp > Skill | Member, tab, skill, position | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/SkillFocus.cs:100, :104, :184 |
| Menus | Camp > Skill | The skill's description, then a Synthesis's partner lines (#1104) | Details key (F3, R3) | Key | interrupt | yes | no | Metaphor.Features.Menus/SkillFocus.cs:113 |
| Menus | Camp > Equipment | "Equipment", position; a gear row "equipped" on the worn item, "Sorted by Hit" after a sort | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`); on the members and slots R only, X is the game's | Metaphor.Features.Menus/EquipmentFocus.cs:169 |
| Menus | Camp > Party, Tactics | Member, "n of total" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`); on Party R only, X opens Tactics | Metaphor.Features.Menus/PartyFocus.cs:160 |
| Menus | Camp > Status | "Status", name, level, HP, MP, St, Ma, En, Ag, Lk with equipment, EXP, conditions; then the same without "Status" | Y on Party; each LB or RB switch of character | Navigation | interrupt | yes | R only (`repeatMoreScreens`): X there opens Royal Virtues | Metaphor.Features.Menus/StatusPage.cs:189 |
| Menus | Camp > Archetype Tree | Character; archetype and the rank earned in it, or "not studied"; "Unknown" alone where the screen says so | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/ArchetypeTreeFocus.cs:115, :159 |
| Menus | Camp > Followers | "Name, Archetype, n of total"; "Not met yet, n of total" | Each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/FollowerFocus.cs:74 |
| Menus | Camp > Quests | "Name, n of total"; an opened quest's name and description | Each focus move; opening a quest | Navigation | interrupt | yes | yes (`repeatRow`); on an opened quest R only, X is Jump to Map | Metaphor.Features.Menus/QuestFocus.cs:75, :93 |
| Quest start screen (testing, `questStart`) | A new quest's start screen | Kind, name, description, deadline | The screen opens | none | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/QuestStartScreen.cs:115 |
| Menus (`followerRankUp`) | A follower's rank-up splash | "New bond" or "Rank up", follower, rank, "New ability", each ability and description | The splash opens | none | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/FollowerRankUpNotice.cs:120 |
| Menus | Calendar | "Calendar, <weekday>, day n of total", "<Weekday>, day n of total"; with `calendarMonth` (testing) "Calendar, month m, …" and "Month m, …" on a change of month | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`) | Metaphor.Features.Menus/CalendarFocus.cs:80 |
| Menus | Level-up points | Heading, member, points, stat, value, "n left" | Entering and each point spent | Navigation | interrupt | yes (opening no) | yes (`repeatRow`) | Metaphor.Features.Menus/LevelUpFocus.cs:70, :101 |
| Menus | New skill (archetype details) | Member, archetype, tab (or "Archetype details" with one tab), skill, position; on the study page, every skill instead of one and its position | Opening and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Menus/NewSkillFocus.cs:221 |
| Menus | New skill (archetype details) | "Rank n, weak to ..." | After the opening line, while tested | Navigation | queue | no | no | Metaphor.Features.Menus/NewSkillFocus.cs:224 |
| Menus | Akademeia > archetype change | The question, "Yes, 1 of 2", or the equipment notice, archetype, equipment | Opening and each focus move, while tested | Navigation | interrupt | yes | no | Metaphor.Features.Menus/ArchetypeChangeFocus.cs:94, :146 |
| Menus | Save and load | "Slot n" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`) | Metaphor.Features.Menus/SaveSlotFocus.cs:66, :76 |
| Menus | Shop | Top menu, rows, "name, n of total" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatMoreScreens`); on the Sell list R only, X is Select | Metaphor.Features.Menus/ShopFocus.cs:142, :236 |
| Menus | Shop quantity | "n, total n money" | The box opens; each up or down | Navigation | interrupt | yes | yes (`repeatMoreScreens`) | Metaphor.Features.Menus/ShopQuantitySpeech.cs:102 |
| Menus | Travel map | Destination name and detail | The panel shows a destination | Navigation | interrupt | yes | yes (`repeatMoreScreens`), while the map is up | Metaphor.Features.Menus/TravelMapDestination.cs:64 |
| Menus | Travel map | How to use the map | First time the map opens | Help | queue | no | no | Metaphor.Features.Menus/MenusModule.cs:348 |
| Menus | Settings (game) | "Settings", category, "n of 5"; page names | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/SettingsFocus.cs:148, :207 |
| Menus | Key Configuration | The focused cell: the action and its key or button | Entering and each focus move | none yet | interrupt | yes | yes (`repeatRow`), but not while it waits for a key | Metaphor.Features.Menus/SettingsFocus.cs:148 (said by KeyConfigSpeech.cs:20) |
| Menus | Difficulty | "Difficulty, name, n of 5" | Entering and each focus move | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/DifficultyFocus.cs:69 |
| Menus | Difficulty | The row's description | After the name, on entering or a move | Help | queue | no | no | Metaphor.Features.Menus/DifficultyFocus.cs:73 |
| Menus | Battle skill and item list | "Skills, name, n of total", a skill's cost and "Weak" (#165) before the position | Entering and each focus move | Navigation | interrupt | yes | the skill list only (`repeatRow`, #1761) | Metaphor.Features.Menus/BattleListFocus.cs:380 |
| Menus | Battle Order and Tactics | Heading, row, position | Entering and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Menus/BattleOrderFocus.cs:66 |
| Menus | Battle confirm (Retry) | Question, then "Yes, 1 of 2" | Opening and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Menus/BattleConfirmFocus.cs:63 |
| Menus | Battle Analyse | "Analyse, enemy, skill, n of total", moves | Entering and each focus move | Navigation | interrupt | yes | no | Metaphor.Features.Menus/BattleAnalyzeFocus.cs:145 |
| Menus | Battle Analyse | The focused skill's details | Details key | Key | interrupt | yes | no | Metaphor.Features.Menus/BattleAnalyzeFocus.cs:204 |
| Menus | Yes/no dialog | The question and answer, "n of 2" | A yes/no dialog opens or moves | Navigation | interrupt | yes (waits its turn behind another) | yes (`repeatRow`) | Metaphor.Features.Menus/YesNoDialogFocus.cs:140 |
| Menus | Skip scene | "Skip scene? <key> to skip, <key> to keep watching." | The skip menu opens in a cutscene | Navigation (?) | interrupt | yes | no | Metaphor.Features.Menus/SkipSceneQuestion.cs:144 |
| Menus | Name entry | Title, each character typed or deleted | Reaching the screen; each key | Navigation | interrupt | yes (typed text no) | no | Metaphor.Features.Menus/NameEntrySpeech.cs:106 |
| Menus | Name entry | How to confirm | Enter pressed | Key | interrupt | yes | no | Metaphor.Features.Menus/NameEntrySpeech.cs:162 |
| Menus | Name entry | "Name cannot be used" message | The game rejects the name | Notice | queue | yes | no | Metaphor.Features.Menus/NameEntrySpeech.cs:173 |
| Menus | Name entry | The name as typed | Read-back key (R3, F4) | Key | interrupt | yes | no | Metaphor.Features.Menus/NameReadBack.cs:87 |
| Menus | Key Configuration | The "press a key" prompt | A rebind starts | Notice | queue | yes | no | Metaphor.Features.Menus/KeyConfigPrompt.cs:89 |
| Menus | Any menu | The mod's keys for the menu | First time a menu opens | Help | queue | no | no | Metaphor.Features.Menus/MenuKeysOnOpen.cs:66 |
| Menus | Any menu | Details text, or "No more details" | Details key (F3, R3) | Key | interrupt | yes | no | Metaphor.Features.Menus/MenuControls.cs:204 |
| Menus | Any | Position, "n of total" | Entering and each move on an unknown screen | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/UnknownScreenFocus.cs:46 |
| Menus | Tested screens, while off | Position, "n of total" | As above, feature off | Navigation | interrupt | yes | yes (`repeatRow`) | Metaphor.Features.Menus/TestedScreensFallback.cs:39 |
| Menus | Any | The mod's keys that work here | Help key (F1 or chord) | Key | interrupt | yes | no | Metaphor.Features.Menus/KeyHelp.cs:148 |
| Menus | Any | The key list: place, then one action, its keys and its position; "Key list closed." | Help key with `keyHelpList` on, each step, and as it closes | Key | interrupt | yes (no when it closes by itself) | no | Metaphor.Features.Menus/KeyHelpList.cs:395 |
| Menus | Any | How to step through the key list and close it | First time it opens on each device | Help | queue | no | no | Metaphor.Features.Menus/KeyHelpListWiring.cs:51 |
| Menus | Any | The game's keys for the screen, then the mod's | Screen keys key (F11) | Key | interrupt | yes | no | Metaphor.Features.Menus/ScreenKeys.cs:76 |
| Menus | Any menu | The screen keys line | Each menu screen's first entry per opening | Help | queue | no | no | Metaphor.Features.Menus/ScreenKeysOnOpen.cs:61 |
| Menus | Mod settings menu | Name, section, row; value; "Settings closed."; "Nothing changed."; "...saved."; key prompts | F2 and each move or change | Key | interrupt | yes (reading queues) | no | Metaphor.Features.Menus/SettingsMenu.cs:391 (callers :154-:361) |
| Menus | Mod settings menu | Every binding as one list, or "No keys." | Enter or A on "Hear the key list" | Key | interrupt | yes | no | Metaphor.Features.Menus/KeyListRow.cs:26 |
| Menus | Mod settings menu | Replay tips confirmation | Enter or A on "Replay tips" | Key | interrupt | no | no | Metaphor.Features.Menus/ReplayTipsRow.cs:21 |
| Menus | Mod settings menu | What the settings menu does | First time it opens | Help | queue | no | no | Metaphor.Features.Menus/SettingsMenuWiring.cs:81 |

(?) judgement calls: the battle start-wipe line is a guess at a layout the code names only as "other" (BattleLayoutLines.cs:77); rank-ups
are BattleEvent as part of the results flow though they have their own screen; the dialogue choice summary is spoken
by the dialogue feature but is a game-started line; the game-over line is a fixed screen prompt (Notice or
Navigation); the title and skip-scene prompts are the player's arrival on a screen, so Navigation, but the game starts
them.

Not found: no separate chase-start voicing; the enemy-noticed line is also the chase start (`EnemyAwareness.cs`).
Tip rows (every `TipStore.Say` caller) and the shared focus helpers (`ListFocus.cs:26`, `MessageLines`) speak through the
rows above; they are not separate rows.

Row count: 114 (64 interrupt, 46 queue, 1 queue for a second line, 3 urgent).

## Repeat's reach

The two sites of #1305's first round, each behind its own testing setting (off until heard by ear). Neither hides the
binding from the game (`DialogueControls.Lingering`), unlike the pop-up and results sites, so neither can swallow a press
the game wants; what that costs is below.

| Site | Says | Collision case | Guard |
|---|---|---|---|
| Loot screen (`repeatLoot`) | The item description the window said, the last item's with several | Nothing the mod reads says when the window closes `[NEEDS VERIFICATION]`: the line is offered for 30 seconds, so an X press in the field soon after still says it (and attacks, the game's own X). Whether the window itself uses X is `[NEEDS VERIFICATION]` | `ItemGetNotice.OnScreen` (the 30-second bound); a new window clears it; a field pickup never sets it |
| A menu's focused row (`repeatRow`) | The last focus line of the screens that speak through the menus' shared speech (see the "yes (`repeatRow`)" rows) | A screen where the game's own action is X: the key is not hidden, so the game acts; on an opened quest (Jump to Map) the row isn't said over it, see below. Other screens whose sets hold X are left to `repeatMoreScreens`. Key Configuration while it waits for a key: the press is the binding, so repeat says nothing. The pad's X there is the game's own press: `InputFrame.Pad` hands Key Configuration every button as read (#1324), so no control takes it, and the repeat hears it only through `IKeyConfigPadControls` (#1756; found by ear on game build 548ddc95 with the Debug mod: X on a Key Configuration row said nothing while R did, and the session's message log showed each X read handed to the game on that screen; read `InputFrame.Pad`); Esc ends the wait (#1753), a pad cancel button is `[NEEDS VERIFICATION]` | `KeyConfigPrompt.Waiting` (cleared by Esc through `KeyConfigPrompt.Keys`) through `FocusedRowMemory.Blocked`; a screen left forgets the row |
| Camp Skill screen (#1761, round 2) | The last line the Skill screen said: member, tab or skill row (its output is tapped like the shared speech) | X on this screen as a game action is `[NEEDS VERIFICATION]`: no per-screen X table is saved, and the only X facts are Wield Arms in battle and the melee in the field (`action-default-keys-by-log-2026-12-01c.md`, action 78). The key is not hidden from the game, so if X does something here it acts as well as the row being said | `FocusedRowMemory` forgets at a screen left and at the first free-roam read (#1760) |
| Battle skill list (#1761) | The last line the list said: "Skills", the skill, its cost and Weak tag, position | Pad X there had no effect in the log of 2026-12-08's run 2: no animation, no game sound, the list stayed ([`battle-skill-list-x-press-by-log-2026-12-08.md`](../../raw-sources/battle-skill-list-x-press-by-log-2026-12-08.md)); an effect with neither is `[NEEDS VERIFICATION]` by ear. On the command wheel X is Wield Arms (same source), and nothing leaves the list when it closes back to the wheel, so the row must not outlive the list. Keyboard R there (battle's Item) is `[NEEDS VERIFICATION]` | `FocusedRowMemory.Shown`: a battle screen's row is forgotten once its cursor goes quiet (`CursorEvents.CalledRecently`, 250 ms). So X within 250 ms of leaving the list still says the row, and whether the list's cursor is still called during target selection is `[NEEDS VERIFICATION]` |
| Item, Tactics, Calendar, the Equipment item lists, save and load, the shop (`repeatMoreScreens`, #1761) | The last line the screen said; the shop's quantity box, its count and total | None in the game's button tables: X is in none of these screens' guide sets ([`guide-set-by-screen-class-static.md`](../../findings/guide-set-by-screen-class-static.md)). For the Item list and save and load the set itself is `[NEEDS VERIFICATION]` | `FocusedRowMemory`: forgotten as the screen is left, the menus close or free roam is read |
| Travel map (`repeatMoreScreens`, #1761) | The destination the pin is on, name and detail; nothing between places | None in guide set 96, which fits the map by its prompts `[NEEDS VERIFICATION]` | Only with a map frame in the last 250 ms (`TravelMapList.IsShown`) and no menu screen's cursor still called over it; that the main menu's goes quiet under the map is `[NEEDS VERIFICATION]` |

Where X is the game's own button, the press isn't repeated: Party (Tactics), Status (Royal Virtues), Equipment's
members (Change Party) and slots (Strongest), the shop's Sell list (Select), all with `repeatMoreScreens`, and an opened
quest (Jump to Map), always, by the guide-set finding. R still repeats on them, as none of their sets holds R's
action. The test is by binding, not by button (`RepeatButtonUses`): a press counts as the game's when its key, or any
of its pad buttons, is bound now to an action in the screen's set, in the game's live map (`BoundKeys`) and the repeat's
own settings. Nothing else kept, such as the loot line, answers that press either. That a screen hears no button
outside its set is `[NEEDS VERIFICATION]`. The Status page and Royal Virtues have no cursor record: each line is kept
under its own name while the page is open (`StatusPage.Open`, menus open) or the screen's scene is up, and forgotten
after. Royal Virtues is in no known set, so X repeats it; that the camp opens it on the same scene is
`[NEEDS VERIFICATION]`, and if it doesn't, R on it says the Status page behind it. Also left
out: every other screen that speaks through its own output (the System menu, Battle Order and confirm, the New skill
view), as their lines are not kept. Key Configuration while waiting is left out by design.

## Kinds in code

The policy is `SpeechPolicy` (`Metaphor.Core/Announcements/SpeechPolicy.cs`), behind the testing setting `speech.policy`;
the kind-to-class table is `SpeechKinds.ClassOf` (`SpeechKind.cs`). A call passes its kind as
`new Announcement(text, interrupt) { Kind = SpeechKind.X }`; a call with no kind is said as before, by its `Interrupt`
flag. An interrupt kind whose call doesn't interrupt is the next line of a set (the tilt line, a reply choice's first
option), so it follows the line before it.

These rows pass their kind so far: every menu built on `ListFocus` (main, quick, title, battle order,
battle confirm, difficulty, yes/no); the title prompt; the skip-scene question; the shop quantity; the details key; the
help key; the mod settings menu; the quick menu help; the difficulty description; the dialogue reader toggle; the
dialogue line, speaker name and choice summary; the repeat key; the game-over line; "Ambushed"; "Battle!"; the target
line and the target name; the enemy-noticed line; the reach callouts; the Status page; the situation and stun-skip
banners, the new-condition line and the member turn line (#1449, each in a set of its own); and, from
[#1385](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1385), the settings reload and key clash
lines, the battle's end line, the hit lines, the results and spoils lines (`BattleRewards`), the level-ups, the
rank-ups and the first-time tips. The rest follow in #1385.

Lines sent as one set pass a `SpeechSet` (`Set = set`, one object for the whole set): no line replaces a line of the
set while it waits, and only a later set from the same source replaces its waiting lines of that kind. The sets are a settings load or reload, a
win's results, its level-ups, its rank-ups, the lines on mod keys the game has since taken, each first-time tip on its
own (#2490), and an action's hit lines (a hit carries no action, so each move or item
banner starts the next set: `BattleBanners.ActionStarted`; that every action shows one is `[NEEDS VERIFICATION]`). A line dropped unsaid has its `OnDropped` called; the tip store uses it
to re-arm a tip a focus move dropped, so a tip is heard only once said. A kept set (`SpeechSet.Kept`, #1450: a win's
results) is not cut by the player's own move: the move waits for its line, the latest move in place of any earlier;
urgent and dialogue lines still cut it. `BattleResultsText` has no kind yet: it says
no label today.
