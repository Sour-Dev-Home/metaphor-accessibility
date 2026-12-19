# A field enemy's row in `f_0000_000.enmtbl` names its spawn, encounter and `AI_Data.bin` row, which holds its sight

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool
  (`tools/Metaphor.CpkExtract`), output kept in git-ignored `extracted/`; our own Reloaded-II mod reading the running
  game's memory and hooking its functions, as those community mods do (the Debug build's `capture zone` log lines);
  opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`enemy-tables-affinities-exp-drops.md`](enemy-tables-affinities-exp-drops.md) (`Enemy.TBL`,
  `EnemyAffinity.TBL`, `EnemyID.bin`, `Encount.TBL`, from `DeathChaos25/metaphor-010-templates` at `cfccaa2f…`),
  [`field-enemy-sight-zones-static.md`](field-enemy-sight-zones-static.md),
  [`field-enemy-sight-sector-angle-static.md`](field-enemy-sight-sector-angle-static.md),
  [`world-model-objects-static.md`](world-model-objects-static.md) (the `.enm` spawn records),
  [`field-nearby-unit-names-static.md`](field-nearby-unit-names-static.md) (`FldEnemyIdOf`'s `+0x3634` row)
- **Functions:**
  - EnemyParams | 0x140637ef0 | .ecode | Field | known only | The enemy's parameter row: row u32 +0xb4 of 0xb8-byte rows in the field database's table at +0x108. | docs/findings/field-enemy-sight-zones-static.md

For #2193 (the oracle plan, #1869). Every field enemy the game places has a row in one table,
`COMMON/field/source/layout/enemy/f_0000_000.enmtbl`, keyed by field and the spawn record's id in that field's `.enm`.
The row names an encounter (an `Encount.TBL` row, whose enemy ids give level, HP and affinities) and a row of
`COMMON/field/source/bin/AI_Data.bin`, whose fields 8 and 9 are the sight zone's radius and full angle in degrees. The
sight join is proven against 433 logged enemies; the encounter link is static only, and the live enemy's own encounter
row (`+0x3634`, #2211) disagrees with it in one field (see "The encounter in memory"). The data is generated into
`data/fields/field-enemies.json` for the released fields by `tools/Metaphor.FieldGeometry --field-enemies`.

## Evidence

### The placement table, `f_0000_000.enmtbl`

178,136 bytes: `ENMTBL\0\0`, a `u32` count of 4,453 at `+0x8`, a `u32` 0, then 4,453 rows of `0x28` bytes, which fill the
file exactly. 103 field ids appear (109 fields have an `.enm`).

| Offset | Type | Meaning | Confidence |
|---|---|---|---|
| `+0x00` | `u32` | flags: 0, 1, 256, 257 and four rarer values | `[NEEDS VERIFICATION]` |
| `+0x04` | `s32` | a condition word, `-1` in 3,987 rows; others read as four bytes, each `0xff` or a small number (`0xff01ffff`) | `[NEEDS VERIFICATION]` |
| `+0x08`, `+0x0a` | `s16` | field major and minor (`f_0150_001` is 150, 1) | High: the spawn join below |
| `+0x0c` | `s16` | the spawn record's id in the field's `.enm`; `-1` for 1 in 6 rows | High that it names the spawn; id rather than index rests on 2 logged enemies (below) |
| `+0x0e` | `s16` | an `Encount.TBL` row | Medium: see "The encounter" |
| `+0x10` | `s16` | a kind: 0, 21, 10, 40, 20, 41, … | `[NEEDS VERIFICATION]`; see "Who walks" |
| `+0x12` | `s16` | an `AI_Data.bin` row (0 to 92) | High: the sight join below |
| `+0x14` | `s16` | `-1`, or (127 rows) a spawn id: the row's own in 103 | `[NEEDS VERIFICATION]` |
| `+0x16` | `s16` | 180 in 3,667 rows; 0, 2, 600 | `[NEEDS VERIFICATION]`, read as respawn time only by its values |
| `+0x18` to `+0x21` | five `s16` | `-1` in nearly every row; a few hold values near 7,568 or 12,000 | not read |
| `+0x22` | `s16` | 0 in every row | not read |
| `+0x24` | `f32` | 1.0, 0.8, 0.5, 1.3, 50.0, … | `[NEEDS VERIFICATION]` |

A spawn often has several rows (`f_0153_013`: 66 spawns, 198 rows); the flags and condition words differ between them,
so they are presumably variants chosen by story progress `[NEEDS VERIFICATION]`. Rows with spawn `-1`, or a spawn id the
`.enm` hasn't, can't be placed from the files; the data lists them as `unplaced`.

### The field AI table, `AI_Data.bin`

46,204 bytes: a `u32`, then 7,140 (offset, size) `u16` pairs, each field starting where the last ends, then 17,640 bytes
of data, which the last pair ends exactly at. The sizes repeat every 51 fields (126 bytes), so it is 140 rows of 51
fields. Fields 8 and 9 (`s16`) read 1,500 and 60, 1,700 and 135, 2,000 and 360, …

### The sight join: 433 of 433

The `capture zone` lines of 23 Debug-session message logs (2026-11-30 to 2026-12-05, the maintainer's play) give each
enemy's zone 1 origin, radius and half-angle in radians. For each enemy, its first logged origin was matched to a spawn
record of the world model (`data/fields/maps`) within 1 unit across the ground; 433 enemies matched one (203 had moved
first). For every one of the 433, some `enmtbl` row of that field and spawn id names an `AI_Data.bin` row whose field 8
equals the logged radius and whose field 9 equals twice the logged angle in degrees: 433 matches, no mismatch. So:

- field 8 is the sight radius, field 9 the full angle in degrees (60 is π/6 either side, 135 is 3π/8, 360 all round);
- `+0x12` is the AI row and `+0x0c` the spawn id.

Fields 2 and 3 (360 and 250 to 1,100), 19 and 20 (radius-like and 360 or 0) and 23 (a float, 950 to 5,000) look like
the other two zones or a chase distance; none is logged, so all are `[NEEDS VERIFICATION]`. That the in-memory rows of
`EnemyParams` (`0xb8` bytes) are loaded from this file isn't followed in code `[NEEDS VERIFICATION]`.

Where a field's spawn ids don't run from 0 (349 records in 11 fields, `f_0153_012` among them), the 2 logged enemies
there matched by id, and only 1 by the record's index; the data joins by id.

### Facing

The `.enm` record's rotation Y (`+0x54`, degrees) is the enemy's facing, forward being (sin, 0, cos): for 405 of the
433 matched enemies the first logged forward was within 3° of it. The other 28 had presumably turned before their first
line.

### Who walks

There are no patrol routes in the files a field enemy reads: only `f_1063_008`'s `.enm` has `enemy_route_#` records
(7), and the `layout/spline/*.crv` curves (160) name `spline_#` with no tie to an enemy `[NEEDS VERIFICATION]`. Movement
looks like behaviour, not a path. Over the 433 matched enemies, the largest move from the spawn while the AI state was
not 30 or 31 (the stealth warning's "noticed"):

| Rows of the spawn | Logged | Median move | Moved over 50 units |
|---|---|---|---|
| kind 10, `+0x14` `-1` | 20 | 2,536 | 19 |
| kind 10, `+0x14` set | 45 | 0 | 12 |
| kind 0 | 209 | 0 | 47 |
| kind 0 and 21 | 60 | 0 | 3 |
| kind 0 and 20 | 51 | 0 | 3 |

So kind 10 with no `+0x14` presumably marks a roaming enemy, and `+0x14` an anchor that keeps it home
`[NEEDS VERIFICATION]`. How far it roams isn't read; candidate AI fields are 1 and 3 (300 to 1,100)
`[NEEDS VERIFICATION]`. Large moves in other rows may be a controller logged again after a map change.

### The encounter

`Encount.TBL` (0x1c-byte rows, `+0x8` six enemy ids) by `+0x0e`: every released field with rows names encounters of
levels 1 to 11, as the story's early fights, and most also name some of levels 14 to 35 (`f_0150_001`, `f_0150_002`,
`f_0150_004`, `f_0151_006`, `f_0151_007`, `f_0153_010`, `f_0153_014`) or 54 to 88 (`f_0151_001`, `f_0151_006`,
`f_0153_003`, `f_0153_013`), presumably variants for a later visit `[NEEDS VERIFICATION]`. 12 of the 80
encounters the released fields use are empty, and 2,513 of all 4,453 rows name an empty one
(1,113 name row 0). The link has no log behind it: no session logs which encounter a strike starts, so it stays
`[NEEDS VERIFICATION]` until one does.

### The encounter in memory

The live enemy's `u16` at `+0x3634`, which `FldEnemyIdOf` reads as a row of a `0x1c`-byte table whose `+0x8` is an
enemy id ([`field-nearby-unit-names-static.md`](field-nearby-unit-names-static.md)), has `Encount.TBL`'s row size and
enemy slots, so it is presumably the encounter row `[NEEDS VERIFICATION]` that a table pointer read in a session
would settle. The Debug build has logged it as `enemyRow` beside each field enemy since #649, and the dev trail's `area`
events list it; the battle feature's `enemies` event names each battle enemy's `Enemy.TBL` row (#1586). Joining the
13 local trail files (2026-12-05 to 2026-12-18; one is a copy of another), each `enemies` event to the `enemyRow` values
of the `area` event before it, gives 15 events in 10 sessions:

| Field | `enemyRow` before | Their `Encount.TBL` enemy ids | Battle rows | Seconds between |
|---|---|---|---|---|
| `f_0151_005` | 49 | 188, 188 | 188, 188 | 10 |
| `f_0151_003` (3 sessions) | 40, 41 | 262, 263 and 263, 262 | 512, 513, 513 | 41 to 210 |
| `f_0151_006` (2 events) | 46, 47, 53 | 158; 158, 158; 148 | 306 | 234, 450 |
| `f_0178_042` (8 events) | 252 and 1,540 to 1,564 | not in the data (unreleased field) | 49, 57, 65 or 202 | 5 to 552 |
| `f_0150_002` | 11 | not in the data | 232 | 615 |

The one event close in time matches exactly. The `f_0151_003` fights don't, but the `area` event lists every enemy in
range at the map's entry, not the one struck, and that may be a scripted fight `[NEEDS VERIFICATION]`. In `f_0151_003`
the placement table names only encounter 29, while the live enemies read 40 and 41, so `+0x0e` is not the live encounter
there `[NEEDS VERIFICATION]` in other fields. The mod's enemy weaknesses key (#2211) therefore reads the live `+0x3634`,
and in dev mode logs the nearest enemy's row beside the battle's enemies (`encounter tie:` lines) so a by-ear session
settles it. Its `match=` compares the battle's `Enemy.TBL` rows with the encounter's enemy ids as the same numbers, which
the `f_0151_005` fight bears out but `f_0151_003`'s 512 and 513 may not `[NEEDS VERIFICATION]`; the line also gives how
long before the battle the enemy was read, since a scripted battle follows the last enemy read, however old.

### What the data holds

`data/fields/field-enemies.json` (format 1, the build above, released fields only): per field, each spawn's id, name,
position, facing and variants (encounter, AI row, kind, anchor, flags, condition, respawn, scale), and the unplaced
rows; the sight of each AI row used; each encounter's enemy ids; and per enemy its level, HP and which of the ten
elements it is weak to, resists, nulls, repels or drains (`EnemyTables`, the same rows battle speech reads). For the
released fields: 17 fields with 574 spawns (15 with rows: 597 variants and 195 unplaced), 38 AI rows, 80 encounters and
44 enemies, 30 of them weak to an element. `--check` regenerates it and fails when the committed file differs, and a
unit test fails when its build isn't the world model's or it lists a field not released.

## Steps

1. `Find-MetaphorGame` (`scripts/player/MetaphorInstall.psm1`) for `METAPHOR_GAME_EXE`, the build above. .NET SDK
   9.0.319, 2026-12-18: `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk`, filtered for
   `enemy`, `field/source/bin` and `layout/spline`; then `extract base.cpk` of
   `COMMON/field/source/layout/enemy/f_0000_000.enmtbl`, `COMMON/field/source/bin/AI_Data.bin`, the four battle tables
   above, and every `layout/enemy/*.enm` and `layout/spline/*.crv`, `--out extracted/enemy`.
2. Python 3.12.10, throwaway scripts outside the repository: the `enmtbl` rows parsed and counted per column; the
   `AI_Data.bin` pairs read until one doesn't continue the last, their sizes' period found; rows joined to
   `Encount.TBL` and `Enemy.TBL` levels per field.
3. The logs: `grep -rl "capture zone"` over `message-log.txt` under the maintainer's local sessions folder (not committed),
   23 files; the first line of each enemy pointer per log with a non-zero radius, matched to the world
   model's enemy objects by x and z within 1 unit, then compared as above (radius, angle × 2 in degrees, the rotation
   Y, and the moves by state).
4. `pwsh scripts/dev/ghidra.ps1 decompile 0x637ef0` (Ghidra 12.2, JDK 25.0.5.8, the shared project of the build
   above): the row index at `+0xb4` and the `0xb8` row size, as the sight-zones finding has them.
5. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --field-enemies base.cpk` writes the data; `--check`
   compares it.
6. The encounter in memory, Python 3.12.10, 2026-12-19, a throwaway script outside the repository: every `trail.txt`
   under the maintainer's local sessions folder (not committed) read as JSON lines; for each `"why":"enemies"` event,
   the `enemyRow=` values of the last `area` event's `enemy` field before it, looked up in this data's `encounters`.
