# A field's fixed sounds come from sound files on the placed object models, and crowd chatter from `.ght` volumes

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools
  (`tools/Metaphor.CpkExtract`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.BgmCues`), extracted files kept in
  git-ignored `extracted/`; strings in the shipped executable read as-is. Only ids, numbers, positions and the reverb room
  type (a generic preset name such as `city`) are written
- **Sources:** [`ambient-sound-files-community-check-2026-12-19.md`](../raw-sources/ambient-sound-files-community-check-2026-12-19.md),
  [`ambience-bed-table-community-check-2026-12-19.md`](../raw-sources/ambience-bed-table-community-check-2026-12-19.md),
  [`cri-acb-cue-tables-2026-12-05.md`](../raw-sources/cri-acb-cue-tables-2026-12-05.md); builds on
  [`field-door-positions-static.md`](field-door-positions-static.md), [`bgm-cue-table-static.md`](bgm-cue-table-static.md)
  and [`world-model-objects-static.md`](world-model-objects-static.md),
  [`world-model-objects-classified-static.md`](world-model-objects-classified-static.md)
- **Functions:**
  - unnamed, at 0x92e240 | 0x92e240 | .ecode | Field | known only | The `SndSetEnvByMapID` script command's handler (registered at `0x9161a7`): a map id to two `u16`s it passes on. | finding

For #2196 (the oracle plan, #1869) and #2261. The game has no table of "ambient emitters". Fixed sounds sit on **object models**:
each placed model may have a sound file beside it, and the field's scene layout says where the model stands. Crowd
chatter has its own volumes. The data is `data/fields/ambient/ambient.json` for the released fields, by
`tools/Metaphor.FieldGeometry --ambient base.cpk` (`--check` for staleness).

## Evidence

### Model sound files

`COMMON/model/field/object/asx/o_<kind>_<model>_00.asxobj` (21 files for fields; the ambient ones) and
`.../asu/...asuobj` (243; sounds an animation plays). Both: `u32` 2, row count, `0x100`, a `0x100`-byte archive
path (empty in all 264 files), then `0xb0`-byte rows; lengths fit the counts exactly. A row: node name, sound name
(`add_sound_N`) at `+0x24`, a three-float offset at `+0x50`, `3` and a `1` or `2` at `+0x70` and `+0x74`, a **cue id
at `+0x90`**, near and far distances at `+0x94` and `+0x98` (`-1` for none; 604 of 632 `asu` rows), a `u16` at
`+0x9e`. The executable names `modelSoundPlayer.cpp` and loads `COMMON/sound/fieldse.acb`; the cue ids match that
sheet (112 cues, 29 loop: length `0xFFFFFFFF`, read with `tools/Metaphor.BgmCues --acb`). The `asx` rows use ids 15, 26,
28, 29, 30, 82, 85 and others, all loops (fire, fountain, ocean, river, large fire) or one-shots; the `asu` rows are
mostly doors and levers, plus loops on a ship, torches and a water wheel. Cue names stay out of git; `AmbientCues`
holds ids and our own kinds (fire, water, machinery, creature, ship, cooking, magic, other).

### The join to the scene layout

A scene entry's kind (`+0x40`) and model (`+0x44`) name the model `o_<kind:4>_<model:3>_00`: for 4,064 of the 6,202
entries of the released fields' scenes and their prefabs, that file exists, and for each kind the best-matching model
group is the kind's own number (kinds 1, 4, 6, 7 to 12, 103, 104, 8203, 9901 by their counts). The model's position is
the entry's `+0x60`, plus the prefab offsets, as `DoorPlaces` does. That this join, and not another, is how the game
attaches the sound is `[NEEDS VERIFICATION]`: no running game was checked.

`at` is where the model stands (null for a turned or scaled prefab: counted as `unplaced`). `spot` is `at` plus the
file's offset turned by the entry's quaternion at `+0x70`; `[NEEDS VERIFICATION]`, the turn's convention and the
offset's meaning are unchecked.

**`.obj` and `.gmk` records (#2261).** Their raw type at `+0x68` is the model's group (low `u16`) and number (high
`u16`), as [`world-model-objects-classified-static.md`](world-model-objects-classified-static.md) found, so they join
the same sound files. The 79 released fields have 1,093 such records (57 files; the 1,256 of #2261 was counted on an
older list and isn't reproduced): 1,090 name a model the archive has, 1,063 a model with an `asu` file, none one with
an `asx` file. Most `asu` rows are one-shots (doors, levers), which aren't emitters, so the records add **6 looping
emitters**: machinery (one model, twice in each of two chapter-5 fields), one magic and one other loop. `from`
says what placed an emitter (`scene`, `obj`, `gmk`); a record's turn at `+0x50`, read as degrees of pitch, yaw and
roll, is `[NEEDS VERIFICATION]`.

### The ambience bed

`COMMON/init/data/resrcSndEnv.bin`: `RSND`, the row count at `+4` (588), then `0x98`-byte rows from `+0x10`; the length
fits exactly. A row: a map id at `+0` (-1 for 131 rows; a field with several map ids takes the lowest one's row, `[NEEDS VERIFICATION]`), a `u16` pair at `+4` (usually the same as `+0xc`), the
map's area and number as two `u16`s at `+0xc` (`f_<area>_<number>`), a snapshot name at `+0x18` (`Snapshot_Field_`
and a reverb room type: `CITY`, `ROOM`, `PLAIN`, `MOUNTAINS`, `STONE_ROOM`, `LARGE_HALL`, `SEWER_PIPE` and others),
then four `(flag, cue)` pairs of `i32`s at `+0x58`, -1 for none; the last pair is always empty. The cue ids are 600 to
657 and match the looping cues of `COMMON/sound/system.acb` (`tools/Metaphor.BgmCues --acb`; 493 cues), whose names
say wind, desert, forest, mountain, island, city crowd, household, hall, cave, ruins, waterway and the like; our kinds
(`AmbienceBeds`) group them, and the names stay out of git. The flags are ids such as 4474, 4471, 4520, 14889; in the
rows that have them, a flagged cue comes first and a -1 flag last (Grand Trad: the crowd, a bell variant, the crowd
again; the island: night, then noon).

Two keys agree: for 339 rows `MapData.bin` gives the map id at `+0` the field at `+0xc`, and for 57 of the 62 maps
in `data/fields/area-descriptions.json` the map id's row is the field's. For released fields they differ only for
`f_0150_001` and `f_0151_001` (a different desert or forest cue, the same kind either way), and `f_0154_005` and
`f_3020_001`, which only a map id finds. So a field takes its own row, else its map ids' (`key`: `field` or `map`).
`SndSetEnvByMapID`'s handler (read with `scripts/dev/ghidra.ps1`, Ghidra 12.2, on this build's shared project)
reads the map's `MapData.bin` row's `u16` at `+0xe`, indexes a second table of
`0x18`-byte rows, and passes the two `u16`s at its `+0x10` and `+0x12` to code in a section the disassembler can't
read, so which key the game uses, what the flags are (story or time flags) and that the first set one wins are
`[NEEDS VERIFICATION]`.

### Crowd volumes

`collision/f_<a>_<b>.ght` (`GCL`, `0xa0`-byte records like `.hit`, named `collision_gaya_NNN`) and the `GAYATBL`
table `f_<a>_<b>.ghttbl` (`0xcc`-byte rows; the volume's name at `+0x8c`, a chatter message label after it). The data
keeps each volume's centre, size (the three floats at `+0x68`, as for a `.hit`) and how many table rows name it.
The executable has a `collis-gaya` helper type and `fldGayaHit`. That a volume is where the chatter plays, its size
being a box, is `[NEEDS VERIFICATION]`.

The `.ghttbl` header holds the row count at `+8`; the 20 tables of released fields hold 931 rows, filling their
files exactly. A row's bytes before the name, across all 931: `+0x00` to `+0x07` zero, `+0x08` to `+0x13` ffff; fourteen `u16`s
at `+0x14` to `+0x2f`, `0xffff` for none, else ids such as 12540 to 12543, 4475 and 4478 (in 339 rows; ids
often come in pairs, as 4475 and 4478, 4468 and 4470); `+0x40` mostly 3 or `0xff`; two 17-byte arrays at `+0x41` and
`+0x52` whose `0xff` slots coincide (the first holds 0 to 18, the second mostly 6, 0 to 2 or 7); ffff to `+0x7b`;
then 15 bytes of 0 or 1 at `+0x7c` to `+0x8a` (`+0x83` 0, 2 or 3). The data keeps each volume's distinct `u16` ids as `flags`.
That they are flags gating the line, and what the arrays and the 0 or 1 bytes select, are `[NEEDS VERIFICATION]`.

### What isn't there

- **No time-of-day or story-flag condition** in any sound row. Gating, if any, is by what the layout places
  (`.hourtbl` and scripts) `[NEEDS VERIFICATION]`.
- **Open-air fields** (the desert, roads) have no sound files on their placed models; their sound is the bed above.
- Falloff: `near` and `far` are only the file's own; `-1` means the cue's own attenuation, unread.
  Units unchecked.
- Cues 414, 490, 491, 2040 and 2041 appear in `asu` rows but not in `fieldse.acb`; another sheet, `[NEEDS VERIFICATION]`.

## Result for the released fields (79)

`data/fields/ambient/ambient.json`, format 2: 78 fields (`f_0150_006` has nothing), 523 emitters (522 loops; 6 from
`.obj` and `.gmk` records), 250 crowd volumes, 78 beds (76 by field, 2 by map id). Chapter is from
`data/fields/area-descriptions.json`; `?` is a released field in none. Bed is the fallback cue's kind (the first
cue's when there's none); `none` is a bed row with no cues (`f_0154_006`, `f_3020_001`). Chapter 1's 18th field,
`f_0150_006`, has no entry at all:

| Chapter | Fields | Fire | Water | Machinery | Ship | Cooking | Other loop/event | Crowd volumes | Beds by kind |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 18 | 53 | 0 | 0 | 0 | 1 | 1 other, 1 event | 97 | cave 5, crowd 3, desert 3, indoor 2, wind 2, forest 1, none 1 |
| 3 | 7 | 52 | 1 | 1 | 12 | 3 | 0 | 29 | wind 4, indoor 1, indoor-crowd 1, vehicle 1 |
| 4 | 8 | 44 | 3 | 0 | 0 | 0 | 0 | 6 | wind 3, cave 3, waterway 1, none 1 |
| 5 | 4 | 126 | 13 | 4 | 0 | 0 | 0 | 0 | waterway 2, ruins 1, dungeon 1 |
| 6 | 6 | 0 | 16 | 0 | 0 | 7 | 0 | 80 | crowd 3, indoor 1, wind 1, vehicle 1 |
| 7 | 15 | 176 | 3 | 0 | 0 | 0 | 0 | 29 | vehicle 10, wind 2, island 1, indoor 1, indoor-crowd 1 |
| `?` | 21 | 0 | 0 | 0 | 0 | 5 | 1 magic | 9 | indoor 7, hall 7, wind 3, ruins 1, mountain 1, forest 1, indoor-crowd 1 |

**Open-air maps (28, `open_air`: every cue of the bed sounds outdoors):** wind 12 (`f_0150_002`, `f_0150_005`,
`f_0002_004`, `f_0031_001`, `f_0154_001`, `f_0155_001`, `f_0156_001`, `f_0156_010`, `f_0156_012`, `f_0153_001`,
`_002`, `_004`); a crowd when a flag is set, else wind, 3 (`f_0002_001` to `_003`); a crowd 3 (`f_0003_001` to
`_003`); a crowd or a bell by flag 3 (`f_0001_001` to `_003`); desert 3 (`f_0150_001`, `f_0150_004`, `f_0195_001`);
forest 2 (`f_0151_001`, `f_0157_001`); mountain 1 (`f_0153_017`); island, night or noon by flag, 1 (`f_0004_001`).

## Sound landmarks (#2259, #2260)

What the mod makes of the data above; every position, falloff and unit stays `[NEEDS VERIFICATION]` until #2196's
by-ear check, so the wording names only a kind and a rough side.

**Area descriptions.** A draft row of `data/fields/area-descriptions.json` gained a sentence where its field has
placed looping emitters (`loops` true, `at` set) of kind fire or ship, or crowd volumes, gathered on one side: the
side is the cell of a 3 by 3 grid (north is `+z`, east is `-x`, as the drafts use) over the box round the field's
areas of at least 2% of its cells (`data/fields/maps/`) that holds the most of them; spread over three or more cells
with none ahead, "throughout" or "in many places". The sentence was written by hand from those counts. 24 rows: `f_0150_002`, `f_0150_005`, `f_0011_007`, `f_0002_001` to `_004`, `f_0030_001`, `f_0031_001`,
`f_0155_002`, `f_0155_006`, `f_0003_001`, `f_0003_003`, `f_0004_001`, `f_0013_002`, `f_0005_003`, `f_0005_004`,
`f_0014_002`, `f_0015_001`, `f_0015_002`, `f_0157_004`, `f_0157_007`, `f_0157_011`, `f_0158_001`. Every row is still a
draft, so no reviewed wording changed. These rows would go over the 250-character cap, so the sentence is proposed
here for whoever next shortens them: `f_0001_001` "A crowd to the north."; `f_0001_002` "A crowd to the south-west.";
`f_0001_003` "Crowd noise throughout."; `f_0003_002` "A crowd to the south-east."; `f_0155_003` "Fires to the north,
water to the north-east."; `f_0155_005` "Fires crackle throughout."; `f_0155_007` "Fires in the middle and west."; `f_0005_001` "A crowd to the west.";
`f_0005_002` "A crowd to the north."; `f_0161_002` "Crowd noise in the middle."; `f_0161_005` "Crowd noise to the
west."; `f_0156_002` and `f_0156_015`: a few crowd volumes only, left out. `AreaDescriptionSoundsTests` holds every
sound word a description names to the data.

**Guidance.** With `field.objectiveSoundLandmarks` (testing, default off), a target within 500 units across the ground
of a placed looping fire or water emitter is named with the nearest: "Guiding to the objective, by the fire". 500 is
the mod's choice: 5 of the nearby list's 100-unit steps, wider than the report's 300 for a feature to explain a
waypoint because `at` is the model's place, not the sound's, and short enough to stay by the target. Fire and water
only: the other loop kinds (machinery, cooking, a ship, magic) are fewer and less telling. The emitters' falloff is
unread (`near` and `far` are `-1`, the cue's own), so whether 500 is in earshot is unchecked.

**Report.** `no-sound-landmark` in `data/fields/guidance-report.json` flags a released field (`released-fields.txt`)
with no placed looping emitter, no crowd volume and no bed of a source kind (crowd, indoor crowd, bell, sea, water,
waterway, fire, vehicle, volcano; wind, rooms, halls, caves, ruins, dungeons, forest, desert and mountain are general
air). 66 fields: chapter 1 12, 2 10, 3 1, 4 6, 5 0, 6 1, 7 3, 8 10, 9 6, 10 7, 11 10. By bed: wind 17, dungeon 10,
hall 8, cave 8, indoor 7, forest 5, ruins 4, desert 3, mountain 1, a bed with no cues 2, and `f_0150_006`, missing
from the ambient file.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk "model/field/object/as"`; extract
   the files into `extracted/`.
2. `tools/Metaphor.BgmCues --acb extracted/.../fieldse.acb` for the cue lengths (loops).
3. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk COMMON/init/data/resrcSndEnv.bin COMMON/sound/system.acb --out extracted/sndenv`;
   `tools/Metaphor.BgmCues --acb` on the sheet for the bed cues; read the table's rows as above.
4. `pwsh scripts/dev/ghidra.ps1 global 0x2114880` (the `SndSetEnvByMapID` string) gives the registration; the handler
   beside it is decompiled with `decompile 0x92e240`.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --ambient base.cpk`; `--check` finds the file stale.
6. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` writes the report's
   `no-sound-landmark` lines and counts (#2260).
