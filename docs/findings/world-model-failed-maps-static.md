# Of the 231 maps the world model has no file for, 40 are only event stages, 171 nothing names, and 20 travel points lead to

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archive (CPK) offline with our read-only tool (`tools/Metaphor.FieldGeometry`),
  nothing extracted for the result; only ids, names and counts are written
- **Sources:** [`atlus-evt-ecs-format-community-2026-11-24.md`](../raw-sources/atlus-evt-ecs-format-community-2026-11-24.md)
  (the EVT object table and its `Field` type); builds on [`world-model-static.md`](world-model-static.md),
  [`field-geometry-script-exits-static.md`](field-geometry-script-exits-static.md),
  [`script-inventory-for-the-flag-graph-static.md`](script-inventory-for-the-flag-graph-static.md),
  [`travel-network-static.md`](travel-network-static.md) and
  `cutscene-scene-list-static.md` (PR #2263, not yet on `main`)
- **Functions:** none

For #2202. `field-geometry --failed-maps base.cpk` lists every map of
[`index.json`](../../data/fields/maps/index.json) with no field file, everything that loads or names it, and what that
makes it, in [`data/fields/failed-maps.json`](../../data/fields/failed-maps.json). The guidance report flags the walkable
ones (`walkable-no-file`, [guidance report](world-model-guidance-report-static.md)).

## Evidence

**Scene stages get their own status.** The 113 maps whose field has only a scene `.layout` (no `.NAV`, no layout or
object file) are `scene-stage` in the index since #2202, not `failed`; the index's format is 3. The 118 left `failed` are
117 with no file under the field's name and map 0, whose `MapData.bin` row names no field. Field files keep format 2.

**What names each map.** Five sources, each a `kind` of caller:

| Kind | Read from | What it shows |
|---|---|---|
| `script-load` | every `.cnut` under `COMMON/` and `EN/` (2,180 scripts): each call of `Func_CallField_MapID`, `SeqCallField_MapID` or a script's own wrapper of them (`DNG_G_callfield`, `DOOR_MAP_CHANGE`, ...) with the map as an integer constant (`SquirrelMapCalls.Loads`) | a field load |
| `event-stage` | every `.EVT` (783): its objects of type 3, which EvtTool names `Field`, the field `f_<+0x10>_<+0x16>` | the stage the event plays on |
| `travel` | `data/travel/*.json`, each point's map id (its table's column 11) | where the point leads |
| `quest` | `data/quests/quests.json`, any `map` or `field` in a quest | a giver, target or site |
| `person` | `data/people/placements.json`, each person's field | someone stands there |

The EVT read checks out: 781 objects are type 3, about one per timeline, and 729 of them name a field `MapData.bin` has;
the other 52 name fields it lacks (`f_0178_003` the most, 9 times).

**Use, by what names the map.**

| Use | Rule | Maps | Scene stage | No files | Groups |
|---|---|---|---|---|---|
| `cutscene-stage` | only event timelines name it | 40 | 40 | 0 | `f_0017` 25, `f_0019` 7, `f_0020` 2, `f_0050` 2, `f_0018`, `f_0255`, `f_0256`, `f_0262` |
| `never-loaded` | nothing names it | 171 | 58 | 113 | `f_025x`–`f_028x` 53, `f_017x`–`f_019x` 46, `f_0000` 18, `f_0017` 9, 44 others, and map 0 |
| `walkable-missing-geometry` | a script map call or a travel point loads it as a field | 20 | 15 | 5 | `f_0050` 15, the camps `f_1041`–`f_1044`, `f_0000_368` |
| `unknown` | only quests or people name it | 0 | | | |

**The 20 walkable ones** are all travel points; no script loads any of them with a constant map, except
`fini_0050_004`'s `post_fadein_init`, the field's own entry script, which loads map 503 (its own map):
- `f_0050_001` to `f_0050_018` (15 maps): the regions' `GoTo_ZEKKEI` viewpoints and `GoTo_village` villages, and
  intercity points. 10 of them are also the stage of a `d12_*` event (`d12_004_000` on `f_0050_017`, for one), and they
  have field entry scripts (`script/init/fini_0050_*`), though no ground. Whether the player walks there or only watches
  the event is `[NEEDS VERIFICATION]`.
