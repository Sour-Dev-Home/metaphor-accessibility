# Every screen the mod reads is recognised by its class; most also need the menus-open flag, and the Status page needs the Party list

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; our own Reloaded-II mod reading the running game's memory and hooking its
  functions, as those community mods do (the message logs of earlier play sessions, read only)
- **Sources:** [`menus-open-session6-2026-11-17.md`](../raw-sources/menus-open-session6-2026-11-17.md),
  [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`menus-by-ear-session-message-log-2026-11-22.md`](../raw-sources/menus-by-ear-session-message-log-2026-11-22.md);
  builds on [`save-load-slot-screens.md`](save-load-slot-screens.md) and
  [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md)
- **Functions:** none

The static half of #952 (idea credit: Arcana, the Persona 3 Reload access mod, github.com/ChipsAhoiMcCoy/arcana,
GPL-3.0, whose players found its calendar read from the menu but not from the bedroom; no code taken). Each screen is
recognised by its owner's class (`CursorScreens`, `KnownScreens`), never by the menu that opened it. But every screen
not marked `OutsideMenus` is dropped while the menus-open flag (the `CampStatus_IsClosed` global, `MenusOpenRead`)
reads closed, so a route that opens it without that flag would be silent. The Status page goes further: it is spoken
only on Y from the Party list. One script route skips that list (#1691). No script native opens the Calendar's choice,
and no logged session reached it but from the main menu.

## Evidence

**How each screen is recognised** (code at `origin/main` `bdddba82`):

- `MenuScreens.Observe` drops a cursor input when `!menusOpen && !outside`; `outside` is the screen's `OutsideMenus`.
- The flag is non-null while the main menu, the shortcut skill and item lists, the large map or the title is open,
  24 of 24 transitions (menus-open raw source). It isn't in battles or conversations; the shop and other NPC menus
  weren't tested there.
- It does read open on two routes outside the main menu: the shop was spoken (2026-11-22 by-ear raw source), and it
  opens only from NPC and field scripts (`FclShopStart`, below; 6 local logs have `YesNoChoiceSample` then `ItemShopMenuChoice`), and a save offered in a conversation spoke
  its slot list (local log 2026-12-04c run 2: a talk choice, a yes/no, serial 1299, then the 16-row list).
- The save and load lists have no class: `SlotScreens` names them from the prompt serial fetched first (1299 save,
  1634 load) and the row count (16, 17). A route with another prompt or count would leave them unnamed.
- `StatusPage` opens only on Y while the last cursor was the Party list (`StatusCharaSelChoice`).
- `ArchetypeTreeFocus` says the tree's nodes only while the last screen told is one of its tree screens
  (`TreeScreens`), which needs a cursor input there first.

**Other routes, from the scripts.** Of the script natives that open a screen (raw source list), these are used in the
field, event and scheduler scripts: `FclShopStart` (41 scripts: NPC and field init), `AcademiaStart` (26: field init
and follower scripts), `Savedata_SaveStart` / `_NameID` / `SavedataForExpired_SaveStart` (shared helper code in
hundreds of scripts), `Savedata_LoadStart` (2 door scripts), `CampStatus_OpenWithFixCharacter` (1 treasure-box script,
`tbox_0157_004`), `DifficultySelectOpen`, `SeqCallCalendar` (867 scripts, through shared code; the day-change
sequence, `[NEEDS VERIFICATION]` whether it shows `CalendarChoice` with a cursor). `CampStatus_Open`, `SeqCallCamp`
and `SeqCallStartMenu` are used by none. No native names the Calendar's choice, the quest list, the Followers list,
the Item, Skill or Equipment lists, the Memorandum or the tutorial list.

**Routes in the logs.** All 28 local message logs (2026-11-21 to 2026-12-05), screen changes from the `cursor`
records. The 2026-12-05 runs: the quick menu to the Memorandum, Settings and the load list; the main menu to
Followers, Party, the Archetype Tree and System; a conversation to New Game's difficulty; all spoken. Across all logs
the Calendar was entered 8 times, each from `RootMenuChoice`; the Archetype Tree's pick 5 times, 4 from
`RootMenuChoice` and once back from an unclassed 6-row list it had opened (2026-11-24); the item list from `RootMenuChoice` and, in 2026-12-04b run 2, from the quick menu (spoken).

| Screen (class) | Route | Recognition depends on route? | Result |
|---|---|---|---|
| Calendar (`CalendarChoice`) | Main menu | yes: menus-open flag | read (8 logged entries) |
| Calendar | Day-change sequence (`SeqCallCalendar`) | yes: menus-open flag | unknown: cursor not shown `[NEEDS VERIFICATION]` |
| Calendar | Field object or NPC | n/a | none found: no native opens it |
| Archetype Tree (`AcademiaClassGetCharaSel` and tree) | Main menu | yes: flag, a tree-screen cursor | read (2026-12-05) |
| Archetype Tree | The Akademeia, from field and follower scripts (`AcademiaStart`) | yes: flag, a tree-screen cursor | unknown (never logged) |
| Party list (`StatusCharaSelChoice`) | Main menu | yes: flag | read (2026-12-05) |
| Status page (no cursor) | Y on the Party list | yes: the Party list, Y, flag | read by `StatusPage` (its by-ear checks are in its remarks) |
| Status page or Party | Treasure-box script (`CampStatus_OpenWithFixCharacter`) | yes | likely silent (#1691) |
| Item list (`ItemMenuChoice`) | Main menu; quick menu | yes: flag | read |
| Item list | Field shortcut (`fldScene_ItemList`) | yes: flag (reads open there) | unknown: class not logged |
| Skill lists (`SkillCharaSelChoice`, `SkillSelectChoice`) | Main menu | yes: flag | read |
| Skill list | Field shortcut (`fldScene_SkillList`) | yes: flag (reads open there) | unknown: class not logged |
| Equipment screens | Main menu | yes: flag | read |
| Quest list (`CampQuestChoice`) | Main menu | yes: flag | read |
| Quest list | Straight after the Memorandum list | yes: flag | unknown: 2 entries, 2026-11-21 only, not spoken then |
| Followers (`CooperationMenuChoice`) | Main menu | yes: flag | read (2026-12-05) |
| Memorandum (`GlossaryListChoice`) | Main menu; quick menu | yes: flag | read (2026-12-05) |
| Tutorials (`SystemTutorialChoice`) | System menu | yes: flag | read |
| Settings (`ConfigTopChoicePc` layouts) | Title; quick menu; System menu | yes: flag (title reads open) | read (2026-12-05) |
| Save list (no class) | System menu; quick menu | yes: serial 1299, 16 rows, flag | read |
| Save list | Save offered in a conversation | yes: as above | read (2026-12-04c run 2) |
| Load list (no class) | Title; quick menu; System menu | yes: serial 1634, 17 rows, flag | read (2026-12-05) |
| Load list | Door scripts (`Savedata_LoadStart`) | yes: as above | unknown (never logged) |
| Shop (`ItemShopMenuChoice`, `ItemShopChoice`) | NPC (`FclShopStart`) | yes: flag | read (2026-11-22) |
| Main menu, quick menu, System menu | Field; main menu | yes: flag | read (2026-12-05) |
| Title (`TitleChoice`) | Game start; return to title | yes: flag (reads open) | read |
| Yes/no, warning, difficulty, level up, new skill, battle lists and Order | Any | no: `OutsideMenus` | read (2026-12-05) |

Out of scope: screens the mod doesn't read at all, such as the quest
accept popup (`QuestUI_Open_Accept`), the follower rank-up (`FollowerUI_Start`) and the travel map (`SortieMapUI_*`).
The safe-room menu (`SafeRoomMenuUI_Open`) is an ordinary talk choice, which the mod reads
([rest area menu note](rest-area-menu-is-a-masked-talk-choice-static.md)).

## Steps

Git Bash grep and awk, .NET SDK 9.0, 2026-12-05; game build above.

1. Code: `grep -rn "OutsideMenus" src`, `CursorScreens.Rules`, `KnownScreens.All`, and each screen's `Screen`.
2. Scripts: extract `COMMON/field/`, `COMMON/event/` and `COMMON/scheduler/` `.cnut` files as in
   [the story-order note](story-order-from-scripts-static.md), steps 1 and 2, then for each native name
   `grep -rlaw <name> --include=*.cnut extracted/<folder> | wc -l`. A name in a file's literals is counted as a use;
   shared helper code puts some names in hundreds of files, so a count isn't a caller count.
3. Logs: for each local `message-log.txt`, collapse the `ms cursor` records to changes of `screen=` (an unclassed one
   with its `count=`), count the transitions, and look up the `transcript.txt` line at each entry's time. The logs
   hold game text and stay local. "Read" means a line was said within 1.5 s of at least one logged entry on that
   route; older sessions predate some screens' speech, so a silent old entry isn't counted against a route.
