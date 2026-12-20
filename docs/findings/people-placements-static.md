# People stand at their people-table rows and Followers at their follower-layout records, each gated by flags, day or night, weekday and weather

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.StoryFlags`), output kept in git-ignored `extracted/`; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`calendar-schedule-and-time-gates-static.md`](calendar-schedule-and-time-gates-static.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md),
  [`world-model-objects-static.md`](world-model-objects-static.md),
  [`field-follower-layout-names-kind-5-static.md`](field-follower-layout-names-kind-5-static.md),
  [`field-quest-npc-layout-names-kind-1-static.md`](field-quest-npc-layout-names-kind-1-static.md),
  [`objective-free-days-and-night-static.md`](objective-free-days-and-night-static.md) and
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md)
- **Functions:**
  - app::fld::fldNpcLayout::vf5 | 0x5a37f0 | .ecode | Field | known only | Loads a field's people table into `0x520`-byte entries: flag pairs, the time, weekday and weather lists, flag and day windows. | finding
  - unnamed, at 0x5a3450 | 0x5a3450 | .ecode | Field | known only | Tests a people-table entry against the story flags and the calendar: whether the person is placed now. | finding
  - unnamed, at 0x5a29f0 | 0x5a29f0 | .ecode | Field | known only | Returns a people table's row by index (`index × 0x194 + 0x10`). | finding
  - unnamed, at 0x599210 | 0x599210 | .ecode | Field | known only | Whether the day count is inside a pair's `[from, until)`, `0xffffffff` being open. | finding
  - unnamed, at 0x72ab70 | 0x72ab70 | .ecode | Field | known only | Copies a day's `0x260`-byte calendar record and returns its first eight bytes shifted right by 16. | finding
  - unnamed, at 0x72ac80 | 0x72ac80 | .ecode | Field | known only | Today's holiday byte: `0x72ab70` for the day count, read as a byte; the people test's holiday mode reads it. | finding
  - IsCalendarHoliday | 0x90b050 | .ecode | Field | known only | Script function: returns `0x72ac80`'s byte. | finding
  - unnamed, at 0x55ce20 | 0x55ce20 | .ecode | Field | known only | Tests a quest person's row: mode, map, time, weekday and weather lists, appear and leave flags, hiding pairs and day windows. | finding
  - unnamed, at 0x55d300 | 0x55d300 | .ecode | Field | known only | A flag pair passes while its first flag is on (or `0xffff`) and its second off (or `0xffff`). | finding
  - unnamed, at 0x6955f0 | 0x6955f0 | .ecode | Field | known only | Makes a unit for every row of quests 0 to `0x86` that `0x55ce20` passes with the map check. | finding

For #2191 (the oracle, #1869), and #2209. Who stands where comes from two tables:

- **People** (the `.npc` records a field's people table names): each row is one placement, at its `.npc` record's
  position, and the engine shows it when its gates pass. The gates are proven from the loader and the test, below.
- **Followers** (the game's word for bond characters; the follower layout's groups 2 to 15): each record names a map
  and a `.npc` record there. Which flags and bits gate a record is read from the data only, because the test is in
  `.text1`.

`dotnet run --project tools/Metaphor.StoryFlags -c Release -- --people <extracted folder>` writes
`data/people/placements.json` (ids, flags, positions and file names only); with `--check` it says whether the file is
current. Each line lists the conditions that limit it under `proven` or `guessed`. Nothing here has been heard in the
game.

## Evidence

### The people table's gates

`fldNpcLayout::vf5` (`0x5a37f0`, path string `npcLayout\fldNpcLayout.cpp`) reads each `0x194`-byte row (`0x5a29f0`
finds a row the same way) into a `0x520`-byte entry. `0x5a3450` tests that entry: the offsets of its lists match the
loader's, and both sit beside `fldNpcLayout`'s vtable functions. It returns 0 (not placed) when any of these fails:

| Row bytes | Entry | Test in `0x5a3450` |
|---|---|---|
| `+0x7f`, `+0x7e` ×4, `+0x7f` ×2 | 7-entry list `+0x38` | entry `[time]`, the time from `0x3b03e0` (`GetCalendarTime`) |
| `+0x80` to `+0x84` | 5-entry list `+0x50` | entry `[weekday]`, from `0x72a140` (`GetCalendarDow`, day mod 5) |
| `+0x85`, `+0x86`, `+0x87`, `+0x88` ×5, `+0x85`, `+0x88` | 10-entry list `+0x68` | entry `[weather]`, from `0x72a8d0` (`GetCalendarWeather`), or `0x72a980` for a field whose table entry says so |
| `+0x6`/`+0x8`, `+0xa`/`+0xc`, `+0xe`/`+0x10` | `+0x20` to `+0x34` | a pair per list that skips it while set; no row sets them |
| `+0x12`, `+0x14` | `+0xb8`, `+0xbc` | when either is set, `0x594ae0` given `+0xb8` must pass |
| `+0x16` to `+0x3d`, ten `u16` pairs | `+0xc8` (`SeasonFlag` ×10) | hidden while the first flag is on and the second off (`0xffff` counts as on, then off) |
| `+0x68`, `+0x69` | `+0xc0`, `+0xc4` | placed only while the day count is in `[from, until)` (`0x599210` given `+0xc0`) |
| `+0x6a` to `+0x7d`, ten byte pairs | `+0x128` (`SeasonDay` ×10) | hidden while the day count is in `[from, until)` |
| `+0x41` | `+0xb0` | 1: a day `0x72ab70` marks skips the weekday test; 2: placed only on such a day; 3: never on one |

The time list is indexed by the time 0 to 6, `yoake` to `shinya` ([schedule](calendar-schedule-and-time-gates-static.md)).
So the eleven bytes at `+0x7e` are:

- `+0x7e` **day** (`asa`, `gozen`, `hiru`, `yugata`) and `+0x7f` **night** (`yoake`, `yoru`, `shinya`), not weather as
  the calendar finding guessed;
- `+0x80` to `+0x84` the **weekdays** 0 to 4, Flames to Idols Day
  ([date and time](calendar-date-time-and-quests-static.md));
- `+0x85` to `+0x88` four **weather groups**: weather 0 or 8, weather 1, weather 2, and weather 3 to 7 or 9. That
  the weather is 0 to 9 comes from the list's ten entries; what each value is (fine, rain and so on) is
  `[NEEDS VERIFICATION]`.

`data/calendar/people-hours.json` (format 2) now writes them as `dayNight`, `weekdays` and `weather`.

**`holiday`** (`+0x41`), proven (2026-12-20, #2249): `0x5a3450` tests the mode against `0x72ac80`, the byte at `+0x2`
of today's calendar record (through `0x72ab70`). The script function `IsCalendarHoliday`
([registered at `0x90b050`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)) returns that same call's byte,
so the mode reads "1: on a holiday skip the weekday test; 2: only on a holiday; 3: never on one". 19 rows use it. Which
days are holidays is the calendar file's, not read here.

Guessed, and marked so in the data:

- **`from`, `until`** (`+0x12`, `+0x14`): the engine passes the pair's address to `0x594ae0`, a jump to `0x659e9c0`
  in `.text1`, which isn't followed. The inline flag tests beside it pass when the first flag is on and the second
  off, so this pair reads as "placed from the first flag until the second" `[NEEDS VERIFICATION]`. The weekday and
  weather pairs go through the same jump; no row sets them, so the lists alone decide, which is why `weekdays` and
  `weather` count as proven. `0x5a3450` reads the pair itself only to compare each flag with `0xffff` before the call
  (2026-12-20, #2249), and the stub's target isn't followed, so the pair stays guessed.
- **`chapters`**: the story flags `0x1166` on are numbered in story order. A row's chapters run from the chapter of
  its `from` flag to that of its `until` flag, using the chapters' first flags ([chapters](chapters-whole-game-static.md)).
  Both ends are inclusive: a person whose `until` flag is a chapter's first flag is still listed in that chapter.
  Flags outside `0x1166` to `0x12ff` give no chapter.

Not read: a 17-entry list built from the row's talk names at `+0x10c`, which `0x5a3450` indexes by a `.text1` value,
and the field table that picks `0x72a980` over `0x72a8d0`.

**Counts.** 1,663 named rows in 144 fields; 1,649 stand at a `.npc` record the world model places. Limited by:

| Condition | Rows | Proven or guessed |
|---|---|---|
| day or night | 534 (305 day only, 127 night only, 102 neither) | proven |
| weather | 384 (90 with no group) | proven |
| a hiding flag window | 160 | proven |
| weekday | 146 (95 with no weekday) | proven |
| day-count window, hiding day window | 9, 1 | proven |
| `from`, `until` | 544, 449 | guessed |
| a chapter | 313 | guessed |
| holiday mode | 19 | proven |

Rows with no slot, weekday or weather left never pass the test, so a script must place them, if anything does
`[NEEDS VERIFICATION]`. The calendar finding's 51 and 294 count only rows with some but not all of a group.

### Followers

`FollowerLayout.bin` (`FLWLYT`; [follower layout](field-follower-layout-names-kind-5-static.md)) holds 14 groups (group 1 empty) and
525 records of `0xa8` bytes. `0x539820` copies each into a `0xe0`-byte row:

- `u16` `+0x0`, the NpcID; one or two per group (NpcIDs 1862 to 1932, 1969, 69 and 963);
- `u16` `+0x2`, a **map number**: all 525 records name a map whose field has a `.npc` record of the name at `+0x28`, so
  every record joins to a world-model position (proven by the join);
- strings at `+0x28` (that `.npc` record), `+0x48` (a script file), `+0x68` (its function) and `+0x88` (a message
  file);
- `u16`s `+0x10` to `+0x1a`, read as three "from" flags and three "until" flags: records that pair `0x115` and
  `0x1203` swap them between the two halves. `[NEEDS VERIFICATION]`;
- the bits at `+0x1c`, copied to 15 bytes (bit 13 is skipped). Bits 8 to 12 are a group of five, like the weekdays,
  and bits 1 to 7 a group of seven, like the slots; bit 0 is never set. Reading them as weekdays and slots
  `0` to `6` is `[NEEDS VERIFICATION]`, as are bits 14 and 15 (`extra` in the data);
- six more `u16`s at `+0x4` to `+0xe`, not read (`unread`).

The test that picks a record (`0x525250` walks groups 1 to 22 and calls `0x5d55ac0` in `.text1`) can't be read, so
every follower condition is `guessed`. Where Followers stand between missions: 129 of the 525 records are on the
runner, `f_0030_001` ([free days](objective-free-days-and-night-static.md)); the rest are in town fields, the most in
`f_0011_001` (39), `f_0001_001` (35), `f_0003_003` (30) and `f_0004_001` (28). Each group has records in several
fields, chosen by flags, so a Follower stands in one place per story stretch. That only one record of a group is
placed at a time is `[NEEDS VERIFICATION]`.

### Quest givers

Quest givers (kind 1) stand at `QuestNpcLayout.bin`'s records, which #2194's `data/quests/quests.json` reads. Their
calendar gates are the people table's: `0x55d5e0` fills the time list (`+0xa0`) from the record's `u32` at `+0xc`,
bit 2, bit 1 ×4, bit 2 ×2 (bit 1 day, bit 2 night); the weekday list (`+0xb8`) from bits 3 to 7; and the weather list
(`+0xd0`) from bits 8 to 11, in the same order as `+0x85` to `+0x88`. `0x55ce20` tests those lists with the same
getters, so these are proven too. `data/quests/quests.json` carries them as each person's `slots`, `weekdays` and `weather` (#2248).

The rest of the row (2026-12-20, #2249). `0x55d5e0` copies, into the `0x660`-byte entry `0x55ce20` tests:

| Record | Entry | Test in `0x55ce20` |
|---|---|---|
| `u16` `+0x0` | `+0x8` | fails unless it is 2 (`0xffff` reads as -1) |
| `u16` `+0x4` | `+0xc` | the map: fails when `0xffff`, and, when the caller asks, unless it is the map given (or `0x71b610`'s) |
| `+0x10`/`+0x12`, `+0x14`/`+0x16`, `+0x18`/`+0x1a` | `+0x88` to `+0x9c` | a pair per list that skips the time, weekday or weather list while it passes `0x55d300` |
| `+0x1c`, `+0x1e` | `+0x140`, `+0x144` | placed only while `0x55d300` passes: the first flag on and the second off, `0xffff` passing either |
| ten pairs from `+0x20` (`+0x20`/`+0x22`, `+0x24`/`+0x26`, ...) | `+0x150` | hidden while the first flag is on and the second off |
| `+0x48`, `+0x4a` | `+0x148`, `+0x14c` | placed only while the day count is in `[from, until)` (`0x55d2b0`) |
| ten day pairs from `+0x4c` | `+0x1b0` | hidden while the day count is in `[from, until)` |
| `+0xc` bit 12 | `+0x138` | with `0x3b07e0(3)` (not read), lets the next two tests run; with neither, the row fails |
| `+0xc` bits 14 to 30 | 17-entry list `+0xf0` | the entry at a value from a `.text1` call must be set |
| the 15 talk slots from `+0x14c` | 15-entry list `+0x118` | an entry is false only for a slot that is `-`; indexed by a value from a stub into `.text1` (not read) |

The time and weather lists are also skipped when that same unread value is 3 and a value read through `+0x610` is 0 or
`0x23`; the weekday list never is. `0x6955f0` and `0x692ad0` call `0x55ce20` for every row of quests 0 to `0x86`, asking for the
map check with the map left to `0x71b610` (not read), and allocate a unit (`UnitList.h`) for each row that passes, so
the test is what places a quest person.

So the appear and leave flags are proven, and the flags the data file called phases are hiding pairs. A row never passes
when its `+0x0` isn't 2, its map is `0xffff`, its weekday list is empty with no skip pair, bits 14 to 30 are all clear, or every talk slot is
`-`. In the data, all 19 rows with no gate bit set fail (their weekday list is empty), and the 15 whose `+0x0` isn't 2
are among them. In `quests.json` they are the givers of quests 4 (`+0x0` 1), 35 and 131 (`0xffff`), and the target
people of quests 27 (`+0x0` 2, but no bit and every slot `-`) and 32. None of the 62 rows sets a skip pair or a day
window. The givers of quests 4 and 131 have people-table rows of the same name on the same fields (`f_0001_003`
rows 34 and 35, `f_0013_010` rows 3, 4, 5 and 11), so the people table may place them; quest 35's has none, so what
places that giver, if anything, is `[NEEDS VERIFICATION]`. `data/quests/quests.json` writes the pairs as `hidden` and
the outcome as each person's `spawns`.

### Follower flags against the Followers' scripts (2026-12-20, #2249)

Same build; scripts and data only. The engine's record test is in `.text1`, so this checks only whether the "from"
flags are ones the scripts set. Over every `.cnut` in `COMMON/` (story-flags' graph, constant flags only):

- **Each Follower's own bond script sets one of their "from" flags.** `NN_<name>.cnut`'s `fNN_RankUp_CallEV` sets
  `0x113` plus the group for groups 2 to 5, 7, 8, 10, 11, 13 and 14 (`0x115` to `0x120`), and each group has records
  whose "from" holds that flag (2 to 10 records each). Group 12's sets `0x11e`, `0x1ac` and `0x1dc`, and `f12_009_001`
  sets `0x122`, all in group 12's records; group 9's `rank00_QuestClear` sets `0x1c9`. Group 9's `0x11b` is set only by
  `ARRIVE_GAISENSHA`, a shared function.
- **The commonest "from" flags are display flags.** `0x162` plus the group (`0x164` to `0x16d`; 12 to 14 use `0x16e`
  to `0x175`), `0x187` to `0x18e`, `0x193` and `0x1d2` to `0x1da` are set only by `FollowerChar_disp`, a function
  copied into many scripts that turns every one of them off, then reads each Follower's rank (`FollowerGetRank` 2 to
  14), the calendar day, a special day and story flags, and turns some back on (`common_yoru`/`common_hiru` set a few
  too). That a record whose "from" is a display flag is placed while that flag is on fits the reading, but the test is
  unread.
- **First meetings don't gate a record.** The two first-meeting talks, `f11_FirstTime_Talk` (sets `0x19d`) and
  `f13_FirstTime_Talk` (`0x1a7`), set no flag any record's "from" holds.
- **Unset:** `0x3fc`, `0x414` and `0x42c` (one record each in groups 12 to 14, each beside `0x1208`) are set by no
  constant-flag call; the 28,495 calls with a variable flag may set them. Group 15's three records have no "from".

So the data is consistent with "from" being flags the scripts turn on, but every Follower gate stays `guessed`.

### Followers by follower ID (2026-12-19, #2246)

Same build; data only, no new code read. The follower layout's group keys, 2 to 5 and 7 to 15 (group 1 empty), are
the follower IDs `src/Metaphor.Core/Menus/FollowerRanks.cs` gives the Followers list's name labels, 1 to 5 and 7 to
15, number for number. Group 11 is joined end to end: its records name NpcID 1922, whose CharaID 41 is
`CharaName_FO02_Cathelina` ([follower layout](field-follower-layout-names-kind-5-static.md#evidence)), which is
follower ID 11. The quest table's follower givers (`QuestID.bin` `+0x2`: 2, 5, 7, 9, 12, 14) fall in the same range.
That the group key is the follower ID for every group is `[NEEDS VERIFICATION]`; the mod's "where is" line
(#2246) relies on it and says "unconfirmed".

### Shopkeepers from the scripts (2026-12-20, #2169)

Same build. Replaces the `_SHOP_` name rule of 2026-12-19, which counted 13 rows on 6 fields and missed fields such as
`f_0002_002`.

- **A row's script and messages.** `fldNpcLayout::vf5` (`0x5a37f0`) formats the row's `+0xcc` string with `%s.cnut`
  and its `+0xec` string with `%s.msg` (the format strings at `0x17fc500` and `0x17fc508`, in `.udata`), so `+0xcc` names the
  person's script and `+0xec` their message file. `placements.json`'s `messages` is the `+0xec` one, the message file
  (named `script` until #2358; step 6 predates that), and `talkScript` (from #2339) is the `+0xcc` one. In the data, 1,320
  of the 1,325 rows with a `+0xcc` name have a `.cnut` of that name under `COMMON/field/source/script/npc/`, and 1,307
  of the 1,320 with a `+0xec` name have an `.msg`.
- **A row's talk functions.** The same loader walks 17 eight-byte strings from `+0x10c`, skipping `-`, `#` and `$`
  (`placements.json`'s `function` is the first). Which slot runs when isn't read, so a row counts every function it
  names.
- **The shop-opening script functions.** Of the registered script functions
  ([list](../raw-sources/squirrel-script-functions-all-2026-11-16.md)), two open a shop: `FclShopStart` (the shop
  screen, [screen routes audit](screen-routes-audit-static.md)) and `MsgRequestSelect_Shop`, the stalls' buy choice: in
  each of the 12 scripts that use it, a function that calls it also calls `GetMoney` and gives an item
  (`ItemGetWindowEventOpen`); read from the scripts' calls only, so that it shows a buy
  choice is `[NEEDS VERIFICATION]` by ear. The other `FclShop*` functions read or close an open shop, by their names; no other
  name suggests opening one.
- **The join.** A row is a shopkeeper (`"shop": true`) when one of its talk functions calls an opener, directly or
  through its script's own functions (`tools/Metaphor.StoryFlags/ShopScripts.cs`, calls read as in
  `ScriptCalls.cs`). 47 talk scripts under `script/npc/` open a shop; 32 are named by rows, giving 62 shopkeeper rows
  at 60 places on 42 fields. 11 of the old rule's 13 rows are among them; the other two name only talk functions
  that open nothing. The 15 scripts no row names can't be joined: per-area copies of the shared shop scripts (those
  fields' rows use the shared ones, so nothing is lost) and `npc_MERCHANT_DUBIOUS`, `_GENERAL` and `_WEAPON`, whose
  merchants, if they stand anywhere, the overview misses. A talk function that reaches an opener only through an
  unnamed closure would be missed too; none does in these 47.
  Six field-arrival scripts (`init/fini_0050_*`, in `post_fadein_init`) also call `FclShopStart`; field `f_0050_*`
  has no people rows, so that shop opens from no person.
