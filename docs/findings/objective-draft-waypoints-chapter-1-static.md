# The game's own scripts and layouts give a draft target on 14 of the 19 gap fields with none, leaving 5 lines of 28 without one

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`objective-route-check-chapter-1-static.md`](objective-route-check-chapter-1-static.md#the-gap-lists-fields-at-every-row-1097),
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md),
  [`field-door-positions-static.md`](field-door-positions-static.md) and
  [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md)
- **Functions:** none

For #1097. The route check's gap list ([its #1097 section](objective-route-check-chapter-1-static.md#the-gap-lists-fields-at-every-row-1097))
had 22 of 28 lines with no target for `O`. Five sources the mod doesn't read yet give a target on most of them. Each
is shipped as a draft waypoint in `data/objectives/waypoints.json` (`"draft": true`, with `lastRow` for a run of rows),
for the maintainer to walk instead of placing each by hand. A draft sounds the same as any waypoint. A hand-placed
waypoint on the same field and row replaces it (even while that waypoint's dungeon-flag gate is shut), and the game's
own marker for the row wins over it, nearer or not. The travel map and the look-ahead ignore drafts.

## Evidence

**Route check, rows 1 to 30 on the 20 gap fields** (`--objective-routes 1-30 <fields>`, Steps):

| | Lines | No target | Draft waypoint |
|---|---|---|---|
| Before (main `7630c7d0`) | 28 | 22 | 0 |
| After | 28 | 5 | 17, every one routed from at least one arrival |

The main check (`--objective-routes 1-7`) goes from 4 lines with no target to 3: row 4's Mountain Forest Camp line now
has the campfire draft (routed 1/1). Drafts don't add fields to a row there: a draft says how to leave a field, not
that the story goes through it.

**The drafts**, each one entry for rows 1 to 30 (the camp's row 5 and the barracks' row 3 go to their hand-placed
waypoints), except Nord Forest Trail's, which leaves out rows 5 to 7 where the story guess and a hand-placed waypoint
answer:

| Field (map) | Draft at (x, y, z) | Source | What it is | Confidence | Routed |
|---|---|---|---|---|---|
| `f_0150_006` (374) Mountain Forest Camp | (-7.5, -80, -1000.6) | 1 | `CampFire` volume; its function asks, then calls `SeqCallCalendar()` (rest). Interact here | high: the hand-placed row 5 waypoint is 97 units away | 1/1 |
| `f_0151_009` (147), the mine's camp | (-6266, -293, 342) | 1 | `GoingtoBed` volume; a yes/no prompt, then `BitOn(7176)`, `BitOn(7177)`, `SeqCallCalendar()`. Interact here | medium | 7/7 |
| `f_0195_001` (389) Tradia Desert Entrance | (0, 0, -1700) | 1 | `w_2` volume, south end; plays `q11_001_001`, then `DNG_G_callfield(390,0)` | medium: gated by `Quest_GetStatus(10)`; `w_1` (north) has no function | 3/3 |
| `f_0151_001` (139) Nord Forest Trail, rows 1-4 and 8-30 | (-27386.7, 0, -8.6) | 1 | `c007` volume (`e_2`), `DNG_G_callfield(140,0)`; the story guess's own target at rows 5-6 | low: its done flag `0x2a01` shuts the trigger after the first pass, so on a later visit this is only the trail's far end, and what leads on from there is unknown | 1/1 |
| `f_0151_011` (149) Southern Entrance | (-14597, -817, -1166) | 1, by analogy | `w_2` volume. The field has no script; on `f_0151_003` to `_007` every `w_2` loads the next map | low | 3/3 |
| `f_0016_001` (58) Novelist's Study | (-656.2, 0, 213.2) | 3 | door `backToField`, whose script loads map 142 (`f_0151_004`) at position 2 | medium | 11/11 |
| `f_0011_001` (20) Hushed Honeybee Inn | (0.8, 0, 681.1) | 3, 2 | door `INN01_KING02`, to map 2 position 4; the door in from map 2 lands at position 1, (0, 0, 393) | low: the inn's other door, `INN01_Goto_Bedroom` at (1638.4, 43, -566.7), may be the target on resting rows: so it is on rows 10, 15 and 24, see [the town steps](objective-town-steps-chapter-1-static.md) | 6/12 |
| `f_0011_002` (21) Naŭ Filono Tavern | (0, 0, -774) | 3, 2 | door `INN02_KING01`, to map 1 position 6; arrival 1, (16, 0, -586) | medium | 4/4 |
| `f_0011_004` (23) armour shop | (293.3, 0, 74) | 3, 2 | door `ARMOR01_KING02`, to map 2 position 9; arrival 1, (92, 0, 68) | medium | 2/2 |
| `f_0011_005` (24) general store | (-230, 0, 200) | 3, 2 | 76 units in from door `GENERAL01_KING02` at (-306, 0, 194.6), toward arrival 1 (-125, 0, 211): the door itself routed from 0 of 2 | medium | 2/2 |
| `f_0011_006` (25) magic shop | (207, 0, 101) | 3, 2 | door `MAGIC01_KING02`, to map 2 position 8; arrival 1, (18, -2, 80) | medium | 2/2 |
| `f_0011_007` (26) barracks | (0, 0, -1608) | 3, 2 | door `BARRACK01_KING03`, to map 3 position 4; arrival 1, (0, 0, -990) | medium | 10/10 |
| `f_0011_008` (27) church | (0, 0, -898) | 3, 2 | door `CHURCH01_KING01`, to map 1 position 5; arrival 0, (0, 0, -263) | medium | 2/2 |
| `f_0011_010` (28) Lycaon Magic Association | (483.3, 0, 335.4) | 3, 2 | door `MADOUKI01_KING01`, to map 1 position 7; arrival 0, (367, 0, 227) | medium | 2/2 |

That is 1 high, 10 medium and 3 low, on 14 fields in 15 entries (Nord Forest Trail has two runs).

**The sources.**

1. **Field scripts.** Besides `Func_CallField_MapID(map, position)`, the only map call the mod and the geometry tool
   read, the scripts load maps with `DNG_G_callfield(map, position)` and its `_areachange`, `_runfront` and
   `_eventend` forms (dungeons: `f_0151_001`'s `c007`, `f_0195_001`'s `w_2`, the mine's `w_2`s, the fort's
   `door_0013` to the camp, map 374), and `DOOR_MAP_CHANGE(_, _, 1, map, position)` (doors). Rest is a call, not a
   place: `SeqCallCalendar()` in `CampFire` and `GoingtoBed`. The volumes' positions are the geometry tool's, from
   each field's `.hittbl` and `.hit`.
2. **Reverse links.** Outside a field's own `init` (which reloads it), only the fort's `door_0013` (to the camp, 374,
   position 0), `fini_0190_001` (also to 374) and `f_0151_003`'s `w_2` (to the study, 58, position 2) name a gap map
   as a constant; maps 147 to 150 and 389 are reached by the travel map or a variable. For the shops, the district doors (`door_0001_001` to `_003`) name the arrival point
   inside: position 1 for maps 21 to 26, 0 for 27 and 28, each 150 to 650 units from the door out. The door names'
   suffixes name the district they lead to: every `*_KING01` door loads map 1, `*_KING02` map 2, `*_KING03` map 3
   (the 12-03 note had this `[NEEDS VERIFICATION]`).
3. **Placed objects.** The shops' doors had no position because their `.layout` files start with the bytes
   `00 15 86 78`, not `HnXx`, and `LayoutScene.Parse` refuses them. Read past that check, the rest of each file parses
   as the `HnXx` layout does, and each door's id is held by exactly one entry (`DoorPlaces`'s join). The positions are
   that entry's. The layouts of `f_0011_002`, `_003`, `_004`, `_006`, `_007`, `_008`, `_010`, `f_0016_001` and
   `f_0151_009` start this way, as do their lighting prefabs. The inn's and `f_0011_005`'s were already read.
