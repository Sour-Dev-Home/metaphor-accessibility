# A field's fixed sounds come from sound files on the placed object models, and crowd chatter from `.ght` volumes

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools
  (`tools/Metaphor.CpkExtract`, `tools/Metaphor.FieldGeometry`, `tools/Metaphor.BgmCues`), extracted files kept in
  git-ignored `extracted/`; strings in the shipped executable read as-is. Only ids, numbers and positions are written
- **Sources:** [`ambient-sound-files-community-check-2026-12-19.md`](../raw-sources/ambient-sound-files-community-check-2026-12-19.md),
  [`cri-acb-cue-tables-2026-12-05.md`](../raw-sources/cri-acb-cue-tables-2026-12-05.md); builds on
  [`field-door-positions-static.md`](field-door-positions-static.md), [`bgm-cue-table-static.md`](bgm-cue-table-static.md)
  and [`world-model-objects-static.md`](world-model-objects-static.md)
- **Functions:** none

For #2196 (the oracle plan, #1869). The game has no table of "ambient emitters". Fixed sounds sit on **object models**:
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

### Crowd volumes

`collision/f_<a>_<b>.ght` (`GCL`, `0xa0`-byte records like `.hit`, named `collision_gaya_NNN`) and the `GAYATBL`
table `f_<a>_<b>.ghttbl` (`0xcc`-byte rows; the volume's name at `+0x8c`, a chatter message label after it). The data
keeps each volume's centre, size (the three floats at `+0x68`, as for a `.hit`) and how many table rows name it.
The executable has a `collis-gaya` helper type and `fldGayaHit`. That a volume is where the chatter plays, its size
being a box, and the rows' flag bytes (probably conditions) are `[NEEDS VERIFICATION]`.

### What isn't there

- **No time-of-day or story-flag condition** in any sound row. Gating, if any, is by what the layout places
  (`.hourtbl` and scripts) `[NEEDS VERIFICATION]`.
- **Open-air fields** (the desert, roads) have no sound files on their placed models; the game's `SndSetEnvByMapID` /
  `SndPlayEnv` script functions and `COMMON/init/data/resrcSndEnv.bin` (snapshots named `Snapshot_Field_*`) suggest a
  per-map ambience bed, not a placed source `[NEEDS VERIFICATION]`.
- `.obj` and `.gmk` records (1,256 in the released fields) carry a raw type we can't join to a model, so their sounds
  are missing.
- Falloff: `near` and `far` are only the file's own; `-1` means the cue's own attenuation, unread.
  Units unchecked.
- Cues 414, 490, 491, 2040 and 2041 appear in `asu` rows but not in `fieldse.acb`; another sheet, `[NEEDS VERIFICATION]`.

## Result for the released fields (53)

176 emitters in 17 fields, 175 loops; 141 crowd volumes. Chapter is from `data/fields/area-descriptions.json`
(chapters 1, 3 and 4 only; `?` is in none):

| Chapter | Fire | Water | Machinery | Ship | Cooking | Other loop/event | Crowd volumes |
|---|---|---|---|---|---|---|---|
| 1 | 53 | 0 | 0 | 0 | 1 | 1 event | 97 |
| 3 | 52 | 1 | 1 | 12 | 3 | 0 | 29 |
| 4 | 44 | 3 | 0 | 0 | 0 | 0 | 6 |
| `?` | 0 | 0 | 0 | 0 | 5 | 0 | 9 |

Fields with a loop source: `f_0002_001`, `_002`, `_004`, `f_0030_001`, `f_0031_001`, `f_0150_002`, `f_0150_005`,
`f_0155_002`, `f_0011_001`, `f_0001_003` (10 of 53). Water is rare in released fields (a fountain, the sea in one).

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk "model/field/object/as"`; extract
   the files into `extracted/`.
2. `tools/Metaphor.BgmCues --acb extracted/.../fieldse.acb` for the cue lengths (loops).
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --ambient base.cpk`; `--check` finds the file stale.
