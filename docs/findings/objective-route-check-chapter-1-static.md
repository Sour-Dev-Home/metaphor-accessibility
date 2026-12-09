# Up to the first boss, the objective key has a target on 24 of 31 field checks, and one row has no field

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
46 story triggers. The story guess and exit fallback are both on (they are testing settings).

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
| 7 | `0x1170` | `f_0151_001` (139) | none | waypoint | (-26134,-820) | **no** (0/1) |
| 7 | `0x1170` | `f_0151_003` (141) | none | story guess | (-13740,54) | yes (3/3) |
| 7 | `0x1170` | `f_0151_003` (141) | 6 | marker | (-23245,2496) | some (1/3) |
| 7 | `0x1170` | `f_0151_004` (142) | none | **none** | "No objective marker in this area" | **no** (0/5) |
| 7 | `0x1170` | `f_0151_004` (142) | 6 | marker | (-14927,-943) | yes (5/5) |
| 7 | `0x1170` | `f_0151_008` (146) | none | **none** | "No objective marker in this area" | **no** (0/12) |
| 7 | `0x1170` | `f_0151_008` (146) | 9 | marker | (-25396,360) | some (11/12) |
| 7 | `0x1170` | `f_0151_007` (145) | none | **none** | "No objective marker in this area" | **no** (0/11) |
| 7 | `0x1170` | `f_0151_007` (145) | 6 | marker | (-11260,-761) | yes (11/11) |
| 7 | `0x1170` | `f_0151_007` (145) | 7 | marker | (-21715,3982) | yes (11/11) |
| 7 | `0x1170` | `f_0151_007` (145) | 8 | marker | (-24673,6787) | yes (11/11) |
| 7 | `0x1170` | `f_0151_006` (144) | none | **none** | "No objective marker in this area" | **no** (0/12) |
| 7 | `0x1170` | `f_0151_006` (144) | 6 | marker | (-29412,4169) | some (2/12) |
| 7 | `0x1170` | `f_3020_001` (499) | none | **none** | "No marker here; explore to continue" | **no** (0/1) |

32 lines; 8 with no target, 7 with a target some arrival can't route to.

### What the gaps are

- **The mine (`f_0151_004`, `_006`, `_007`, `_008`) with no dungeon row set** has no target. With its dungeon row set,
  each has its kind-5 point. Whether the mine's dungeon rows are set when the player first enters is
  `[NEEDS VERIFICATION]`. If they are, these four lines aren't gaps.
- **The fort (`f_0150_002`) in row 5 before dungeon row 2** has no target. Its story triggers lead to `0x116e`, which
  row 5 already has. The fort's way on in row 5 is driven by dungeon flags, which the trigger table doesn't hold.
- **`f_0150_006` in row 4 and `f_3020_001` in row 7** have no icon-point file and no next trigger for that row. Whether
  the player is on them during that row is `[NEEDS VERIFICATION]`: the check lists a field when any trigger on it leads
  to the row's next step.
- **Row 6 (`0x116f`, "Choose a destination")** is the travel map: no field.
- **No route from some arrivals:** `f_0151_001`'s one arrival point doesn't reach the row-7 waypoint, and `f_0151_006`
  reaches its point from 2 of 12. An arrival on another floor, or one only a scene uses, also counts as one with no
  route, so "some" isn't a gap by itself `[NEEDS VERIFICATION]`.

### Without the hand-written waypoints

`--no-waypoints` checks the same fields as if `waypoints.json` had no waypoints (the marker gate stays):

| Line | With the waypoint | Without it |
|---|---|---|
| Row 1, `f_0150_004`, no dungeon row | waypoint (-16642,-20562) | story guess `c001` at (756,-7045), routed 2/2 |
| Row 1, `f_0150_004`, dungeon row 1 | waypoint (-16642,-20562) | kind-5 marker (-20561,-22135), routed 2/2 |
| Row 3, `f_0011_007` | waypoint (-145,-72) | story guess `Col_e02_003_001`, "already there" from every arrival |
| Row 5, `f_0150_002`, dungeon rows 3 and 4 | waypoints | none: the marker gate shuts the fort's markers from `0x3c0f` |
| Row 5, `f_0150_006` | waypoint (26,-1092) | none |
| Row 7, `f_0151_001` | waypoint (-26134,-820) | story guess `c007` at (-27387,-9), routed 0/1 either way |

None of the waypoints is unnecessary from this data alone. Each falls back to a different target, or to none. The
closest candidates are `f_0150_004` row 1 and `f_0151_001` row 7, where another target exists
`[NEEDS VERIFICATION by ear]`. With its gate removed, the fort's `_002` variant would give dungeon rows 3 and 4 one end
point each (row 4's lines). The waypoints lead up the fort in order, which one point doesn't.

### The model the check uses

- **Rows:** field mission rows 1 to 7. Row 8 (`0x1173`) is the first one whose next trigger is the rest area
  (`f_3020_001`), after the mine's captain fight. That this fight is the first boss is the
  [chapter 1 path](../contributors/explanation/new-player-path-chapter-1.md)'s beat 19 `[NEEDS VERIFICATION]`.
- **Flags:** at row `r`, every flag from row 1's (`0x1166`) up to row `r`'s is set, and nothing else, except the dungeon
  flags `0x3c0c` up to the checked dungeon row's. A trigger that needs some other flag is shut. A by-ear run has more
  flags set.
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
