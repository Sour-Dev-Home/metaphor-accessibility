# The warship's decks are joined by ladders: the ladder table's rows, placed by scene instance number

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`field-door-positions-static.md`](field-door-positions-static.md) (the scene
  layout and its instance numbers), [`field-action-spots-join-areas-static.md`](field-action-spots-join-areas-static.md)
  (the volume test and the one press) and [`chapter7-story-steps-static.md`](chapter7-story-steps-static.md#the-deck-doors-and-map-219)
- **Functions:**
  - fldGmcLadder::vf3 | 0x69d270 | .ecode | Field | known only | A ladder's update: which end the player stands in, the facing test and its row's two flags, then the prompt. | docs/findings/field-objects-take-no-action-prompt-static.md; finding
  - fldGmcLadder::vf5 | 0x69ce90 | .ecode | Field | known only | Sets the ladder up as a gimmick and names its model's `ladder_bottom` node. | finding; [NEEDS VERIFICATION] section
  - fldGmcLadder::vf7 | 0x69d650 | .ecode | Field | known only | Builds the ladder's two volumes from its model's `ladder_bottom` and `ladder_top` nodes and binds the table row whose id is the ladder's. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x69cfb0 | 0x69cfb0 | .ecode | Field | known only | Gives the prompt for the end the player stands in, from the row's two message labels. | finding; [NEEDS VERIFICATION] section

For #2345. Maps 215 and 217 (`f_0156_005`, `f_0156_007`) each have three ladders between their lower and upper decks.
The one ladder table gives each its story flags, the field's scene places it by instance number, as it places doors, and
the `.hit` pairs `in_N` and `out_N` stand at its two ends. The world model now writes them (`ladders`) and the guidance
report joins a deck by them. The mod's routes don't use them yet. Nothing here has been heard in the game.

## Evidence

**The table.** `layout/ladder/f_0000_000.ladtbl` is `LADTBL`, a row count at `+0x8` (19), then `0x34`-byte rows from
`+0x10`; 7 are blank. A row holds the field's two numbers and the ladder's id (`u32`s at `+0x0`, `+0x4`, `+0x8`), three
`u16`s at `+0xc`, `+0xe`, `+0x10` (`0xffff` for none; the third is `0xffff` in every row), a byte at `+0x12`, and two
16-byte message label hashes at `+0x14` and `+0x24` (all the empty string's here). `vf3` keeps a row with the byte 0
shut; that the file's byte is that one is inferred like the flags below. The rows:

| Field | Ids | `+0xc` | `+0xe` | `+0x12` |
|---|---|---|---|---|
| `f_0156_005` (map 215) | 10, 11, 12 | none | `0x2e04` | 1 |
| `f_0156_007` (map 217) | 10, 11, 12 | none | `0x2e05` | 1 |
| `f_0156_002` | 10 | none | none | 0 |
| `f_0155_005` | 3 | `0x2d5a` | none | 1 |
| `f_0030_001` | 30 to 33 | none | none | 0 |

**Where the ladders stand.** Map 215's scene `layout/f_0156_005.layout` places the prefab
`md_ship_corridor_right_planner_pf.layout`. Its entries with instance numbers 1 to 3 are the doors (kind 10, model 64), as
[the door note](field-door-positions-static.md) joins them. Those with 10, 11 and 12 are kind 9 models 210, 212 and 210
at (10951.9, -574.0, -285.4), (5374.0, -299.8, -79.4) and (2916.9, -574.0, -1123.2). The models
`model/field/object/o_0009_210_00.GMD` and `o_0009_212_00.GMD` hold the asset name `bg09_D7_ladder_01` and the nodes
`ladder_bottom` and `ladder_top`. Four more entries of model 211, which has the same nodes, stand on the lower deck with
instance number 0; no row names them.

**The code.** `fldGmcLadder::vf5` sets the gimmick up and names `ladder_bottom`. `vf7` reads the model's `ladder_bottom`
and `ladder_top` nodes, builds a volume at each, 150 units each way, and keeps the table row whose id equals the
ladder's own id (read by `0x970290`). That this id is the scene entry's instance number, as a door's is, is inferred:
the ids match, and the loader wasn't read. `vf3` finds the end the player stands in (1 the bottom, 2 the top, through
the same box test as an action spot's, `0x13eb690`) and gives the prompt only when the row is on (a byte), its first
flag is set or none and its second is off or none. `0x69cfb0` then picks the prompt for that end. The press is the one
that acts on a person, a door, a ladder, a chest or an action spot (`0x63e880`,
[action spots](field-action-spots-join-areas-static.md#evidence)).

**The flags.** Which file `u16` is the flag the ladder waits for and which shuts it is read from the warship, not the
loader: the first (`+0xc`) waits and the second (`+0xe`) shuts. On map 215, before `0x2e04`, the player must get from the
upper deck (map 214's way in lands on arrival 0, area 2) down to `door3` on the lower deck, which needs `0x2e3e` and
`0x2e04` off (`story-events.json`). Map 216's entry sets `0x2e04` (`fini_0156_006`'s `post_fadein_init`). Back on map
215 with `0x2e04` on and `0x2e1a` off, `fini_0156_005`'s `post_fadein_init` sets the party at (11330, -191, -290) on the
upper deck (area 3, `DNG_G_SetFormation`), plays `MES_D07_05_e05_001` ("key obtained! The bridge is over there") and sets
`0x2e1a`. The volumes `e_4`, `e_5` and `e_6`, on `out_1`, `out_3` and `out_4`, need `0x2e04` and say "there's nothing
left for us here" (`MES_D07_05_e06_001`). So the ladders work until `0x2e04` and are shut after.

**The ends.** Each ladder of map 215 has one `in_N` volume beside it on the lower deck and one `out_N` on the upper, 40
to 81 units across from it:

| Ladder | Foot | Top | Areas |
|---|---|---|---|
| 10 | `in_3` (10911.8, -574.0, -284.3) | `out_4` (11033.0, -191.3, -284.8) | 0 to 3 |
| 11 | `in_2` (5373.3, -300.0, -146.4) | `out_3` (5374.7, 0.0, -20.8) | 9 to 8 |
| 12 | `in_1` (2870.5, -574.0, -1122.4) | `out_1` (2977.1, -154.1, -1122.4) | 4 to 2 |

These volumes have no `.hittbl` row and no script; that they mark the ladders' ends is inferred from where they stand.
`in_4` and `out_2` stand by `e_3`, near no ladder. Map 217's three are laid out alike across the ship's other side
(`0x2e05`; 48 to 114 across; its ladder 12 is where 215's 11 is). They are the only fields with `in_N`/`out_N` `.hit`
volumes (action spots elsewhere use the same names, but they are `.act` records, not volumes): `f_0155_005`'s and `f_0030_001`'s ladders have no end volumes,
so the model now takes their ends from the model file's nodes ([map 187](dungeon-markers-short-of-triggers-static.md));
`f_0030_001`'s models' nodes weren't checked for a turn, scale or parent `[NEEDS VERIFICATION]`, and its rows are off,
so no route takes them, and `f_0156_002`'s row has no single scene entry with its id.

**What the model and report do.** `LadderTable` reads the rows; the world model writes each ladder of a field with its
place, ends, areas and flags under `ladders` (`data/fields/maps/f_0156_005.json`, `f_0156_007.json`). The guidance
report's island check counts a ladder whose row is on, with one end on an island and the other off it, as a join; it
names the flag that shuts it and doesn't weigh it, as it doesn't an action spot's. Map 215's upper deck (areas 2, 3, 8)
is now "joined by ladder 10 (top on it, shut by 0x2e04)", and the same for 11 and 12. After `0x2e04` that join is
shut: the line is right only for the descent before it.

**Routes (#2224).** `FieldLinks.Ladders` reads each ladder whose row is on and whose two ends are placed as two one-way
crossings, bottom to top and back, with its end's reach the 150 of `vf7`'s volumes. With `field.routeCrossings` and
`field.routeLadders` (testing) on, a route takes one only while the flag that shuts it reads off, and says
"Take the ladder here. Face the beep and interact" at its end. That the press at an end climbs the ladder and lands the
player at the other end, and that the facing test is met by facing the other end, are [NEEDS VERIFICATION by ear]. The
route check (`--objective-routes 49-61 f_0156_005 f_0156_007`), which now goes over crossings, holes and ladders by the
row's flags, reaches map 215's #55 from 16 of 17 arrivals (3 before), #57 and #59 from all 17 (16 and 15), and map
217's #55 from 13 of 14 (3).

**Not done.** The model 211 entries, which would join the lower deck to the catwalks (areas 9, 10), aren't modelled: no row and
no end volumes. `0x3c47`'s walk returns the player onto the lower deck by `door3`'s arrival, where the game moves the
party to the upper deck (above): that is the walk's to follow.

### The five off-ground dungeon markers

Of the report's dungeon markers off the walkable ground, five stood past neither an exit that loads a map nor a door
whose lock `mechanisms.json` reads ([chapter 7](chapter7-story-steps-static.md#the-deck-doors-and-map-219)). The
distances below are to the nearest area's bounding box, a lower bound on the distance to a walkable cell. One is now
read (574); four stay lines, each with the step by ear that settles it.

- **Map 574 (`f_0161_010`) #83 (fixed)** at (-20004, 25224): 1,702 past `door_0002` at (-20000, 1232.2, 23521.8), the
  end of the strip that is area 15 (z 23,470 to 24,710, 607 short of the marker). The door has no target in the door
  table. Its script asks to go on, saves, opens the door (`DNG_G_Dooropen_and_runfront`), plays `e14_012_001` and
  `e14_013_001` (or `e14_036_001` and a game over with `0x941`), sets `0x3104` and calls `SeqCallCalendar`: the
  dungeon ends through it. `--mechanisms` now reads a door that calls `SeqCallCalendar` and no lock or warp helper as
  kind `end`, and the guidance report counts a dungeon marker within 2,500 of one as past a door, as it does for a lock
  (`GuidanceChains.PastALockedDoor`). The player stands at the door; the waypoints file already leads there from
  `0x3c5f` (row 89, `draft`, gate a story flag; [chapter 10](chapter10-story-steps-static.md)).
- **Map 151 (`f_0150_004`) #1** at (-20561, -22135): 1,220 units west of area 1's edge; the nearest exit, the walk-in
  `collision_004` (`c001`, to map 1), is 3,504 away, past the 2,500 the report takes as past an exit. Row 1's two
  waypoints stand by that exit. Where the player stands to use it is not shown by the data: `[NEEDS VERIFICATION]`.
  By ear: walk area 1's western edge (x about -19,341) and listen for the marker's beep, and for whether the story
  step starts there or only at the exit.
- **Map 185 (`f_0155_003`) #38** at (-8818, 32778): 2,998 past area 0's edge (z 29,780), and 4,504 past `door_0001`
  (to map 187), outside the 2,500, as [chapter 5](chapter5-story-steps-static.md) found. Its neighbours, #37 (variant 1,
  (-6244, 29196)) and a kind 3 marker at (-8746, 33714), are off the ground too (#37's variant 0, (-7738, 30060), as well; #37 variant 1 stands inside area 0's z range, so its gap
  is another one): the stretch past z 29,780 has no navmesh, so the data doesn't walk it. `[NEEDS VERIFICATION]`. By ear: from `door_0001`'s arrival
  (arrival 1, (-7696, 1040, 28114)) walk north and note where the ground ends and whether a scene or a map change
  follows.
- **Map 186 (`f_0155_004`) #39** at (-4965, 30150): 512 past area 0's edge (z 29,637); arrival 1 (-4969, 684, 28267),
  where map 185's door sets the player down, is 1,883 south. Its four doors have no position (no single scene entry
  holds their ids), so no rule can test them; no script loads the map ([chapter 5](chapter5-story-steps-static.md)).
  `[NEEDS VERIFICATION]`. By ear: from arrival 1 walk north along area 0 to its end and listen for the marker.
- **Map 199 (`f_0158_002`) #70** at (-3588, 1812), floor 4,900: 618 west of area 5's edge (x -2,970, floor 5,012),
  1,361 past `door_0002` at (-2227, 5010, 1800), which has no target and whose script function returns at once (no
  call, no flag), so it is neither an exit nor a lock nor an end (`DungeonMechanisms` reads it as none).
  `[NEEDS VERIFICATION]`. By ear: on the top floor (area 5) walk west to the door and past its edge, and note whether
  the ground continues and where the marker sounds.

## Steps

.NET SDK 9.0.319, 2026-12-20, `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the header; Python
3.12; the shared Ghidra project (`scripts/dev/ghidra.ps1`).

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk` with
   `COMMON/field/source/layout/ladder/f_0000_000.ladtbl`, `layout/f_0156_005.layout`,
   `layout/prefabs/md_ship_corridor_right_planner_pf.layout`, `layout/collision/f_0156_005.hit`,
   `COMMON/model/field/object/o_0009_210_00.GMD`, `o_0009_211_00.GMD`, `o_0009_212_00.GMD` and
   `EN/message/field/dng_D07_05.msg`, `--out extracted/i2345`; the rows, entries and node names read with a short Python
   script by the offsets above.
2. `pwsh scripts/dev/ghidra.ps1 rtti 0x69d270` (vtable `0x18096f0`, `fldGmcLadder`), `vtable 0x18096f0`, then
   `decompile` of `0x69ce90`, `0x69d650`, `0x69d270` and `0x69cfb0`, and `offset 0x28c8` for the row's readers.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk init/fini_0156_005
   post_fadein_init` and `init/fini_0156_006 post_fadein_init`; `door/door_0158_002 door_0002` and
   `door/door_0161_010 door_0002` for the markers.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` writes `ladders`, then
   `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report`.
5. 2026-12-20 (#2224), same SDK and build: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk
   --objective-routes 49-61 f_0156_005 f_0156_007 --out <file>`, then once more with the check's planner given no
   crossings (a local, uncommitted edit of `ObjectiveRouteCheck.Planner`) for the counts before.
6. 2026-12-20 (#2345), same SDK and build: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk
   --mechanisms`, then `--guidance-report`; each marker's distances read from `data/fields/maps/<field>.json`'s areas,
   doors and arrivals. `--script-dump base.cpk door/door_0158_002 door_0002` and `door/door_0161_010 door_0002` for the
   two doors.