4. **Map icon points** (`exist_mipoint.dat`, #1811): nothing. 19 gap fields have no point file, and `f_0151_009`'s two
   kind-3 points have no minimap frame to convert them with.
5. **Navmesh shape:** not used. On the fields still empty there's nothing it could choose between (below).

**Interact, not walk** (the coordinator's question). Of the main check's 4 lines with no target, 2 are rows that
advance by an action, not a volume: row 4 on the camp is the campfire (`CampFire` calls `SeqCallCalendar()`), and
row 7 on the rest area is its menu. The rest area (`f_3020_001`) has no volume, door or layout file: its
`post_fadein_init` calls `DNG_G_Saferoom(144, 5, …)`, which opens `SafeRoomMenuUI_Open` on arrival, and the way out
is that menu's last row, back to the map it came from; the mine's hides the row that opens the map
([rest area menu note](rest-area-menu-is-a-masked-talk-choice-static.md)). Row 7's
objective text, "Rest up for tomorrow" ([icon points note](objective-map-icon-points-static.md)), names the action.
That the calendar call is what moves the row on is `[NEEDS VERIFICATION]`: a `SeqCallCalendar()` call names no flag.

**Still empty:**

- `f_0150_005` Watchtower Roof and `f_0001_004` Castle Gates: no arrival point, so nothing can stand on them; the
  gates have no navmesh either. Neither has a collision, door or entry script with a map call.
- `f_0011_003` weapon shop: its door `WEAPON01_KING02` is at (291, 0, 81) (source 3), but the field has no walkable
  area, so nothing routes. A draft would guide without a route; left out.
- `f_0151_010` (the mine): one arrival at (0, 0, 0), no volume, door or icon point; its scripts call no map.
- `f_3020_001` Rest Area: a menu, as above. Not a waypoint; the spoken hint ("use the rest menu") is done in #1863, below.

**Row 7 on Nord Forest Trail (#2049, 2026-12-16).** `c007` still fires in row 7, until `0x3c12` is set, so the row's
waypoint is now its volume, `before` `0x3c12`, in place of an `F9` spot about 1,500 units short of it.

- **Scripts:** in the story events ([step 2](story-events-from-scripts-static.md)), `c007` is the only event of the
  game's that sets `0x2a01`. It plays `e03_012_003m` and loads map 140, whose entry is the only event that sets `0x3c12`.
  Writes through a variable aren't in that list, so a setter there is `[NEEDS VERIFICATION]`.
- **In the game** (build 548ddc95, mod build `b8daf254`, the 2026-12-08 session's dev log, not committed): in row 7
  with `0x3c11` the top dungeon flag, `e03_012_003m` compiled at 4,346,289 ms, the map was 140 by 4,348,100 ms, and
  `0x3c12` was set at 4,351,714 ms. The log doesn't name the volume: that it was `c007` is read from the scene, which
  no other listed event plays. One session, so by ear it stays `[NEEDS VERIFICATION]`.
- **Virtual walk** (`tools/Metaphor.FieldWalk`, `sweep --rows-only --events out/sf/story-events.json`): `0x3c11`'s walk
  from (0, 0, 0) fails on map 139 with the old spot after 40 presses, and reaches map 140 with the volume after one. No
  other row or flag changes.

**Rows 16 and 17 in town (#2110, 2026-12-16).** `O` followed a story guess to `Col_Action04` on map 1 in row 16, a side
event that sets no flag, and had no target on maps 2 and 3. The dungeon's way in is `Col_InnToDungeon04` on map 3, at
(-15592, 24, 38100), to map 157. Its script lets the player in while `0x117b` is on and `0x1184` off, unless `0x1c2a`
(night: `common_yoru` in `schedule_01_06` sets it, `common_asa` clears it) is on; then it refuses with a message. So
each town map has a draft for rows 16 and 17: the exit to map 3 on maps 1 and 2, as for row 23, and that volume on map 3.

- **Route check** (`--objective-routes 16-17 f_0001_001 f_0001_002 f_0001_003`): routed from 47 of 51, 30 of 37 and 55 of
  56 arrivals.
- At night other drafts lead to the inn's bed ([free days and night](objective-free-days-and-night-static.md), #2111).
  Not walked: `[NEEDS VERIFICATION]` by ear.

## Verify by walking

For each, load a save on the field, press `O`, and walk where it leads. If it leads wrong, press `F9` at the right
place: that records a hand-placed waypoint for the current row, which replaces the draft there. Once a draft walks
right, drop its `"draft": true`.

- **Mountain Forest Camp** (`f_0150_006`): press `O`; it should lead to the campfire. If it leads wrong, `F9` at the
  campfire.
- **The mine's camp** (`f_0151_009`): press `O`; it should lead to the bed spot that asks to sleep. If not, `F9` where
  the sleep prompt appears.
- **Tradia Desert Entrance** (`f_0195_001`): press `O`; it should lead to the south end. If it leads wrong, `F9` where
  the area changes.
- **Nord Forest Trail** (`f_0151_001`), on a visit before or after the mine trip: press `O`; it should lead to the far
  end from the arrival, about 27,000 units on. If it leads wrong, `F9` at the way on.
- **Southern Entrance** (`f_0151_011`): press `O`; it should lead to the lower end, about 14,000 units from the high
  arrival. If it leads wrong, `F9` where the area changes.
- **Novelist's Study** (`f_0016_001`): press `O`; it should lead to the door out. If it leads wrong, `F9` at the door.
- **Inn, tavern, armour shop, general store, magic shop, barracks, church, Lycaon** (`f_0011_001`, `_002`, `_004` to
  `_008`, `_010`): press `O` inside; it should lead to the door out. If it leads wrong, `F9` at the door out. In the
  inn on a resting row, if bed is the objective, `F9` at the bedroom door instead.

## Next

- The geometry tool's map calls (`SquirrelMapCalls`) could read `DNG_G_callfield*` and `DOOR_MAP_CHANGE`, and
  `LayoutScene` could accept the `00 15 86 78` header; then `chapter1-geometry.json` would hold these exits and doors
  for the exit fallback and the sonar.
- Done (#1863): the rest area's no-marker line says "Use the rest menu" from `waypoints.json`'s `menus`, with the
  Objective story triggers setting on. That the menu advances row 7 is read from the scripts above, not seen
  `[NEEDS VERIFICATION]`: by ear, load a save on the rest area at row 7, press `O`, and it should say "Use the rest
  menu"; use the menu, and check the story moves on and row 8 is current (the `L` line's `row`). If the menu does not
  advance the row, remove the `menus` entry.

## Steps

.NET SDK 9.0.319, 2026-12-09, `METAPHOR_GAME_EXE` set to the Steam install.

1. **Before:** `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk --objective-routes 1-30
   f_0150_001 f_0150_005 f_0150_006 f_0195_001 f_0001_004 f_0011_001 f_0011_002 f_0011_003 f_0011_004 f_0011_005
   f_0011_006 f_0011_007 f_0011_008 f_0011_010 f_0016_001 f_0151_001 f_0151_009 f_0151_010 f_0151_011 f_3020_001` on
   main `7630c7d0`. **After:** the same on this branch. `--objective-routes 1-7` alone for the main check.
2. **Scripts:** `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk <paths> --out
   extracted/1097`, the 1,978 `COMMON/field/` paths of `list base.cpk .cnut`, 150 at a time. Each script read with
   `SquirrelScript.Read` (`src/Metaphor.Features.Field`); for each function, each call's name (opcode 8's constant) and
   the constants loaded into its argument registers (opcodes 1, 2 and 3) up to the call (opcode 6 or 5), as
   [the story-order note](story-order-from-scripts-static.md#evidence) reads them. Functions in more than 40 scripts
   (the shared helpers) left out, except `init` and `post_fadein_init`. The calls quoted above are from that listing.
3. **Volumes, arrivals, doors:** `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk
   <the gap fields> --out <scratch file>`.
4. **Door positions:** each field's `.layout` and its prefabs walked as `DoorPlaces.Find` does, with each file's first
   four bytes set to `HnXx` before `LayoutScene.Parse`, listing every entry whose instance number is a `.doortbl` id.
5. **Icon points:** `MapIconPointSource.FromArchive` and `MiniMapFrameSource.FromArchive` for `f_0151_009` (map 147).
6. `f_0011_005`'s door routed from 0 of 2 arrivals as a target; the draft is moved toward arrival 1 until the check
   routes it (one try, at (-230, 0, 200)).
