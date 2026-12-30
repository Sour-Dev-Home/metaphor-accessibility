# The door list missed far doors by the mod's own 60-step cut and street ends as no unit list the mod reads holds them; a shop's kind is its keeper's script

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools, as committed in
  `data/fields/maps/` and `data/people/placements.json`; our own Reloaded-II mod's logs of 2026-12-30 (mod build
  `7315b5ee`), kept locally
- **Sources:** [`field-nearby-session6-2026-11-17.md`](../raw-sources/field-nearby-session6-2026-11-17.md); builds on
  [door positions](field-door-positions-static.md),
  [script-hit exits](field-script-hit-exits-name-their-destination-static.md) and
  [people placements](people-placements-static.md)
- **Functions:** none

For #2526 and #2527. On map 2 (`f_0001_002`) the area overview listed four shop doors, and neither the inn's door nor
the three ways to the neighbouring streets.

## Evidence

### The inn's door was beyond the mod's own cut

The mod's field read keeps only units within 6,000 units (60 steps) of the player, the nearby list's longest radius
(`FieldReads.ReadList`, #931). The player stood at (-16105.8, 13993.3) for the press at 698926 ms:

| Door (`.doortbl` id) | At (x, z) | Distance | Listed |
|---|---|---|---|
| armour shop (2) | -17154.6, 14042.9 | 1,050 | yes |
| weapon shop (1) | -15021.8, 14417.3 | 1,164 | yes |
| general store (3) | -17083.7, 16631.2 | 2,814 | yes |
| magic shop (4) | -19050, 9824 | 5,101 | yes |
| inn (21) | -26042.7, 6250.8 | 12,597 | no |

The same door was read as `door-5` at (-26042.7, -2143, 6250.8) earlier in the session, from 435 and 3,967 units away,
so its unit reads as any other. That the unit lists hold every unit of the map, however far, is session 6's result for
people and chests; that a door 126 steps off is in its list too is `[NEEDS VERIFICATION]` by ear.

### The streets' ends are volumes

Map 2's ways out are three `fldScriptHit` volumes, `collision_000` and `_001` to map 1 and `_002` to map 3, with no
flags. The mod reads the enemy, person, chest and door lists (and pickups and objects), none of which holds them. The
session's log lists the same three from the archive (`field objective: f_0001_002: 3 exits`). Their boxes are up to
1,500 units wide, and 5,400 on map 1, so how near the player is goes by the box
([its size and turn](field-hit-volume-scale.md)), not its centre. A way back can start well past its exit: map 2's
`_001` puts the player down on map 1 1,604 units from the middle of the exit back.

Of the 150 exits to a map in `data/fields/maps/`, 32 have a flag that their firing sets and that shuts them. They are
story events, such as map 3's three `_e02_`, `_e04_` and `_e11_` volumes, and dungeon ways used once, so the list leaves them
out. That also leaves out `f_0030_001`'s two ways to `f_0031_001`, whose two flags each shut one and open the other.

### A shop door's kind

A town door's `.doortbl` row names the map its script loads, and the people table of that map's field names each
person's script. Of the people whose talk opens a shop, 18 have one of four shared scripts, and all 18 stand in the 17
rooms behind a town's shop door:

| Script | Rooms | Said |
|---|---|---|
| `npc_WEAPON` | `f_0011_003`, `f_0012_003`, `f_0013_003`, `f_0014_003`, `f_0015_003` | weapon shop |
| `npc_ARMOR` | `f_0011_004`, `f_0012_004`, `f_0013_004`, `f_0014_003`, `f_0015_004` | armour shop |
| `npc_GENERAL` | `f_0011_005`, `f_0012_005`, `f_0013_005`, `f_0014_005`, `f_0015_005` | general store |
| `npc_MAGIC` | `f_0011_006`, `f_0013_006`, `f_0015_006` | magic shop |

`f_0014_003` holds both of the first two, so its door says "weapon and armour shop". The door rows' own names agree
(`KING02_WEAPON01` leads to `f_0011_003`, and so on). In the session the room behind `KING02_WEAPON01` sold swords,
staffs and maces. The words are the game's own, from its tutorial on town facilities. Seven of these doors have no
position in the data, so the mod finds the row by the door's label, which it reads in memory. Inns, taverns, the church
and other shops share no such script, so they say no kind.

### Shops are small floors

The dead end said in the weapon shop was at (-114, -3) on map 22; the one on the street was at (-15055, 14389), 43 units
from the weapon shop's door. All walkable areas of each of these rooms together (16 of the 17 have any in the world
model) are 820 to 1,560 units on their longer side, so a map whose whole floor is at most 1,600 is taken as a small
room. Of the 352 fields with areas, 48 are that small. Replaying the session's fifth recording on the changed mod says neither dead end, and with only the new check taken out says both.

## Steps

1. The session's `transcript.txt`, `trail.txt` (the player's position by time) and `message-log.txt` (`door-5`,
   `sidePaths:`, `field objective:` lines).
2. Python 3.12 over `data/fields/maps/f_0001_00*.json` (`doors`, `volumes`, `arrivals`), `f_001*.json` (`areas`) and the
   `shop` rows of `data/people/placements.json`, by `talkScript`.
3. `dotnet run --project tools/Metaphor.Replay -c Release -- recording-mark-5.mrec --said`. The door list itself isn't in
   the replay: the recording holds no whole-area read.
