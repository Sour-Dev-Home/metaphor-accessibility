# A new quest's start screen is known by a quest description fetched with flags 8, then its kind with flags 8

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (its message log)
- **Sources:** none, see Steps; builds on
  [`quest-message-serials-static.md`](quest-message-serials-static.md) and
  [`calendar-screen-and-quest-list-rows.md`](calendar-screen-and-quest-list-rows.md)
- **Functions:** none

For #1766. The quest start screen raises no cursor input, screen event or other logged
signal; it opens with one batch of `GetMessageBySerial` fetches. Its quest description is fetched with `flags=8`, which
no other logged screen uses for a `QuestInfo_` line, and its kind label follows within 1 ms, also with `flags=8`.

## Evidence

Session 2026-12-08 run 2 (Debug, mod `b8daf254`), F8 mark 11 at 3139467 ms. The batch, labels, serials and flags only
(the texts are game text, not quoted):

| ms | serial | flags | label | what it is on screen |
|---|---|---|---|---|
| 3134288 | 1867 | 6 | `System_Quest_list_09` | the deadline heading |
| 3134288 | 1871, 1872 | 7 | `System_Quest_list_13`, `_14` | the days-left heading and an empty label |
| 3134288 | 1577 | 9 | `System_BARRACK_01` | the accept button `[NEEDS VERIFICATION]` |
| 3134373 | 1613 | 9 | `System_QUEST_18` | the deadline when none is known ("Deadline unknown" in the issue) |
| 3134373 | 9557 | 10 | `QuestName_048` | the quest's name |
| 3134373 | 9816 | 8 | `QuestInfo_048_000` | the description |
| 3134374 | 1607 | 8 | `System_QUEST_12` | the kind ("Operation" in the issue) |
| 3134374 | 1617 | 9 | `System_QUEST_22` | the start button `[NEEDS VERIFICATION]` |

No `cursor` or `ui-anim` line falls between 3120000 and 3140000 ms; the report log has no screen line there either.
`System_QUEST_18` is position 471 of `System_Message.msg` (1613 - 1142, the file's first serial in `MessageSerials`).

The other screens that fetch these files, from every message log of the same build in the session folders (a scan of
each `resolve` line with a `QuestName_`, `QuestInfo_`, `System_QUEST_12/18/22` or `System_BARRACK_01` label):

- An opened quest (`CampQuestDetailChoice`): name with `flags=10`, description with `flags=7`, kind
  (`System_QUEST_12` or `_20`) with `flags=8`, then its cursor; sessions 2026-11-22 22.50 (2331657 ms), 2026-11-23
  19.22 (2290708, 2298253 ms) and 2026-11-30b (4642955 ms).
- The quest list (`CampQuestChoice`): names and `System_QUEST_12` with `flags=9`.
- The travel map: one `QuestName_` with `flags=8` (2026-12-06, 311016 ms), no `QuestInfo_`.

`QuestInfo_` with `flags=8` appears only in the start screen's batch, once, so one sighting backs it
`[NEEDS VERIFICATION]` on a second start screen.

Not found: the rank, shown as seven diamonds, is fetched as no message in the window, so where it comes from is
`[NEEDS VERIFICATION]`. A known deadline was never shown; the days-left heading's number is fetched as no message either
`[NEEDS VERIFICATION]`. Whether a quest of another kind fetches the same batch is `[NEEDS VERIFICATION]`.

## Steps

1. With a Debug build of the mod, play to a quest start screen; the mod writes `message-log.txt` and `report-log.txt`.
2. `awk '$1>=3120000 && $1<=3140000' message-log.txt | grep -v " request \| register "`: the batch above, and no cursor
   or screen line.
3. For each session folder: `grep -a " resolve " message-log.txt | grep -a "label=QuestInfo\|label=QuestName\|label=System_QUEST_12"`,
   then `awk` the `flags=` and `label=` fields and count them; read 300 ms around each `flags=8` and `flags=7` hit.