- **Stairstone Market** (`f_0002_002`): one shopkeeper row, row 18, whose script `npc_MEAT` has `talk01` call
  `FclShopStart`; it stands in every time slot.

The area overview ties a loaded person to a shopkeeper row by place, the nearest person within 300 units, since a
loaded person isn't tied to their row; that the nearest is that row's person is `[NEEDS VERIFICATION]` by ear (#2169).

## Steps

.NET SDK 9.0.319, Python 3.12, Ghidra 12.2 shared project, 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install
(SHA-256 as in the header).

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk` with every path under
   `COMMON/field/source/layout/npc/`, `COMMON/scheduler/script/` and `COMMON/field/source/script/`, and
   `COMMON/init/data/FollowerLayout.bin`, `NpcID.bin` and `QuestNpcLayout.bin`, `--out extracted/people`, in batches.
2. A Python scan of the exe's `.ecode` for `imul` by `0x194` (`48 69 /r 94 01 00 00`): hits at `0x5a2a40` (in
   `0x5a29f0`) and `0x5a3a2b` (in `fldNpcLayout::vf5`), among others.
3. `pwsh scripts/dev/ghidra.ps1 batch` with `decompile 0x5a37f0`, `decompile 0x5a3450`, `callers 0x5a3450`,
   `vtable app::fld::fldNpcLayout`, `callers 0x72a8d0`, `decompile 0x599210`, `decompile 0x72ab70`,
   `decompile 0x598e60`, `decompile 0x55ce20`, `decompile 0x55d5e0`, `decompile 0x539820`, `callers 0x539640`,
   `decompile 0x525250`, `disasm 0x5a3450` (the pairs' addresses before each call), `disasm 0x594ae0`.
4. Python over the extracted people tables: how many rows set each pair and window (no row sets `+0x6` to `+0x10`).
5. `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --people extracted/people` from the repository root:
   `people rows 1663, 1649 placed; follower records 525, 525 placed`. `--calendar extracted/people` rewrote
   `data/calendar/` (format 2).
6. Python over `data/people/placements.json` (2026-12-19, #2169): the rows whose `name` or `script` holds `_SHOP_`,
   their fields and distinct positions.
7. Shopkeepers (2026-12-20, #2169): `pwsh scripts/dev/ghidra.ps1 decompile 0x5a37f0`, read where the row's `+0xcc`,
   `+0xec` and `+0x10c` strings go; the bytes at `0x17fc500` read from the exe's `.udata` section by RVA with Python;
   Python over the extracted people tables and the base.cpk listing (`.cnut` and `EN/message/field/*.msg` names);
   `grep -rlaw` for each `FclShop*` and `MsgRequestSelect_Shop` over the extracted scripts; then
   `dotnet run --project tools/Metaphor.StoryFlags -c Release -- --people extracted/people`: `people rows 1663, 1649
   placed; follower records 525, 525 placed; shop scripts 47, shopkeeper rows 62`.
8. Gates (2026-12-20, #2249): `pwsh scripts/dev/ghidra.ps1 batch` with `decompile 0x55ce20`, `callers 0x55ce20`,
   `decompile 0x55d5e0`, `decompile 0x55d300`, `decompile 0x55d2b0`, `decompile 0x5a3450`, `disasm 0x594ae0`,
   `callers 0x594ae0`, `decompile 0x594900`, `decompile 0x72ab70`, `callers 0x72ab70`, `decompile 0x72ac80`,
   `decompile 0x72ac40`, `callers 0x72ac80`, `decompile 0x90b050`, `decompile 0x5d4670`, `decompile 0x5d4840`,
   `decompile 0x6d26b0`, `decompile 0x692ad0`, `decompile 0x6955f0`; the sections from the exe's section table with
   Python. Python over the extracted `QuestNpcLayout.bin`: each row's `+0x0`, `+0xc`, pairs and slots.
   `dotnet run --project tools/Metaphor.StoryFlags -c Release -- extracted/people/COMMON --from 0x0 --to 0x3fff --out
   <scratch>`, then Python over its `story-graph.json` and `data/people/placements.json`: which functions set each
   group's "from" flags. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk
   npc/11_Cathelina FollowerChar_disp` for the display flags. Then `story-flags --people extracted/people` (19 rows'
   holiday moved to proven) and `field-geometry --quests base.cpk` (`57 quests, 10 bounties, 40 targets proven, 28 with
   a chapter`).