- `f_1041_001` to `f_1044_001`: the camps (`*_Stop_yaei*`, Hulkenberg's follower stops and intercity points), and
  `f_0000_368`, Martyra's point to the fourth dungeon (`Martyra_GoTo_D4`). Their fields have no file at all, so what the
  game loads there is `[NEEDS VERIFICATION]`.

The travel scripts arrive through wrappers whose map is a variable (`goToTravel_PointProc` calls `ARRIVE_VILLAGE` and
`ARRIVE_DUNGEON`), so the point's map is the evidence, not a script constant. Quests 17 and 19 name `f_0050_004`,
quest 70 `f_0050_008` and quest 114 `f_0050_016`.

**By chapter.** The file places a map in the chapters of its callers: a quest's, a person's, and an event's from the
scene list (`data/scenes/scene-list.json`, PR #2263, not yet on `main`). The committed file is generated on `main`
without it, so it places only three: the walkable
villages of quests 17 (chapter 4), 70 (6) and 114 (9); regenerating after #2263 merges adds the events' chapters.
With PR #2263's scene list (head `6ef6570d`, copied in for a
one-off run, not committed):

| Chapter | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | none |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `cutscene-stage` | 1 | 2 | 2 | 1 | 1 | 4 | 7 | 5 | 4 | 1 | 3 | 20 |
| `walkable-missing-geometry` | | | | 1 | | 1 | | | 1 | | | 17 |
| `never-loaded` | | | | | | | | | | | | 171 |

A map counts once in each of its chapters. Part of that list's chapters are inferred (its `series` and `field` bases),
so these counts are `[NEEDS VERIFICATION]` where they rest on them. The travel points carry no chapter: their opening
flags are not story steps (`0x1b36` for `f_0050_017`), though the intercity ones close on story steps (`0x1193`,
`0x11ae`, `0x11c2`, `0x11d8`).

**What this doesn't rule out.** 16,599 of the scripts' map loads take the map from a variable (travel, the area menu,
dungeon wrappers), so a `never-loaded` map may still be loaded at run time; that the 171 are unused, and that a
`cutscene-stage` map is never also a field, are `[NEEDS VERIFICATION]`. The 51 `f_025x` to `f_028x` scene stages that
nothing names could be battle stages, which no read here follows: `[NEEDS VERIFICATION]`. Other engine calls that take
a map id (`SeqCallField_MapIDByNpcPos`, `SeqCallField_BgID`, `FldSetMapEntered`, `SortieMapUI_Open_MapPointByMapID`) are
not read. A script that calls a wrapper (`MAP_CHANGE`, `DNG_G_callfield`) it doesn't define itself is not followed
either: a wrapper counts only where its own script defines it. Quests are read for any `map` or `field` key at any
depth.

## Steps

.NET SDK 9.0, 2026-12-19. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all` from the repository root writes
   the index with `scene-stage` and prints `353 parsed, 22 partial, 118 failed, 113 scene-stage`.
2. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --failed-maps base.cpk` prints `read 2180 scripts
   (35517 constant map loads, 16599 with a map no static read names) and 781 event stages; wrote
   data/fields/failed-maps.json: 231 maps, 40 cutscene-stage, 171 never-loaded, 20 walkable-missing-geometry, 0 unknown`.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report` adds the 20
   `walkable-no-file` lines.
4. The chapter table: `git show 6ef6570d:data/scenes/scene-list.json > data/scenes/scene-list.json`, step 2 again,
   then count `chapters` by `use` in the file; delete the copy after.
5. The EVT check: for each `.EVT`, read the object table (count, offset, record size at `+0x30`/`+0x34`/`+0x38`) and
   count type-3 objects whose `f_<+0x10>_<+0x16>` is in the index.
