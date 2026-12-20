# A quest is a `QuestID.bin` row (giver, type, deadline, destination, targets, needed item, rewards); bounties are type 4 and listed by `BountyCounter.bin`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable (the shared Ghidra 12.2 project)
- **Sources:** [`metaphor-010-templates-shop-follower-quest-2026-11-19.md`](../raw-sources/metaphor-010-templates-shop-follower-quest-2026-11-19.md)
  (the `QuestID.bt` and `Reward.bt` field names); builds on
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md) (the state record, days left),
  [`bounty-counter-rows-and-tables-static.md`](bounty-counter-rows-and-tables-static.md),
  [`quest-npcs-from-quest-npc-layout-static.md`](quest-npcs-from-quest-npc-layout-static.md),
  [`field-quest-npc-layout-names-kind-1-static.md`](field-quest-npc-layout-names-kind-1-static.md),
  [`travel-network-static.md`](travel-network-static.md),
  [`field-enemies-static.md`](field-enemies-static.md) and
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md)
- **Functions:**
  - QuestTableRow | 0x3ca570 | .ecode | Field | known only | Returns quest id's `QuestID.bin` row, `0x10 + id × 0xe0` into the loaded table. | finding; docs/findings/calendar-date-time-and-quests-static.md
  - QuestObjectiveKind | 0x3c9a80 | .ecode | Field | known only | Picks what a quest asks from its type (`+0x6`), its count (`+0x1e`) and its needed item (`+0x38`). | finding
  - QuestDestinationMap | 0x3c9c90 | .ecode | Field | known only | Returns the row's `u16 +0x14`, `0xffff` when it is 0. | finding
  - QuestDestinationOpen | 0x3caf30 | .ecode | Field | known only | Whether a quest with a `+0x14` map has bit 3 of its state record's flags set; reached from script-function code at `0x90dc30`. | finding
  - QuestTargetCount | 0x3ca690 | .ecode | Field | known only | Finds an id among the row's two `u16` at `+0x30` and returns its count from `+0x34`. | finding
  - QuestNeededItem | 0x3ca3e0 | .ecode | Field | known only | Returns the row's needed item (`+0x38`) and count (`+0x3c`). | finding
  - QuestGrantRewards | 0x3cce80 | .ecode | Field | known only | Adds the two reward items (`+0x40`, counts in the low bytes at `+0x44`) and the money (`+0x20`, or `+0x24`). | finding

For #2194 (oracle plan #1869). Every quest the game defines is a row of `COMMON/init/data/QuestID.bin` that carries its
own number: 57 of the 135 rows. The row names the giver (an `NpcID.bin` index, or a follower), the type, a deadline,
the destination map, up to two targets with counts, a needed item, the money, two reward items and a royal virtue.
Bounties are the 10 rows of type 4, the same 10 quests `BountyCounter.bin` lists, each behind a chapter's starting flag.
`field-geometry --quests` joins the rows with the quest people, the fields' scripts, the travel network and the world
model into `data/quests/quests.json`: 40 targets proven by a field's own script or a quest person there, 17 guessed
from the destination map alone. "Chapter" is our word for a main mission (ADR 0016). Nothing here has been heard in the
game.

## Evidence

### The quest row (`QuestID.bin`)

`QUEST`, a `u32` count of 135 at `+0x8`, `0xe0`-byte rows from `+0x10`; `0x3ca570` returns `0x10 + id × 0xe0`. A row
whose `u16 +0x1a` is its own index is a quest (57, quest 0 left out); 74 are empty and 3 (indexes 93, 94 and 110) carry
another quest's number. Offsets, by the code that reads them:

