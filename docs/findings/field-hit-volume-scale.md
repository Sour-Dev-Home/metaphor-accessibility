# A `.hit` volume's size is its record's size times its scale, and the second value is the ground depth

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/`; the live check is our own Reloaded-II mod's
  session log
- **Sources:** none, see Steps; builds on [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md)
  (the shared layout record) and [`world-model-static.md`](world-model-static.md)
- **Functions:** none

For #1871 and #1869. A `.hit` record holds a scale at `+0x5c` and a size at `+0x68`
(`tools/Metaphor.FieldGeometry/LayoutRecords.cs`). The game's walk-in test uses the size times the scale: a volume with
size 130 × 130 × 100 and scale 10 set its flag with the player 650 units from its centre, on the edge of a 1300-unit box.
Of the size's three values, the first two are the box's footprint (across and ground depth) and the third its height.
`data/fields/maps/` writes `size` with the scale applied, so readers take it as it is.

## Evidence

**Scale.** `f_0001_003.hit`'s `collision_e02_002_002m`: position (-20396.3, 32.7, 37307.7), rotation y 45, scale
10, 10, 10, size 130, 130, 100. In the 2026-12-09 by-ear session (mark 11, not committed: its trail holds the
player's moves), flag `0x116a` set with the player at (-20358.2, 24, 36426.7), and the move before was at
(-20281.6, 24, 36121.3). Turned 45° into the box's frame, the flag-set spot is 649.9 units from the centre along one
axis and 596.0 along the other, whichever way the turn goes; the spot before is 920.0 along one. So the flag set as the
player crossed the edge of a 1300-wide box, within 0.1 unit. Unscaled, the box is 130 wide and the spot 585 units
outside it. A sphere or cylinder of radius 650 doesn't fit either: the spot is 882 from the centre.

Other volumes with a scale other than 1 in chapter 1 fields (63 in all fields, Steps 4): `f_0001_003` `collision_action_006`, `collision_action_008`
and `collision_report_e04_021` (1.2); `f_0001_001` `collision_e02_002_001` (2.0) and `collision_action_009` (3.0).

**Ground depth is the second value.**

- The same spot rules out the third value as the depth: with it, the box is 1300 × 1000 (half 650 × 500), and the
  spot's 596 along one axis and 649.9 along the other can't both fit, whichever axis is which.
- Across every field file, the first two values vary freely and the third rarely does (counts in Steps): sizes such as
  100 × 850 × 100 and 100 × 1000 × 100 are thin strips across a path when the second value is the depth, and 100-unit
  squares 850 or 1000 tall when the third is.
- Positions are y-up (the player's height is y 24 above), so the record's size is the editor's x, y, z with z up;
  that the engine's collision test reads it so is inferred, not read from code: `[NEEDS VERIFICATION]` by a by-ear walk
  into a volume whose two footprint values differ.

**The turn's sign.** A positive turn takes the box's first axis from +x toward -z (u = d.x cos t - d.z sin t, v =
d.x sin t + d.z cos t). Not read from code; from play and from the layout:

- **Two recorded exits.** In two 2026-12-05 sessions (17.19 and 23.10, not committed) scene `e02_001_001m` began and
  `0x1168` was set with the player at (-17327.2, -20572.1) and (-17294.4, -20727.7). `f_0150_004`'s `collision_004`, at
  (-17071.4, -21820.4), size 100 by 9,000, turn -12, is the volume there that sets it. With this sign both spots are in
  its 100-wide strip; with the other they are 460 and 395 outside.
- **The other way.** One recorded exit fits the other sign a little better: `f_0150_001`'s `collision_002`
  ([navmesh gaps](navmesh-gaps-island-stairs-edge-static.md)), turn -3, where the last free spot is 92 units outside
  the box with this sign and 3 inside with the other. A spot logged just before the player touched the box would be
  outside, so it doesn't decide.
- **Layout.** An arrival should stand in front of the way on it came by.

Of 38 turned ways on (turns well off a right angle) with an arrival within 1,500 units that the way back uses, 34 arrivals are
over 50 units nearer the strip's middle line with this sign, 1 with the other, 3 within 50. Of 32 turned action spots,
26 have their landing nearer an axis of the box with this sign, 6 with the other.

**Not checked:** whether a scale's y and z ever differ from its x on
trigger volumes, and the engine's collision function in Ghidra.

## Steps

.NET SDK 9.0.319, 2026-12-10. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/field/source/layout/collision/f_0001_003.hit --out extracted/hit`, then read the record named
   `collision_e02_002_002m` at the offsets in `LayoutRecords.cs` (0xa0-byte records from `+0x10`).
2. The flag-set position and the move before it: the session's `trail.txt`, the `move` lines around the objective
   row turning 2 to 3 and the `flags` line for `0x116a` (session folder, not committed).
3. The box frame: d = spot − centre in x and z; u = d.x cos 45° − d.z sin 45°, v = d.x sin 45° + d.z cos 45° (and the
   other sign), compared with 650.
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` writes the scaled sizes into
   `data/fields/maps/`: 63 of the 1,391 volumes, in 22 field files, change size. Of the 1,391 (scale applied), the
   first value is 100 or 200 on 306 and takes 195 distinct values, the second 418 and 188, the third 1,019 and 57
   (`grep -oh '"size": \[[^]]*\]' data/fields/maps/f_*.json` counted with `awk`).
5. `dotnet run --project tools/Metaphor.FieldWalk -c Release -- sweep --events out/sf/story-events.json`: still 9 of
   the 10 chapter 1 rows with a field walk; row 2 (`0x116a`, the volume above) is reached in 13.6 s, not 16.0.
6. The sign (2026-12-16): a throwaway Python script over `data/fields/maps/`, skipping turns with |sin 2t| < 0.15. For each
   volume with a destination it took the arrivals of the volumes and doors that lead back, put each in the box's frame
   with both signs, and compared the distance from the thin axis; for each `crossings` entry with a landing over 100
   units off, the smaller of |u| and |v|. The recorded exits: the `trail.txt` lines at the `e02_001_001m` scene.
