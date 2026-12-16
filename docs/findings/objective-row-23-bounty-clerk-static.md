# Objective row 23's bounty clerk stands in the barracks off the third district, 263 units past the walkable ground

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`, `tools/Metaphor.FieldWalk`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`bounty-counter-rows-and-tables-static.md`](bounty-counter-rows-and-tables-static.md#objective-row-23s-guidance),
  [`objective-draft-waypoints-chapter-1-static.md`](objective-draft-waypoints-chapter-1-static.md) and
  [`field-npc-talk-prompt-flag-static.md`](field-npc-talk-prompt-flag-static.md)
- **Functions:** none

For #1871. Row 23 ("Accept the kidnapper's bounty", `0x1189` to `0x118a`) ends with `npc_BARRACK.cnut:talk01`. Two NPC
tables name that script: `f_0002_001`'s and the barracks interior's, `f_0011_007` (map 26), entered by the door
`KING03_BARRACK01` on `f_0001_003`, the district that holds the row's only marker. `row-setters.json` names only
`f_0002_001`, because the story-events step keeps the first table it finds for a script. Which clerk the game uses at
row 23 is the barracks', as the calendar starts the row in there and its door refuses until `0x118a`
([town steps](objective-town-steps-chapter-1-static.md)). Both clerks stand behind a counter, 262 and
263 units past the walkable ground's end. The objective key now leads both ways, with draft waypoints.

## Evidence

- **Two clerks.** `layout/npc/f_0011_007.npctbl` holds a record `npc_0011_007_BARRACK_01`, script `npc_BARRACK`,
  function `talk01`. `layout/npc/f_0002_001.npctbl` holds `npc_0002_001_CLIFF_10_01`, script `npc_BARRACK`. The
  story-events step (`tools/Metaphor.StoryFlags/StoryEvents.cs`, `named[0]`) keeps one field per script, so the row's
  setter named `f_0002_001` only; since #1871's follow-up the step keeps every field (`EventPlace.Also`) and
  `row-setters.json` lists row 23's clerk at `f_0002_001`, `f_0011_007`, `f_0013_007` and `f_0015_007` (regenerated
  on game build 548ddc95 with the steps of `story-events-from-scripts-static.md`; no other chapter 1 row changed).
  The world model reads the f_0011_007 record's third name as its script
  (`data/fields/maps/f_0011_007.json`); no `npc_0011_007_BARRACK_01.cnut` exists in the archive.
- **No door joins the districts to `f_0002_001`.** In the world model only the test field `f_2000_002`, `f_0002_002`,
  `f_0002_003` and an inn lead to map 5. `f_0001_001`'s south gate (`testCol_Gate`) leads to map 389.
- **The game's marker leads away.** The row's kind-4 marker on `f_0001_003` converts to (−18505, 39878). The nearest
  walkable point to it from the district's first arrival is (−15760, 27, 39880), 2,745 units off and about 5,000 units
  from the barracks door at (−20200.7, 264, 37434.3).
- **The ground's end at each clerk.** These are the middles of the navmesh cells nearest each point, in the area of the
  map's first arrival (`AreaLabels.Nearest`). Each is reached by a route from every arrival listed, and each exit or
  door point by the count shown:

  | Field (map) | Point | Distance | Reached from |
  |---|---|---|---|
  | `f_0011_007` (26) | clerk (940.7, 0, 21.5): (677.3, 2.8, 27.5) | 263 | 10 of 10 arrivals |
  | `f_0002_001` (5) | clerk (−3024.6, 180, 7980.8): (−3018.3, 180.8, 7719.1) | 262 | 12 of 12 checked |
  | `f_0001_003` (3) | door `KING03_BARRACK01` (to map 26): (−20280, 267, 37340.4) | 123 | 53 of 56 |
  | `f_0001_001` (1) | exit `collision_001` (to map 3): (−135.5, 2, 14990) | in its box | 47 of 51 |
  | `f_0001_002` (2) | exit `collision_002` (to map 3): (−14093, −713, 21475.9) | in its box | 27 of 37 |

- **Talk reach.** The game's talk distance isn't pinned ([talk prompt note](field-npc-talk-prompt-flag-static.md)).
  Both counters put their clerk about 262 units past the ground, and the row can be finished, so the talk must reach at
  least that far across a counter `[NEEDS VERIFICATION]`. The virtual walk takes a person's reach as 300
  (`FakeFieldGame.TalkReach`); a door's stays 150.

**What ships** (`data/objectives/waypoints.json`, all drafts for row 23): the exits to `f_0001_003` on `f_0001_001` and
`f_0001_002`, the barracks door on `f_0001_003`, and the ground's end at each clerk. A new `markers` entry,
`"off": true`, leaves the game's marker on `f_0001_003` out at row 23, so the door draft guides. The barracks'
door-out draft now skips row 23.

**Route check, row 23** (Steps 2; routes from the field's arrivals):

| Field (map) | Before | After |
|---|---|---|
| `f_0001_001` (1) | no target, 0/51 | draft (exit), 47/51 |
| `f_0001_002` (2) | no target, 0/37 | draft (exit), 30/37 |
| `f_0001_003` (3) | marker (−18505, 39878), 55/56 | draft (door), 55/56 |
| `f_0011_007` (26) | the door-out draft, 10/10 | draft (clerk), 10/10 |
| `f_0002_001` (5) | exit fallback (1792, −3390), 33/34 | draft (clerk), 33/34 |

**Virtual walk** (`sweep`, follow-the-mod player): row 23 goes from "no walk" to reached on map 5, in 37.7 s with one
`O` press, and the sweep from 10 of 28 rows reached to 11 (11 of the 11 with a field walk); no other row changes
([coverage table](../contributors/reference/field-walk-coverage.md)). The walk covers `f_0002_001` only, the setter's
field; the route through `f_0011_007` is checked by the route check (Steps 2) and by ear.

## Verify by ear

Load a save at row 23 in the capital, with NVDA on.

1. On the first or second district, press `O` and follow it. It should lead to the way into the third district.
2. On the third district, press `O`. It should lead to the barracks door, not to the far side of the district. Go in.
3. Inside the barracks, press `O`. It should lead to the counter. When it says it has arrived, the clerk should be in
   talk reach (the people callout names him, or the talk prompt shows). Press confirm: the bounty should open, and
   the row should end (the `L` line's `row` moves on).
4. If the clerk is out of reach, step toward the counter until he is, and press `F9` there. If the bounty is somewhere
   else, press `F9` at that clerk instead. Either way, drop that field's `"draft": true` once it walks right.

## Steps

.NET SDK 9.0.319, 2026-12-10, `METAPHOR_GAME_EXE` set to the Steam install.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/field/source/layout/npc/f_0002_001.npctbl COMMON/field/source/layout/npc/f_0011_007.npctbl --out
   extracted/1871`. Read the names round `npc_BARRACK` in each file as ASCII.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk --objective-routes 23-23 f_0001_001
   f_0001_002 f_0001_003 f_0011_007 f_0002_001`, before and after.
3. The ground's ends: for each point, `RealWalks.StartOn`, then `AreaLabels.For(graph).Nearest` from that arrival's
   cell (`RealWalks.GroundsEnd`); the exits' and the door's points are `RealWalks.Approach`. Reachability is
   `RealWalks.Reaches` from each arrival. This was done in a throwaway test, not kept.
4. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events <story-events.json> --out
   docs/contributors/reference/field-walk-coverage.md`, with the story events from
   [story events, step 2](story-events-from-scripts-static.md).