| Offset | What | Read by |
|---|---|---|
| `+0x0` `u16` | giver's `NpcID.bin` index | data: in 28 of the 29 quests with this set and a `QuestNpcLayout.bin` group, a row has this NpcID (`+0x2` of the row); not quest 32 `[NEEDS VERIFICATION]` |
| `+0x2` `u16` | giver follower, when `+0x0` is `0xffff` | data only: 7 quests (8, 18, 19, 27, 88, 89, 113) `[NEEDS VERIFICATION]` |
| `+0x6` `u16` | type, 0 to 6 | `0x3c9a80` switches on it; `0x3cce80` treats 4 apart (bounties) |
| `+0xa` `u16` | day limit | `0x3ca2d0` ([calendar note](calendar-date-time-and-quests-static.md#3-quests)); `0xffff` in every row |
| `+0xc`, `+0xe` `u16` | deadline month and day | `0x3ca2d0`, `0x3ca100`; set in 17 quests |
| `+0x14` `u16` | destination map (`MapData.bin` row) | `0x3c9c90`; `0x3caf30` tests it before the destination-open bit |
| `+0x1e` `u16` | a count for type 2 | `0x3c9a80` |
| `+0x20` `u32` | money (the template's `QuestBountyReward`); `+0x24` when the state's flag `0x10` is on, which the data file leaves out | `0x3cce80` |
| `+0x30`, `+0x32` `u16` | targets; counts at `+0x34`, `+0x36` | `0x3ca690`, `0x3ca780`; the state record keeps a `u32` per target from `+0xc` (`0x3ca700`) |
| `+0x38` `u16` | needed item; count at `+0x3c` | `0x3ca3e0`, `0x3c9a80` |
| `+0x40`, `+0x42` `u16` | reward items; counts in the low byte of `+0x44`, `+0x46` | `0x3cce80` adds each to the bag |
| `+0x48`, `+0x4c` `u16` | royal virtue and points | the 010 template only `[NEEDS VERIFICATION]` |

Item ids are the template's 12-bit id and 4-bit kind (`0x5029` is kind 5, id `0x29`). The needed items are those the
scripts check with `GetBagItem` near the quest (quest 6 `0x500a` in `entry_0153_003`, 70 `0x5008` in
`fini_0050_008`, 120 `0x5029` in `entry_0153_003:DNG_G_ReturnGAISENSHYA`), so `+0x38` is what the player brings, not a reward.
`0x3c9a80` gives what a quest asks: type 0 the targets; 1 the item; 2 a count when `+0x1e` is set, else the item, else
nothing; 3 and 4 the item if set, else the targets; 6 likewise; any other type its own case. The data file names
these `defeat`, `item`, `count`, `none` and `other`, and says `none` for a defeat with no target in the row (11
quests, bounty 12 among them: what those ask is in their scripts) `[NEEDS VERIFICATION]`. That the targets are `EnemyID` rows is read from the data only:
9 of the 10 bounties' targets are each in one or two `Encount.TBL` rows (`0x149` in 511); bounty 12's row has no
target `[NEEDS VERIFICATION]`. Where those
encounters stand is open: the enemy placement table puts 8 bounty bosses' encounters on `f_0179_012` and only quest
112's on one of its own quest fields (`f_0172_002`), so the data file lists each target's encounters, not spawns.

### The giver, and when a quest opens

- **Bounties.** `BountyCounter.bin`'s 10 filled rows hold quests 10, 12, 16, 21, 63, 14, 134, 112, 46 and 80, every
  type-4 quest and nothing else. Each row's flag, which `0xe5e990` tests before listing it
  ([bounty note](bounty-counter-rows-and-tables-static.md)), is an objective row's starting flag
  (`data/objectives/row-setters.json`): `0x1185` and `0x1189` (chapter 3), `0x1199` (4), `0x11a5` (5), `0x11b4` (7),
  `0x11c7` (8), `0x11e3` (9) and `0x11fd` three times (10). The giver is the counter, the `npc_BARRACK` clerks on
  `f_0002_001` and `f_0011_007` ([row 23's clerk](objective-row-23-bounty-clerk-static.md)); the bounty rows' `+0x0`
  is NpcID 344 for 9 of them and 2349 for quest 12.
- **Quests.** The quest's `QuestNpcLayout.bin` group (key = quest number) holds its people. The giver is the row whose
  NpcID is the quest's `+0x0`; the world model places that row's name on that row's map in 28 quests. The `u16` flags at
  `+0x1c` and `+0x1e` are when the person appears and when they leave, and ten pairs from `+0x20` hide them while the
  first flag is on and the second off, as `0x55ce20` tests them ([quest
  givers](people-placements-static.md#quest-givers), 2026-12-20, #2249): `+0x1c` is an objective row's starting flag in
  10 quests (`0x1199` quest 17, `0x11a9` 67, `0x11b5` 66, `0x11c7` 41 and 92, `0x11e3` 114, `0x11fd` 35, 98, 111 and
  120), `+0x1e` is `0x1205` in 24 rows, and quest 3's leave flag `0x1d9d` is set by its own talk
  (`npc_QUEST_003_001:talk01`). The data file takes a quest's chapter from the counter flag, else the appear flag, else
  the first hiding pair's first flag, when that flag starts an objective row: 28 of 57 quests get one, 29 have none.
  Each row's calendar gates, the `u32` at `+0xc` ([bit layout](people-placements-static.md#quest-givers), proven code),
  are in each person's `slots`, `weekdays` and `weather`. Of the 35 `giver.people` rows, 30 allow every slot, weekday
  and weather group; two (the `npc_QUEST_Arena` rows of quests 66 and 132) leave out the fourth weather group (weather 3
  to 7 or 9); three (quests 4, 35 and 131) have no bit set. `0x55ce20` never places them: the giver rows' `+0x0` isn't
  2, so the test fails first; the people table has rows of the same name for the givers of quests 4 and 131 ([quest
  givers](people-placements-static.md#quest-givers), #2249); each person's `spawns` says so. That bit 3 is the first
  weekday (Flames), as for `+0x80`, is read from the list's order only `[NEEDS VERIFICATION]`. Of the 7 `target.people`
  rows, 3 have no bit set (quests 27 and 32), 2 allow day slots only (quest 27) and 2 allow everything.
- **Completion** is the quest's own state record (state 4, [calendar note](calendar-date-time-and-quests-static.md#3-quests)),
  not a story flag. The givers' scripts set it through helpers with a variable id (`ACCEPT_QUEST`, `Quest_Clear`), so
  only constant-id sites are listed.

### The target

- **Destination.** `+0x14` names a `MapData.bin` row, and in 50 quests that map is a travel destination's
  (`data/travel`): quest 14's map 314 is `f_0184_001`, Grand Trad region row 8 (`Grand_GoTo_D3`).
- **Field scripts.** 176 calls with a constant quest number sit in scripts named for a field (`init/fini_`, `door_`,
  `entry_`, `gather_`, `gimmick_`, `collision/f_`), after dropping helpers copied with the same calls into 3 or more
  scripts (`quest_clear_0730`, `common_D6_clear_yugata`). Quest 14's are `fini_0184_002:post_fadein_init` and
  `door_0184_002:door_0003`, so its target is on `f_0184_002`, the floor behind the destination; 68 sites are a door, a
  gathering point or a gimmick the world model places. The travel map's destination scripts (`fini_0030_001`,
  `Grand_GoTo_D3_Inner`) read the quest too, and their destination is the row's map in 14 quests.
- **Proven or guessed.** A target is proven when a field script (not the travel map's) reads the quest, a quest person
  stands on a field the found giver doesn't (quest 41's `npc_QUEST_041_001` row on `f_0178_011`), or the travel
  script that reads it leads to the destination: 40 quests. The other 17 have only the destination map. `target.field`
  stays the destination map's field; the proven places are the sites' and people's own fields, which often differ
  (quest 14's `f_0184_002`, quest 66's `f_0013_010`).

| Chapter | Quests (proven, guessed) | Bounties (proven, guessed) |
|---|---|---|
| 2 | 2, 2 | 0, 0 |
| 3 | 0, 0 | 1, 1 |
| 4 | 1, 0 | 1, 0 |
| 5 | 0, 0 | 1, 0 |
| 6 | 3, 1 | 0, 0 |
| 7 | 1, 1 | 1, 0 |
| 8 | 1, 1 | 1, 0 |
| 9 | 1, 0 | 1, 0 |
| 10 | 3, 1 | 3, 0 |
| none | 19, 10 | 0, 0 |

## Steps

.NET SDK 9.0 and Ghidra 12.2 (JDK 25), 2026-12-19, `METAPHOR_GAME_EXE` set to the Steam install's exe; this
repository at the commit that adds this note. In Git Bash from the repository root:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --quests base.cpk` prints `57 quests, 10 bounties,
   40 targets proven, 28 with a chapter` and writes `data/quests/quests.json`; `--check` compares it.
2. For reading by hand: `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/init/data/QuestID.bin COMMON/init/data/BountyCounter.bin COMMON/init/data/QuestNpcLayout.bin
   COMMON/init/data/MapData.bin --out extracted/2194`, then the rows with a few lines of Python 3.12 (outside the
   repository) at the offsets above.
3. A `pwsh scripts/dev/ghidra.ps1 batch` file of `callers 0x3ca570`, then `decompile` of each caller in
   `0x3c9a60`–`0x3cb4a0` and `0x3cc9e0`–`0x3cce80`, and `callers 0x3c9c90`, `callers 0x3caf30`.
4. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <exe> 0x3ca570 16` (and `0x3cce80`,
   `0x3c9a80`): each in `.ecode`.
5. Delete `extracted/2194`; nothing from it is committed.
