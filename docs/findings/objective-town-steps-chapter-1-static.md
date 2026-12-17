# Chapter 1's town steps: the calendar decides where each row is played, and at night in the inns the front door is shut

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md),
  [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md) and
  [`objective-row-23-bounty-clerk-static.md`](objective-row-23-bounty-clerk-static.md)
- **Functions:** none

For #1407 and #2109. On rows 10, 15 and 24 the objective key (`O`) led to the inn's front door, which doesn't open then;
on row 28 it had no target. All four are now drafts in `data/objectives/waypoints.json`. Nobody has walked one in the
game: every one is `[NEEDS VERIFICATION]` by ear.

## Evidence

**Where the calendar puts the player** (`schedule_01_06`, its `Func_CallField_MapID(map, position)` calls and the
flags it sets just before):

| Row | Played at | What `O` gave (main `c25d95bd`) | Now |
|---|---|---|---|
| 3 | map 26; its door refuses until `0x1174` | the logged waypoint | unchanged (#1407) |
| 10 | night, map 20 position 6, the bedroom | wrong: the shut front door | Maria, in the bar |
| 12, 13 | never shown: `door_0153_004`'s `door_0004` sets `0x117a` to `0x117c` together | - | - |
| 15 | night, map 20 position 7, the bedroom | wrong: the shut front door | the bed |
| 16, 17 | by day, map 2 position 4 | a guess to a side event on map 1; nothing on maps 2 and 3 | [drafts to the dungeon](objective-draft-waypoints-chapter-1-static.md) (#2110) |
| 18 | never shown: the calendar sets `0x1184` and `0x1185` together | - | - |
| 19 | the free days, map 20 or the town | a guess toward map 2; nothing on map 2 | open, below |
| 20 | by day, map 2 position 4 | the nearer of two game markers | open, below |
| 21, 22 | never shown in a field: `Col_e05_002_001m` sets `0x1187` and hands over to the calendar | - | - |
| 23 | by day, map 26 position 2; its door refuses until `0x118a` | the clerk draft | unchanged |
| 24 | night, map 20 position 1, the bar | wrong: the shut front door | the bed |
| 25 | never shown in a field: the calendar sets `0x118c` before it loads one | - | - |
| 27 | maps 114 and 118, the runner | nothing | open, below |
| 28 | night, map 29 position 0 | nothing on maps 29 and 452 | the guest room's door, then its bed |

So row 23's clerk is the one on `f_0011_007`, and `0x118b` (row 25) is set by `day_24_asa` through
`ElectionRank_Set_flag(0x118b, …)`: two open questions of the notes above.

**The shut doors.** `door_0011_001`'s `INN01_KING02` doesn't change the map at time 5 (night) while `0x1174` is on and
`0x117d` off, `0x117d` on and `0x117e` off, or `0x118a` on and `0x118b` off. `door_0012_002`'s `INN01_CLIFF01` refuses
until `0x1194`, the flag after row 28's; `INN01_INN02` loads map 452 with no condition.

**Maria, row 10.** `FollowerLayout.bin` places `npc_maria` on map 20 with the talk `e04_004_001_CallEV` while flag
`0x17a` is set, which `KING02_INN01` sets on the way in. The talk plays a scene and calls `SeqCallCalendar()`.

**The beds, rows 15, 24 and 28.** Both inns' `Col_Bed` ask to sleep when counter 3 is not 0, or else when `0x1a39` is
on; otherwise they refuse with a message. No script sets `0x1a39` by a constant, so whether someone has to be talked to
first is `[NEEDS VERIFICATION]`. Map 452 has four `Col_Bed` volumes; the draft is the one with no done flag nearest the
door in (that any one will do is read from their shared function).

**The way through the inn.** The bar and the rooms aren't joined on the navmesh. Walk-in volumes move the player within
the map: `Col_BarToCorridor` to position 5 and `Col_CorridorToBar` to position 2, neither with a condition. So each draft
serves one room (`within`), and the beep leads on when the player is in another. The rooms' bounds are ours, drawn
between the arrivals and areas in `data/fields/maps/f_0011_001.json`: the bar is x up to 700, and east of x 1500 the
bedroom and the corridor part just past the bedroom door (z -566.7) on the player's way: z -600 going out (row 10), z -540
going in (rows 15 and 24). The corridor has no mesh, so `O` points in a straight line there. The points (1632, -735),
(1700, -632.8) and (1638.4, -500) are ours too: out through the door, along the corridor, and in through the door from
x 1590 on.

**Route check** (`--objective-routes`): 8 of the inn's 12 arrivals route to their room's target on row 10, 7 on rows
15 and 24; the corridor's have no mesh to route on. Map 452's bed routes from 4 of 4. Map 29's guest room door routes
from 1 of 4, not from position 0, where row 28 starts, so `O` points straight there.

## Open

- **Row 19**, "pass the time" until day 22: the bed in the inn or the activities in town all do it, so no one place is the
  objective.
- **Row 20**: map 2 has two game markers, and which is first is `[NEEDS VERIFICATION]`. `Col_e05_002_001m` on map 3
  (-27000, 24, 38938) ends the row.
- **Row 27**: maps 114 and 118 are the runner, where several activities pass the time.

## Steps

.NET SDK 9.0.319, 2026-12-16, `METAPHOR_GAME_EXE` set to the Steam install.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk --out <folder under extracted/> <paths>`
   for `COMMON/scheduler/script/schedule_01_06.cnut`, `COMMON/init/data/FollowerLayout.bin` and, under
   `COMMON/field/source/script/`, `door/door_0011_001`, `door/door_0012_002`, `collision/f_0011_001`,
   `collision/f_0012_001`, `collision/f_0001_003` and `npc/10_Maria_normal` (`.cnut`).
2. Read each named function's calls, constants and jumps from the compiled Squirrel file.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --objective-routes 8-28 f_0011_001 f_0012_001
   f_0012_002`, before and after. The volumes' and arrivals' positions are in `data/fields/maps/`.
