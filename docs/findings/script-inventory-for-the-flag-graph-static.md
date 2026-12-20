# Every script in base.cpk reads: 2,191 Squirrel scripts hold the flag logic, Flags.dat names every flag

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md);
  [`atlus-evt-ecs-format-community-2026-11-24.md`](../raw-sources/atlus-evt-ecs-format-community-2026-11-24.md);
  builds on [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md),
  [`event-and-scene-data-static.md`](event-and-scene-data-static.md) and
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md)
- **Functions:** none

The first step of #1870: what the story flag graph can be built from. `base.cpk` is the only archive the mod reads
(`ModEntryPoint` opens it) and the only one in the game folder. Its story logic is in one format, compiled Squirrel
`.cnut`, and all 2,191 read. Every flag set, cleared or tested in them is a call to `BitOn`, `BitOff` or `BitGet`, and
96% of those calls name the flag as a constant. `COMMON/event/Flags.dat` is a plain-text list naming all 13,874 flags,
the story steps among them (`SNR_PROGRESS_*`). The other formats either hold no flag logic (scene timelines, message
files) or are tables that link triggers to script functions, three of which no reader in the repository reads yet.

## Evidence

**Formats.** From `cpk-extract list base.cpk`, then `story-flags --inventory` over the extracted files:

| Format | Files | What it is | Reader in the repo | Read | Failures |
|---|---|---|---|---|---|
| `.cnut` | 2,191 | Compiled Squirrel 3 scripts | `SquirrelScript` (`Metaphor.Features.Field`) | 2,191 | none |
| `.evt` | 783 | Scene timelines | `EvtTimeline` (`tools/Metaphor.ScriptTable`) | 783 | none |
| `.ecs` | 783 | Scene sound commands | none | | |
| `.msg` | 34,739 (2,666 to 2,673 a language, 13 languages) | Message text with tags | `MessageLibrary` (not run here) | | |
| `.hittbl` | 254 | Collision volume to script function, with flag guards | `FieldExits.ParseTable` | 209 | 45 `COLLIS_TABLE`, all in `layout_old/collision` |
| `.doortbl` | 151 | Door to door-script function | `tools/Metaphor.FieldGeometry` (#1869, not run here) | | |
| `.gmk` | 72 | Gimmicks | `tools/Metaphor.FieldGeometry` (#1869, not run here) | | |
| `.npctbl`, `.npc`, `.mobtbl` | 164, 167, 274 | Tables in `layout/npc`; `.npctbl` names talk functions | none | | |
| `.ghttbl` | 46 | `GAYATBL` volumes named `gaya_*` | none | | |
| `.act`, `.acttbl` | 33, 1 | Action spots and the table of where each lands, with a flag guard ([note](field-action-spots-join-areas-static.md)) | `tools/Metaphor.FieldGeometry` (#2054, not run here) | | |
| `.hourtbl`, `.mps` | 14, 3 | Tables in `layout/hour`, `layout/mission` | none | | |
| `.ght` | 30 | Files in `layout/collision` beside `.ghttbl` | none | | |
| `.enmtbl`, `.gmctbl`, `.gpstbl`, `.ladtbl`, `.objtbl`, `.tbxtbl` | 2, 2, 1, 1, 1, 1 | One table each in `layout/enemy`, `gimmick`, `gather`, `ladder`, `obj`, `tbox` (and `layout_old`) | none | | |
| `.inc` | 1 | `COMMON/link/TrophyID.inc` | none | | |
| event `.xml` | 70 | Per-day scene entries with conditions | none | | |
| event `.dat` | 12 | Name lists: `Flags.dat`, `Counters.dat` and others | `ScriptInventory.ParseFlagNames` (`Flags.dat`) | 1 | |
| `.tbl` | 283 | 263 in `battle/table/enemyai` (enemy AI), 19 in `battle/table`, 1 in `message` | Several of the 19 by `Metaphor.Core` (items, skills, enemies); none of the AI ones | | |

No `.bf` or other flow script exists. No compiled Squirrel hides elsewhere: a byte search for its magic (`fa fa 52 49
51 53`) over the 223 `.bin` files under `field/source`, `mission/source`, `init/data`, `battle/table` and
`growth/source` finds none (the 1,427 `.bin` under `ui` weren't searched).

**Scripts by kind** (distinct functions: a library function many scripts include counts once; 7,568 distinct, 1,465,371
with every copy):

| Kind | Scripts | Functions | Set or clear a constant flag | Test one |
|---|---|---|---|---|
| `field/npc` (talk) | 1,089 | 1,483 | 301 | 323 |
| `field/init` (field entry) | 258 | 537 | 242 | 319 |
| `field/collision` (walk-in and interact volumes) | 213 | 1,891 | 431 | 558 |
| `field/door` | 154 | 291 | 66 | 124 |
| `field/gimmick`, `gather`, `tbox` | 70, 64, 40 | 140, 93, 208 | 37, 54, 79 | 51, 13, 67 |
| `field/entry`, `function`, `map` and 11 smaller | 90 | 606 | 97 | 200 |
| `scheduler/script` (the calendar) | 14 | 897 | 131 | 15 |
| `event/script` (scene-side: `event_main`, `_follower`, `_quest`) | 3 | 181 | 129 | 12 |
| `battle/event`, `battle/script` | 82, 89 | 444, 653 | 170, 127 | 127, 116 |
| `ui/*`, `game/*`, `shop`, `quest` | 25 | 144 | 30 | 51 |

**Flag calls.** One integer argument after `this`, loaded by the one instruction between the name lookup and the call,
is a constant flag; anything else is a variable flag:

| Call | Calls | Constant flag | Variable flag | Distinct constant flags | Named in `Flags.dat` |
|---|---|---|---|---|---|
| `BitGet` | 8,849 | 8,550 | 299 | 1,552 | 1,552 |
| `BitOn` | 4,310 | 4,056 | 254 | 2,183 | 2,178 |
| `BitOff` | 2,183 | 2,071 | 112 | 576 | 572 |

- **Names.** `Flags.dat` is `NAME = number,` lines, 13,874 of them. The chapter 1 objective rows' flags `0x1166` to
  `0x1193` are all `SNR_PROGRESS_*` (`0x1166` is `SNR_PROGRESS_E01_START`). The 168 `SNR_PROGRESS` flags run `0x1164`
  to `0x120b`, which settles the earlier note's `0x12ff` guess. 165 have a constant `BitOn`; the three that don't are
  the end markers `0x1164` (`SNR_PROGRESS_HEAD`) and `0x120b` (`SNR_PROGRESS_TAIL`), and `0x118b`
  (`SNR_PROGRESS_E07_START`), the one row the earlier
  note left without a setter. The prefixes of what `BitOn` sets: `FLD_FLAG` 492, `DNG` 402, `SNR_PROGRESS` 165,
  `DNG_FLAG` 149, `FLD_QUEST` 108, and a tail of follower (`FLW_*`), event and system flags.
- **Examples.** Walk-in: `collision/f_0001_001`'s `Col_e02_002_001` tests `0x1168`, sets `0x1169` and plays
  `e02_002_001` ([story order](story-order-from-scripts-static.md)). Talk: `npc/npc_BARRACK`'s `talk01` sets `0x118a`
  under a `0x1174` test (same note).

**Triggers.** Distinct functions calling each, by kind (full lists in the tool's report):

- `SeqCallEvent` (starts a scene by id, 819 of 862 calls with a constant id): `field/collision` 111, `scheduler` 99,
  `field/npc` 57, `field/door` 25, `field/init` 25.
- `SeqCallCalendar` (169 calls, all with no argument): `field/collision` 58, `field/npc` 30, `field/init` 14,
  `field/door` 9, `scheduler` 9. This is the rest: the campfire's `CampFire` volume asks, then calls
  `SeqCallCalendar()` ([draft waypoints](objective-draft-waypoints-chapter-1-static.md)). It names no flag; the
  calendar moves on and the `scheduler` script's slot function (`day_<dd>_<slot>`) sets the flags.
- Interact and walk-in: the 209 hit tables hold 1,833 rows, `+0x2c` kind 1 on 1,129, kind 2 (prompted) on 466, other
  or none on 238; 236 rows need a flag at `+0x30` and 477 name a done flag at `+0x32`.
- Talk: an NPC's talk function (`talk01`, `talk02`, ...) is named in its field's `.npctbl`: the string `talk01`
  is in `f_0001_001.npctbl` 62 times. No reader links them yet.
- Menus and choices: in-script prompts are `MsgRequestSelect_Ex` (584 calls) and `MsgGetSelectedID` (1,111); their
  branches are code, so a choice reads as the `if` around its block. `SeqCallStartMenu` is called twice.

**Where the trail goes dark.**

1. **Variable flags:** 665 calls (299 tests, 254 sets, 112 clears) under 112 function names
   (`Car_AccessSpot_Col_Ctrl` 150, `talk01` variants 123, `DNG_G_ReturnGAISENSHYA_msg` 30). Where the flag comes by
   `MOVE` from a register, a throwaway scan (not committed, functions deduplicated by name and size, not as the tool
   does) put the nearest earlier write a `LOADINT` for 334 of 552, a parameter for 81, another register for 72 and a
   call's result for 61; that split is `[NEEDS VERIFICATION]` until the graph's own constant propagation counts it.
2. **Engine calls:** 1,125 names no script defines, called 63,493 times (script-defined: 1,511 names, 44,234 calls).
   Whether any sets a flag inside the engine is `[NEEDS VERIFICATION]`; `0x118b`'s missing setter is the one known
   case where it may: `Election_SetRankByFlag` makes `BitOn`'s call behind an unread check
   ([chapter 3](chapter3-story-steps-static.md#what-sets-0x118b)). Story state that isn't a flag: counters
   (`CounterGet` 738, `CounterSet` 619, names in `Counters.dat`), quests (`Quest_*`, 592 `Quest_GetStatus`), follower
   ranks (`FollowerGetRank` 610) and the calendar (`GetCalendarTime` 432, `GetCalendarDay` 109).
3. **Callbacks registered by name:** 40 engine names holding `Register`, `Script`, `Callback` or `Func`
   (`FldHitCollisRegisterTimerScript` 43, `FldEnemyRegisterEventHitScript` 40, `FldEntryEnemyCheckScript_Register`
   27, ...), 739 calls (step 4); which function runs when is the engine's.
4. **Unnamed callees:** 197 calls whose closure isn't a constant name.
5. **Tables with no reader:** `.npctbl` (talk), `.ghttbl`, `.hourtbl`; whether their rows hold flag guards like
   `.hittbl`'s is `[NEEDS VERIFICATION]`. `.acttbl`'s do
   ([action spots](field-action-spots-join-areas-static.md)). The 70 event entry `.xml` hold 298 conditions, all on counters
   (`CNT_*`), none on flags.
6. **Scenes:** EVT command records' four words at `+0x20` (EvtTool's condition fields) are non-zero on 8,207
   commands in 470 files, but none exceeds 26 (the four words' largest values are 4, 11, 26 and 5), never a flag
   number, so they look like choice branches (`[NEEDS VERIFICATION]`). 122 EVTs name a script in
   `COMMON/event/script` at `+0x60`, whose functions are read with the rest. The English `.msg` files use 36 tag
   names (`WAIT`, `VOICE`, `BUSTUP`, ...), none for flags; the one
   conditional tag, `<CONDITION n n>`, appears only in 7 system help files.

## Next step for the graph

Use the reader the graph already has (`tools/Metaphor.StoryFlags`), widened: every script kind, every flag, records
named by `Flags.dat`. Before the records, add constant propagation within a function and one hop into helpers, which
the throwaway scan suggests covers most of the 665 variable flags; count what is left as "unknown setter". Link
triggers from the tables:
`.hittbl` (done), `.doortbl` and `.gmk` (#1869's readers), then a new `.npctbl` reader for talk. Model
`SeqCallCalendar()` as "next calendar slot" into the `scheduler` functions.

## Steps

.NET SDK 9.0, 2026-12-09; `METAPHOR_GAME_EXE` set to the Steam install's exe.

In Git Bash from the repository root, with `cpk='dotnet run --project tools/Metaphor.CpkExtract -c Release -v q --'`:

1. `$cpk list base.cpk > list.txt` lists 96,883 files (size, tab, path); `cut -f2 list.txt | grep -o '\.[^./]*$' | tr
   A-Z a-z | sort | uniq -c` counts them by extension.
2. `cut -f2 list.txt | grep -iE '\.(cnut|evt|ecs|mps|inc|npc|act|gmk|ght|[a-z]*tbl)$|^COMMON/event/.*\.(dat|xml)$' |
   xargs -d '\n' -n 300 $cpk extract base.cpk --out extracted/1870` extracts the 5,340 files.
3. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --inventory extracted/1870 --out
   out/script-inventory` prints `files 5340 in 25 formats; scripts 2191, read 2191; distinct functions 7568` and
   writes `script-inventory.md` (formats, hit rows, kinds, flag calls, flag names, callers, top names) and
   `script-calls.tsv` (every called name). Ids, names and counts only.
4. Callbacks: `awk -F'\t' '$7=="engine" && $1 ~ /Register|Script|Callback|Func/ {n++; c+=$2} END {print n, c}'
   out/script-inventory/script-calls.tsv` prints `40 739`.
5. Event entries: `grep -rh '<Condition>' extracted/1870/COMMON/event/entry | wc -l` prints 298, and `grep -rh
   '<Condition>CNT_'` the same. Talk names: `grep -ao talk01 .../layout/npc/f_0001_001.npctbl | wc -l` prints 62.
6. Messages: `cut -f2 list.txt | grep '^EN/.*\.msg$' | xargs -d '\n' -n 300 $cpk extract base.cpk --out
   extracted/1870msg`, then `grep -rhoE '<[A-Za-z_][A-Za-z_0-9]*' extracted/1870msg | sort -u | wc -l` prints 36 and
   `grep -rlE '<CONDITION' extracted/1870msg | wc -l` prints 7.
7. Embedded scripts: extract the `.bin` under `COMMON/{field,mission,growth}/source`, `init/data` and `battle/table`
   (223) to `extracted/1870bin`; `LC_ALL=C grep -rlaF $'\xfa\xfaRIQS' extracted/1870bin | wc -l` prints 0 (and 14
   on `extracted/1870/COMMON/scheduler`, as a control).
8. EVT words: for each `.evt`, the command table's count, offset and record size are the three `int32` at `+0x40`;
   reading each record's four `int32` at `+0x20` gives 8,207 records with any non-zero, in 470 files, maxima 4, 11,
   26, 5. The script path's offset and length are the two `int32` at `+0x60`; 122 have a length above 0. A short
   script did this read; it isn't committed.
9. Delete `extracted/` afterwards; nothing from it is committed.
