# Up to the first boss, the objective key has a target on 28 of 31 field checks, and one row has no field

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`. The check is `tools/Metaphor.FieldGeometry`, which reads `base.cpk` the same
  way and writes only the table below.
- **Sources:** none, see Steps; builds on
  [`objective-guidance-gaps-chapter-1-static.md`](objective-guidance-gaps-chapter-1-static.md),
  [`map-icon-point-variants-static.md`](map-icon-point-variants-static.md) and
  [`story-order-from-scripts-static.md`](story-order-from-scripts-static.md)
- **Functions:** none

For #652 and #1097. This is the gap list to read before a by-ear run. For each chapter 1 objective row up to the first
boss (rows 1 to 7, below), the check finds the fields the row leads through. On each it asks the objective key (`O`) for
its target, the way the mod does, from each of the field's arrival points, then plans the navmesh route there. Rows
with no target or no route are the places a by-ear run needs `F9`, or code.

## Evidence

The table is the check's output with the shipped `data/objectives/` as of this note: 12 waypoints, one marker gate and
46 story triggers, and the shipped gap data (`data/fields/chapter1-geometry.json`) covering every field the table lists
(#1821). The story guess and exit fallback are both on, and so is `field.routeGapBridges` (a testing setting, #1580).

- **Flag:** the row's flag, then `+` each later step flag the check also sets on that field (see
  [the model](#the-model-the-check-uses)).

- **Target from:** the first source that gives one, in this order: a waypoint or the game's marker (kind 4, or the
  dungeon row's kind 5), then the story guess, then the exit fallback. `**none**` quotes what `O` says instead.
- **Routes from arrivals:** from how many of the field's `.pos` arrival points `NavRoutePlanner` finds a route.
  "already there" counts as routed.

| Row | Flag | Field (map) | Dungeon row | Target from | Target | Routes from arrivals |
|---|---|---|---|---|---|---|
| 1 | `0x1166` | `f_0150_001` (137) | none | story guess | (9409,-19199) | yes (2/2) |
| 1 | `0x1166` | `f_0150_004` (151) | none | waypoint | (-16642,-20562) | yes (2/2) |
| 1 | `0x1166` | `f_0150_004` (151) | 1 | waypoint | (-16642,-20562) | yes (2/2) |
| 2 | `0x1168` | `f_0001_001` (1) | none | marker | (-3,16589) | some (47/51) |
| 2 | `0x1168` | `f_0001_003` (3) | none | marker | (-20395,37268) | some (55/56) |
| 3 | `0x116a` | `f_0011_007` (26) | none | waypoint | (-145,-72) | yes (10/10) |
| 3 | `0x116a` | `f_0001_003` (3) | none | marker | (-18505,39896) | some (55/56) |
| 4 | `0x116c` | `f_0150_002` (138) | none | story guess | (600,123) | yes (8/8) |
| 4 | `0x116c` | `f_0150_002` (138) | 2 | marker | (592,735) | yes (8/8) |
| 4 | `0x116c` | `f_0150_002` (138) | 3 | marker | (-4236,8334) | yes (8/8) |
| 4 | `0x116c` | `f_0150_002` (138) | 4 | marker | (-12396,7246) | yes (8/8) |
| 4 | `0x116c` | `f_0150_006` (374) | none | **none** | "No marker here; explore to continue" | **no** (0/1) |
| 5 | `0x116e` | `f_0150_002` (138) | none | **none** | "No objective marker in this area" | **no** (0/8) |
| 5 | `0x116e` | `f_0150_002` (138) | 2 | marker | (592,735) | yes (8/8) |
| 5 | `0x116e` | `f_0150_002` (138) | 3 | waypoint | (1198,9910) | yes (8/8) |
| 5 | `0x116e` | `f_0150_002` (138) | 4 | waypoint | (-3866,8089) | yes (8/8) |
| 5 | `0x116e` | `f_0150_006` (374) | none | waypoint | (26,-1092) | yes (1/1) |
| 6 | `0x116f` | none | none | **none** | no field leads through this row | no arrival |
| 7 | `0x1170` | `f_0151_001` (139) | none | waypoint | (-26134,-820), since #2049 `c007` at (-27387,-9) | yes (1/1) |
| 7 | `0x1170` | `f_0151_003` (141) | none | story guess | (-21560,2176) | yes (3/3) |
| 7 | `0x1170` | `f_0151_003` (141) | 6 | marker | (-23245,2496) | yes (3/3) |
| 7 | `0x1170` +`0x1171` | `f_0151_004` (142) | none | story guess | (-8012,687) | yes (5/5) |
| 7 | `0x1170` +`0x1171` | `f_0151_004` (142) | 6 | marker | (-14927,-943) | yes (5/5) |
| 7 | `0x1170` +`0x1171` | `f_0151_008` (146) | none | story guess | (-22759,408) | some (11/12) |
| 7 | `0x1170` +`0x1171` | `f_0151_008` (146) | 9 | marker | (-25396,360) | some (11/12) |
| 7 | `0x1170` +`0x1171` | `f_0151_007` (145) | none | story guess | (-12557,1069) | yes (11/11) |
| 7 | `0x1170` +`0x1171` | `f_0151_007` (145) | 6 | marker | (-11260,-761) | yes (11/11) |
| 7 | `0x1170` +`0x1171` | `f_0151_007` (145) | 7 | marker | (-21715,3982) | yes (11/11) |
| 7 | `0x1170` +`0x1171` | `f_0151_007` (145) | 8 | marker | (-24673,6787) | yes (11/11) |
| 7 | `0x1170` +`0x1171` | `f_0151_006` (144) | none | story guess | (-22200,4000) | some (7/12) |
| 7 | `0x1170` +`0x1171` | `f_0151_006` (144) | 6 | marker | (-29412,4169) | some (7/12) |
| 7 | `0x1170` +`0x1171` +`0x1172` | `f_3020_001` (499) | none | **none** | "No marker here; explore to continue" | **no** (0/1) |

32 lines; 4 with no target, 7 with a target some arrival can't route to (8 before the gap bridges of #1580, below).

Before #1821 the check had 8 lines with no target and 7 with a target some arrival couldn't route to. Two changes
filled them: the gap data now covers `f_0150_006`, `f_0151_001`, `_003`, `_004`, `_006`, `_007`, `_008` and
`f_3020_001` (it held none of them), and the check sets the step flags a field's triggers come after.

| Line | Before #1821 | After |
|---|---|---|
| Row 7, `f_0151_001` | waypoint, routed 0/1 | routed 1/1, over the 28-unit gap between its two areas |
| Row 7, `f_0151_006`, dungeon row 6 | routed 2/12 | routed 7/12 |
| Row 7, `f_0151_004`, `_006`, `_007`, `_008`, no dungeon row | **none**, routed 0 | story guess (`e_1`, `door_0001`, `e_4`, `e_20`), routed 5/5, 7/12, 11/11, 11/12 |
| Row 7, `f_0151_003`, no dungeon row | story guess (-13740,54) | story guess (-21560,2176), the trigger a route reaches first |

### What the gaps are

Filled by #1821:

- **The mine (`f_0151_004`, `_006`, `_007`, `_008`) with no dungeon row set** had no target because the check left step
  `0x1171` off. `story-triggers.json` (from the scripts, `tools/Metaphor.StoryFlags`) has `f_0151_003`'s `w_2` set
  `0x1171`, and every mine trigger lead to `0x1172`, so the mine is reached with `0x1171` on. With it off, `w_2` has
  fewer unmet steps and is the only kind of next trigger; with it on, the story guess picks each field's own trigger.
- **`f_0151_001`'s one arrival** had no route because the gap data didn't cover the field. Now it does, and the
  28-unit gap between its two areas at (-6599.6, 1.0, 1369.8) carries the route.

Not filled statically, so a by-ear run needs `F9` (the Debug record key writes a waypoint for the row at the player's
`x, z`). Each spot below is `[NEEDS VERIFICATION by ear]`:

- **`f_0150_006` (Mountain Forest Camp) in row 4.** Its only trigger is the entry `init`, which leads to row 5's
  `0x116e`, and the field has no icon points. Its one other place is the `CampFire` volume (`collision_000`,
  (-7.5, -80, -1000.6)), where row 5's waypoint already stands. If row 4 says "No marker here" in the camp, press `F9`
  at the campfire. Whether the player is in the camp in row 4 at all is unknown: the check lists the field because its
  entry trigger leads to the next row's flag.
- **`f_3020_001` (Rest Area) in row 7.** Its only trigger is the entry `init`, waiting on row 8's `0x1173`, which no
  trigger sets (a scene or the captain fight does, `[NEEDS VERIFICATION]`). The field is one area about 1,040 by 1,300
  with no exit volume or door, and its one arrival, (555, 0, 0), is just past the area's edge (x up to 534.6). Press
  `F9` where the player leaves the rest area to go on.
- **`f_0151_006`, 5 of 12 arrivals.** The five at the field's start (x -2432 to -10003, z -3197 to -360) are in its
  upper area (area 0, y -415 to 824), and every gap out of it has a wall. The triggers and the kind-5 point are in
  areas 2 and 3 (y -2428 to -445, x -29539 to -15559). The way west runs from area 0 through areas 31, 1 (21,390
  cells, y -448 to -373) and 30 to area 3, and the mesh test finds a wall at each join: 0 to 31 at (-11479.3, -397,
  -3138.8), 31 to 1 at (-12079.3, -406, -3118.8), 1 to 30 at (-15819.3, -412, -1238.8), 30 to 3 at (-16019.3, -457,
  -598.8). Whether these are real walls or false ones (a rail, a gate the `r_2` volume at (-12310, -376, -3956) opens)
  isn't known. Press `F9` at each join the beacon can't route past, starting at the first, about (-11480, -3140).
- **`f_0151_003` with dungeon row 6: routed from 3 of 3 since #1580's gap bridges, 1 of 3 before.** The kind-5 point
  (-23245, 2496) is beside area 2 (355 cells, y -2715 to -2622). The only gap into area 2 is from area 1 at
  (-22720.9, -2589.1, 2395.7), a drop of 72 with a wall, more than the climb of 50. The planner's bridge
  (`NavGaps.Bridge`) looks for such a drop only from the player's own area: from the arrival in area 1,
  (-21214.3, -2272.7, 1999.6), it crossed `141:29,222->151:18,226`; the two arrivals in area 0, (0, -22.9, 0) and
  (-14933.7, -1902.9, 305.6), reach area 1 only over the decoded gap `124:222,178`, so they got no path. With
  `field.routeGapBridges` on, the planner also looks for the bridge from the goal's area (`NavGaps.Into`) and reaches
  its far side over the decoded gaps: both now route over `124:222,178` and then the same bridge (paths of 1,149 and
  402 cells). Whether the wall the mesh test finds there stops the player is `[NEEDS VERIFICATION by ear]`; if the
  beacon leads into a wall there, press `F9` at the top of that drop, about (-22720, 2395).

Left as they are:

- **The fort (`f_0150_002`) in row 5 with no dungeon row set** has no target. The fort's `door_0001`, a row 4 trigger
  (step `0x116e`), sets `0x3c0f`, dungeon row 3, so by row 5 at least row 3 is set if the player went through it
  `[NEEDS VERIFICATION]`. Then this line isn't reached, and rows 3 and 4 have their waypoints.
- **Row 6 (`0x116f`, "Choose a destination")** is the travel map: no field.
- **`f_0151_008`, 11 of 12 arrivals.** It is one area. Its arrival 11, (-23892.2, 200.0, 462.1), is 191 above arrival
  7 at the same `x, z`, so it is probably the one that doesn't route: an arrival in the air, not a gap
  `[NEEDS VERIFICATION]`.
- **The town (`f_0001_001` 47 of 51, `f_0001_003` 55 of 56), rows 2 and 3.** Not looked at in #1821, which took the
  lines with no target or no route first; the five arrivals that don't route are still to be named. An arrival on another floor, or one
  only a scene uses, also counts as one with no route, so "some" isn't a gap by itself `[NEEDS VERIFICATION]`.
  On 2026-12-09 (#1580) every one of them starts off the mesh (`cell=none`), not short of the goal: four of
  `f_0001_001`'s, (-3898.7, 0, 11021), (5125, 0, 2240), (5150.4, 0, 10932.1) and `f_0001_003`'s (-18493.1, 0, 39528.7),
  have no cell within 40 cells at any height, and `f_0001_001`'s (-3052.7, 2390.5, 7812) is 2,365 above the nearest
  floor, as `f_0151_008`'s arrival 11 is 189 above its own.

### Without the hand-written waypoints

`--no-waypoints` checks the same fields as if `waypoints.json` had no waypoints (the marker gate stays):

| Line | With the waypoint | Without it |
|---|---|---|
| Row 1, `f_0150_004`, no dungeon row | waypoint (-16642,-20562) | story guess `c001` at (756,-7045), routed 2/2 |
| Row 1, `f_0150_004`, dungeon row 1 | waypoint (-16642,-20562) | kind-5 marker (-20561,-22135), routed 2/2 |
| Row 3, `f_0011_007` | waypoint (-145,-72) | story guess `Col_e02_003_001`, "already there" from every arrival |
| Row 5, `f_0150_002`, dungeon rows 3 and 4 | waypoints | none: the marker gate shuts the fort's markers from `0x3c0f` |
| Row 5, `f_0150_006` | waypoint (26,-1092) | none |
| Row 7, `f_0151_001` | waypoint (-26134,-820) | story guess `c007` at (-27387,-9), routed 1/1 either way |

None of the waypoints is unnecessary from this data alone. Each falls back to a different target, or to none. The
closest candidates are `f_0150_004` row 1 and `f_0151_001` row 7, where another target exists and routes
`[NEEDS VERIFICATION by ear]`. With its gate removed, the fort's `_002` variant would give dungeon rows 3 and 4 one end
point each (row 4's lines). The waypoints lead up the fort in order, which one point doesn't.

### The gap list's fields at every row (#1097)

The 2026-12-03 gap list ([A list](objective-guidance-gaps-chapter-1-static.md#a-chapter-1-fields-with-no-point-for-any-row))
names fields where `O` had no point. Most of them hold no trigger, marker or waypoint for any row, so the table above
never checks them. `--objective-routes 1-30 <fields>` checks the named fields at every row instead. Each line below is a
run of rows with the same answer, on main `640c0d32`:

| Rows | Field (map) | Target from | Target | Routes from arrivals |
|---|---|---|---|---|
| 1 | `f_0150_001` (137) | story guess | (9409,-19199) | yes (2/2) |
| 2-30 | `f_0150_001` (137) | exit fallback | (9409,-19199) | yes (2/2) |
| 1-30 | `f_0150_005` (150) | **none** | no arrival point | no arrival |
| 1-4, 6-30 | `f_0150_006` (374) | **none** | "No marker here; explore to continue" | **no** (0/1) |
| 5 | `f_0150_006` (374) | waypoint | (26,-1092) | yes (1/1) |
| 1-30 | `f_0195_001` (389) | **none** | "No marker here; explore to continue" | **no** (0/3) |
| 1-30 | `f_0001_004` (4) | **none** | no arrival point | no arrival |
| 1-30 | `f_0011_001` to `_006`, `_008`, `_010` (20 to 25, 27, 28) | **none** | "No marker here; explore to continue" | **no** |
| 1-2, 4-30 | `f_0011_007` (26) | **none** | "No marker here; explore to continue" | **no** (0/10) |
| 3 | `f_0011_007` (26) | waypoint | (-145,-72) | yes (10/10) |
| 1-30 | `f_0016_001` (58) | **none** | "No marker here; explore to continue" | **no** (0/11) |
| 1-4, 8-30 | `f_0151_001` (139) | **none** | "No marker here; explore to continue" | **no** (0/1) |
| 5-6 | `f_0151_001` (139) | story guess | (-27387,-9) | yes (1/1) |
| 7 | `f_0151_001` (139) | waypoint | (-26134,-820), since #2049 `c007` at (-27387,-9) | yes (1/1) |
| 1-30 | `f_0151_009` (147) | **none** | "No objective marker in this area" | **no** (0/7) |
| 1-30 | `f_0151_010`, `f_0151_011`, `f_3020_001` (148, 149, 499) | **none** | "No marker here; explore to continue" | **no** |

What the trigger, exit and door data holds for the fields with no target, from `field-geometry` on each, not committed
(the shipped data covers `f_0150_005`, `f_0195_001`, `f_0016_001`, `f_0150_006`, `f_0151_001` and `f_3020_001` already):

- **No script-hit exit that loads another map, on any of them but `f_0001_004`** (not read, see the last bullet).
  That is all the exit fallback reads, so it has nothing
  to choose from. Their collision volumes are named for actions and talk (`Col_talk`, `Col_Action01`), story beats
  (`w_1`, `w_2` on `f_0195_001` and `f_0151_011`; `GoingtoBed`, `ReturnPC` on `f_0151_009`) or a place (`CampFire`).
  None of these is in `story-triggers.json`.
- **The shops and the inn (`f_0011_*`) leave by a door.** Each shop has one door in its scene layout, the inn two
  (`INN01_KING02`, `INN01_Goto_Bedroom`). The data places only the inn's two and `f_0011_005`'s `GENERAL01_KING02` at
  (-306, 0, 194.6). The others have no position, and none has a destination. A rule guiding to a field's only door
  was tried on this branch, with the seven shops added to the gap data. It gave `f_0011_005` that target, routed from
  0 of 2 arrivals, and changed nothing else, so it isn't shipped. `f_0011_003` has no walkable area at all. That the
  door names' suffixes (`_KING01`, `_KING02`) name the capital district they lead to is `[NEEDS VERIFICATION]`.
- **`f_0016_001`'s one door, `backToField`, loads map 142 (`f_0151_004`)** but has no position.
- **`f_0150_005` and `f_0001_004` have no arrival point**, so the check can't stand on them. `f_0001_004` has no
  navmesh either (12-03 note).

So none of these fields gets a target from the data the mod reads today. Decision for #1097: on these fields, open
areas included, the way forward comes from an `F9` waypoint per field and row (the Debug record key). Each `F9` below
is `[NEEDS VERIFICATION by ear]`:

- **Shops and the inn**, on any visit: press `F9` standing at the door out. That records one waypoint for the current
  row. Since a shop's way out doesn't depend on the row, a per-field "way out" waypoint with no row would cover every
  visit. The data has no such waypoint yet, so that would be a follow-up.
- **Tradia Desert Entrance (`f_0195_001`), Southern Entrance (`f_0151_011`), the mine's `f_0151_009` and `_010`, the
  Watchtower Roof (`f_0150_005`)**: press `O` on arrival. If it says "No marker here", walk where the story leads and
  press `F9` at the spot that moves it on (a scene starting, or the area's way out).
- **Rest Area (`f_3020_001`)**: as in the list above, `F9` where the player leaves.

Since then, draft waypoints mined from the game's scripts and layouts cover 14 of these fields, to walk rather than
place: [draft waypoints](objective-draft-waypoints-chapter-1-static.md).

Steps for this section, 2026-12-09, as Steps 1 and 2 below:

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk --objective-routes 1-30` with the
   20 fields of the table. The table above is its output, with three edits by hand: the dungeon row column dropped
   (every line was "none"), the shops and the last three fields each joined into one line, and a field's runs with the
   same answer joined ("1-4, 6-30"). The game build is the header's.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk <the same fields but f_0150_001,
   f_0001_004> --out <scratch file>`. The doors, volumes (none with a `to`) and arrivals quoted are from that JSON.
3. The only-door rule: the same as step 1, with `ObjectiveFallback` guiding to a field's single placed door and the
   seven shops added to `data/fields/chapter1-geometry.json`. Only the `f_0011_005` line changed. Both changes were
   reverted.

### The model the check uses

- **Rows:** field mission rows 1 to 7. Row 8 (`0x1173`) is the first one whose next trigger is the rest area
  (`f_3020_001`), after the mine's captain fight. That this fight is the first boss is the
  [chapter 1 path](../contributors/explanation/new-player-path-chapter-1.md)'s beat 19 `[NEEDS VERIFICATION]`.
- **Flags:** at row `r`, every flag from row 1's (`0x1166`) up to row `r`'s is set, and nothing else, except the dungeon
  flags `0x3c0c` up to the checked dungeon row's. On a field whose triggers for the row lead to a later step, the
  steps before it that some trigger sets are on too (#1821): the mine's fields get `0x1171`, which `f_0151_003`'s
  `w_2` sets. A trigger that needs some other flag is shut. A by-ear run has more flags set.
- **Fields of a row:** those holding a story trigger whose step comes after the row's flag and at most at the next
  row's, those with a kind-4 marker for the row, and those with a waypoint for it. A field the story passes through
  without any of these isn't listed.
- **Dungeon rows:** a field of a story dungeon (`f_0150` to `f_0159`) is checked with none set, then with each dungeon
  row it has a kind-5 point for.

## Steps

1. Game build above, `base.cpk` beside the exe (`METAPHOR_GAME_EXE`); .NET SDK 9.0.319.
2. From the repository root:
   `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk --objective-routes 1-7`, and the same with
   `--no-waypoints` for the comparison. It wires `ObjectiveGuide` as `FieldModule` does (icon points with every variant,
   minimap conversions with `map-to-world.json`, exits, story triggers and their volumes, `NavRoutePlanner` with
   `FieldLinks`), waits for each field's reads, and asks `Find` from each arrival point.
3. Run on the branch holding #652's variant reading and the story guess's step preference (PRs #1811 and #1814), on
   2026-12-09.
4. For #1821, the same day: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk` with the
   ten fields of [the geometry note](field-geometry-chapter1-static.md)'s Steps, then `f_0150_006 f_0151_001 f_0151_003
   f_0151_004 f_0151_006 f_0151_007 f_0151_008 f_3020_001`, `--out data/fields/chapter1-geometry.json`. With the ten
   alone it reproduced the old file byte for byte. Then steps 2 again; the areas, gaps and arrivals quoted above are
   read from that JSON.
5. For #1580, 2026-12-09 on main `99644907`: step 2 before and after the gap bridges; the only changed line is
   `f_0151_003`'s dungeon row 6. A local, uncommitted copy of the check also logged `NavRoutePlanner.Plan`'s detail
   line for each plan that wasn't found, and for each arrival with no cell within the agent height and 6 cells, the
   nearest cell at any height within 40 cells; the cells, gaps and distances quoted for #1580 are from those lines.
   `--objective-routes 8-30` gave the same table before and after.
