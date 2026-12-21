# The map data holds enough to draft descriptions for the 47 released side-dungeon maps and the two ferry maps

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the committed map files in `data/fields/maps/` (from `tools/Metaphor.FieldGeometry`) and
  `data/fields/mechanisms.json`, offline. Nothing here was seen in the running game
- **Sources:** none, see Steps; builds on [`optional-side-dungeons-static.md`](optional-side-dungeons-static.md),
  [`side-dungeon-entrances-and-ends-static.md`](side-dungeon-entrances-and-ends-static.md) and
  [`chapter1-area-descriptions-after-the-first-boss-static.md`](chapter1-area-descriptions-after-the-first-boss-static.md)
- **Functions:** none

For #2423. `data/fields/area-descriptions.json` has a new section, chapter 12, with a draft for each of the 47 released
side-dungeon maps and for maps 11 and 42 (the ferry's two, released in #2440). Every row is `draft`, with no `place`
name. Sizes, ways on, counts and heights are read from the map files; none is heard.

## Evidence

Compass: north is +z and east is -x, as in the chapter 1 drafts. "Size" is the extent of the walkable areas of 500 cells
or more; "falls" and "climbs" compare the first arrival's height with the boss door's. The drafts follow each map's role:

| Role | Maps | What the draft says |
|---|---|---|
| Walk-in entrance | 245, 254, 269, 272 | 5,760 x 6,900, flat; 12 people; `w_2` across the north end loads the floor |
| Door entrance | 284, 293, 302, 308, 311, 314, 317, 329, 332, 344 | about 2,600 x 5,300, flat; 11 or 12 people; `door_0001` at the north end loads the floor |
| Stepped entrance | 359, 362, 371 | 6,920 x 8,440, six areas, 3,600 from lowest to highest; the floor's door is at the north end, a door that loads no map just behind arrival 0 |
| Open floor, no boss door | 246, 255, 270, 273 | 22,780 to 28,840 across, 33 to 39 high; `w_1` back to the entrance; 50 to 67 enemy spots |
| Floor with a boss door | 285, 294, 303, 312, 315, 318, 330, 333, 345 | 14,700 to 28,640 across; mechanism counts from `mechanisms.json`; the boss door's place and height from [the ends note](side-dungeon-entrances-and-ends-static.md) |
| Tall floor | 360, 363, 372 | about 6,900 x 8,400 in 20 or 21 areas; the boss door is 8,200 above arrival 0 |
| Floor, no placed end | 309 | its `door_0002` has no place, so the draft says no boss door is placed |
| End room | 295, 304, 310, 313, 316, 319, 331, 334, 346 (small); 361, 373 (larger, several areas) | one `door_0001` back to the floor; no arrival point on 304, 310, 313, 316, 319, 331 and 334, so those say only where the door is |
| Empty room | 248, 286 | no door, no volume that loads a map |
| Ferry maps | 11, 42 | map 11: about thirty people, four examine points, `collision_004` loads 42; map 42: `collision_000` loads 11 beside the arrival points, five enemy spots |

## Not established `[NEEDS VERIFICATION]`

- **Where a player arrives in each end room.** No script loads one ([ends note](side-dungeon-entrances-and-ends-static.md));
  the drafts describe the rooms from their map files only.
- **What the door behind arrival 0 does** on 359 (the other two, 362 and 371, are the travel vehicle's return per the
  ends note, which the drafts say as "leads back out").
- **That `dash-jump`, `drop` and `switch` counts are what a player meets**, and how the maps sound by
  ear; every direction and count is from data, by-ear checks of all 49 are still to do.
- **Section number.** The file is keyed by chapter, and these maps have no chapter of their own (quest chapters are
  unverified, [quests note](quests-and-bounties-static.md)); they sit in a section numbered 12 for now.

## Steps

1. `node` over `data/fields/maps/<field>.json` for the 47 fields in `data/fields/released-fields.txt` named `f_0170` to
   `f_0186`, plus `f_0003_004` and `f_0013_010`: bounding box of areas with 500 cells or more, arrivals, volumes and
   doors with a destination, objects by kind, and `data/fields/mechanisms.json` counts by kind.
2. `dotnet test tests/Metaphor.Features.Field.Tests --filter "FullyQualifiedName~AreaDescriptions"` for the length cap
   and the list of maps.

Also not established: `f_0184_002` has a second door that loads no map, `door_0003` (it sets `0x32ad` on interact, per the
[entrances note](optional-side-dungeons-static.md)); its draft names only the boss door. Size words: "small" under about
8,000 across, "large" to about 20,000, "vast" above; "very large" for the open fields.
