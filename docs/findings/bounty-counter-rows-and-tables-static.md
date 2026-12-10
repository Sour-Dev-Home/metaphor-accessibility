# The bounty counter lists rows of `BountyCounter.bin`, each a quest whose reward is in `QuestID.bin`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** [`metaphor-010-templates-shop-follower-quest-2026-11-19.md`](../raw-sources/metaphor-010-templates-shop-follower-quest-2026-11-19.md)
  (the `QuestBountyReward` field's name), [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
  (the `BountyUI_*` script functions); otherwise none, see Steps
- **Functions:**
  - BountyCounterChoice::vf14 | 0xe605a0 | .ecode | Menus | known only | fills the counter's page by calling 0xe5ecd0 | finding
  - BountyCounterPageRows | 0xe5ecd0 | .ecode | Menus | known only | builds one quest widget per row of the shown page, handing it the row's quest number and `FUNC` name | finding
  - BountyCounterRowListed | 0xe5e990 | .ecode | Menus | known only | whether a row's `BountyCounter.bin` record has no flag (0xffff) or its flag passes 0x3b0ab0 | finding
  - BountyCounterChoice::vf16 | 0xe603c0 | .ecode | Menus | known only | sizes the cursor to the page's rows: five a page, from the page at +0x6a0 and the row count | finding
  - BountyCounterTable | 0x898dd0 | .ecode | Menus | known only | returns the loaded `BountyCounter.bin`, read in 0x40-byte records | finding

The bounty counter's screen, `BountyCounterChoice` (vtable `0x21fd150`), shows five rows a page from an array at
`+0x6b0`, each row a `BountyCounter.bin` record number. A record names a quest by number, and that quest's
`QuestName_<number>` label and its reward in `QuestID.bin` (`u32` at `+0x20`) are data the mod can say. Its state (new,
accepted, cleared), and where the rows' text is fetched, are `[NEEDS VERIFICATION]`: no session has opened the counter.

## Evidence

- **The choice's fields.** In `0xe5ecd0` and `vf16` the page is the `int` at `this+0x6a0`, the first row
  `page × 5`, and `this+0x6b0` points at an array whose count is at `+0x8` and whose elements, read through its vtable's
  `+0x8` and `+0x10` getters, are 4-byte record numbers. `vf16` gives the cursor `min(count − page × 5, 5)` rows. The
  constructor (`vf2`, `0xe5e360`) allocates the array as `fw::ArrayBase<datBountyID>`. Dev mode logs `+0x698` to
  `+0x6c0` with each cursor input (`OwnerStates.BountyCounter`), to check this in the first session.
- **A row is a quest.** `0xe5ecd0` reads the record's `u16` at `+0x0` and hands it to the row widget as a
  `datQuestID` under the name `QuestID`, and the 16-byte name at `+0x10` under `FUNC`.
- **`BountyCounter.bin`** (`COMMON/init/data/`, 1808 bytes): `BOUNTYC`, a `u32` count of 28 at `+0x8`, then 0x40-byte
  records from `+0x10`: quest number (`u16`), story flag (`u16`), two `u32` (`+0x4`, values 0 to 4; `+0x8`, 1 to 10,
  each once), the name `barrack_NN` twice (`+0x10`, `+0x20`), and at `+0x30` the MD5 of a `BountyName.msg` label.
  Records 1 to 10 are filled, the rest `0xffff`. The MD5s match all ten `BountyName_Q<quest>_001` labels, the quest in
  each label the record's own. Record 2 is quest 12 with flag `0x1189`, the flag that starts objective row 23
  (`data/objectives/row-setters.json`); `QuestName_012`'s text in `Quest_1.msg` (read locally, not quoted) is the
  bounty row 23 names. Which `u32` orders the rows, and what the other one means, are `[NEEDS VERIFICATION]`.
- **`QuestID.bin`** (`COMMON/init/data/`, 30256 bytes): `QUEST`, a count of 135 at `+0x8`, 0xE0-byte records from
  `+0x10`, record *n* carrying *n* at `+0x1a` and a `u32` at `+0x20` that is non-zero for 41 quests. All ten bounty
  quests pay one there, from 10000 to 115000; three records that pay nothing carry another quest's number. That `+0x20`
  is the template's `QuestBountyReward` and the money the counter draws is `[NEEDS VERIFICATION]` by ear.
- **`BountyName.msg`** has no serial range on disk: its entry in the exe's message-file table (index 68, `0x27b4408`)
  holds its path and nothing else, and no range test in the series at `0x9f4a70`–`0x9f4d10` counts its 11 messages, so
  the game numbers it at run time `[NEEDS VERIFICATION]`. So the mod names a row by the quest file's name, as the quest
  list does ([quest serials note](quest-message-serials-static.md)), and that the counter fetches it by serial is
  `[NEEDS VERIFICATION]`. `0xe5ecd0` and the row layout call no `GetMessageBySerial` directly.
- **State.** The barracks clerk's script, `npc_BARRACK.cnut`, calls both `BountyUI_Open_Accept` and
  `BountyUI_Open_Clear`; the counter's layout has a `page_clear_bounty` animation. Which mode a row's state follows, and
  whether the screen keeps it as data, are `[NEEDS VERIFICATION]`.

### Objective row 23's guidance

Row 23 ("Accept the kidnapper's bounty", starts `0x1189`) ends with `0x118a`, set by talking to the clerk
`npc_0002_001_CLIFF_10_01` (`npc_BARRACK.cnut:talk01`) on `f_0002_001`, map 5, the barracks (`row-setters.json`). Its
only kind-4 marker is on `f_0001_003` at `(731, 639)`, a building icon 2,745 units off the walkable mesh
([icon points](objective-map-icon-points-static.md), [map to world](minimap-data-converts-map-points-to-world.md)).
`f_0002_001` has no point for the row, so inside the barracks the objective key has no marker, and the walk sweep finds
the clerk's ground ends 260 units from the first arrival
([walk coverage](../contributors/reference/field-walk-coverage.md), its row 23). The clerk stands at
`(−3024.6, 180, 7980.8)`, beside the talk volume `collision_007` (`Col_talk`, `(−3098.1, 178.8, 7799.0)`)
(`data/fields/maps/f_0002_001.json`). Needed: a captured waypoint on `f_0002_001` for row 23 at the clerk
(`data/objectives/waypoints.json`, [fit the objective markers](../contributors/how-to/fit-objective-markers.md)), and a
check of the route the sweep can't walk `[NEEDS VERIFICATION]`. Drafted in
[row 23's clerk](objective-row-23-bounty-clerk-static.md), which finds a second clerk on the same script in the
barracks interior, `f_0011_007`.

## Steps

On the build above, 2026-12-10, this repository at the commit that adds this note:

1. `pwsh scripts/dev/ghidra.ps1 vtable 0x21fd150`, then `decompile` each of `0xe605a0`, `0xe5ecd0`, `0xe5e990`,
   `0xe603c0` and `0xe5e360` (Ghidra 12.2, the shared project).
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk COMMON/init/data/BountyCounter.bin
   COMMON/init/data/QuestID.bin COMMON/field/source/script/npc/npc_BARRACK.cnut --out extracted/bounty`; read the
   records as above, and MD5 each `@` label of the extracted `BountyName.msg`.
3. `dotnet run --project tools/Metaphor.SignatureCheck -- --bytes <exe> 0x27b4408 0x30`, and `0x9f4a70 0x2a0` for the
   range tests (`lea eax,[rcx-first]; cmp eax,count-1`).
