# The geometry tool reads 353 of the 606 maps in `MapData.bin` whole and 21 in part; the other 232 have no field files of their own

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.FieldGeometry`,
  `tools/Metaphor.CpkExtract list`), nothing extracted; only derived numbers, ids and names are written
- **Sources:** none, see Steps; builds on
  [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md),
  [`field-navmesh-file-from-map-data.md`](field-navmesh-file-from-map-data.md) and
  [`field-geometry-script-exits-static.md`](field-geometry-script-exits-static.md)
- **Functions:** none

For #1869 (Oracle 1). `field-geometry base.cpk --all` walks every row of `MapData.bin`, builds each field it names
once, and writes [`data/fields/maps/`](../../data/fields/maps/index.json): a file per field in the shape
`chapter1-geometry.json` had (a `fields` list of one, so its readers need no change), each led by `"format": 1` and the
game build, plus `index.json`, a line per map id with its field, a status and the reasons. The chapter file is gone;
`data/fields/released-fields.txt` names the fields `Metaphor.Core` embeds.

## Evidence

**Status by map.**

| Status | Maps | Reason |
|---|---|---|
| parsed | 353 | |
| partial | 20 | no `.NAV` (`f_0001_004`, `f_0030_004`, `f_0032_001` to `f_0042_001`, `f_1040_001`, `f_1063_00x`) |
| partial | 1 | `.NAV` triangle mesh unparsed (`f_1063_008`; its cells parse) |
| scene-stage (failed before #2202) | 113 | no `.NAV` or layout files, only a scene `.layout` |
| failed | 118 | no files at all under the field's name |
| failed | 1 | `MapData.bin` names no field for the map |

Each map names its own field here: 606 maps name 605 fields, so the index is a line per map and a file per field.

The table, the sizes and the comparison with the chapter file below are format 1's. Format 2 (#1869 item 2,
[`world-model-objects-static.md`](world-model-objects-static.md)) adds an `objects` list to each field file, and the
object files count as usable: `f_1063_007`, which has only an `.enm`, moved from failed (no files) to partial (no
`.NAV`), so the maps are 353 parsed, 22 partial and 231 failed (117 of them with no files), in 375 field files. Since #2202
(index format 3) the 113 with only a scene `.layout` are `scene-stage`, leaving 118 failed.

Since #2054 a field with action spots also has a `crossings` list: each spot's centre, size and turn, where it lands, its
kind and flag, and the areas at both ends ([action spots](field-action-spots-join-areas-static.md)). Only those
26 field files changed, so the format number stays 2.

A volume's `size` is its full extent with the `.hit` record's scale already applied: across, ground depth, height. Up
to #1871 it was the record's size alone, so scaled volumes came out too small
([`field-hit-volume-scale.md`](field-hit-volume-scale.md)). The format number stays 2: the shape is the same.

- **parsed:** the `.NAV` and each of the files the geometry is built from that the field has (`.hit`, `.hittbl`,
  field script, `.pos`, `.doortbl`, door script, scene `.layout`) were read and parse. The prefabs a scene names aren't
  checked; since format 2 the object files (`.npc`, `.npctbl`, `.enm`, `.tbx`, `.gps`, `.obj`, `.gmk`) are.
- **partial:** at least one usable file, but a `.NAV` that is missing or doesn't fully parse. None of the 374 has a
  packed or oversized file, or a layout file that doesn't parse.
- **failed:** no usable file: no file under the field's name (117), or no field (map 0).
- **scene-stage** (since #2202, index format 3): only a scene `.layout`. `f_0017_001`, one of the 113, has only
  `layout/f_0017_001.layout`, its `layout_old/` copy and a 176-byte `culling/` `.hit` in the archive. What
  loads each of the 231 maps with no file (40 only event stages, 171 nothing names, 20 travel points lead to) is in
  [failed maps](world-model-failed-maps-static.md) and `data/fields/failed-maps.json`.

**The released chapter is unchanged.** The 26 fields `chapter1-geometry.json` held at `main` `ab0fa3ad` come out of the
one pass with the same gaps, map ids and doors: `ShippedFieldLinksTests` hashes what `FieldLinks` reads for every map
id, and the hash is the one the chapter file gave. Compared as JSON, each of the 26 fields' entries equals the chapter file's.

**Size.** The 374 field files and the index come to 4.7 MB (the largest field, `f_0004_001`, 175 KB; the index
53 KB), against 325 KB for the chapter file. The release ships only the released chapters' fields: `Metaphor.Core.csproj` embeds the files
`released-fields.txt` lists (26, as before), so a later chapter ships by adding its fields to that list. The rest stays
in the repository for the tools and the checks.

## Steps

.NET SDK 9.0.319, 2026-12-09. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` from the repository root (about
   5 minutes); it prints a line per field to stderr and the count by status.
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk f_0017_001` for a failed field: only
   `layout/f_0017_001.layout`, `layout_old/` and `culling/f_0017_001.hit` are listed.
3. `dotnet test tests/Metaphor.Core.Tests --filter ShippedFieldLinksTests`, once on `main` with the chapter file (the
   hash) and once on this branch.
