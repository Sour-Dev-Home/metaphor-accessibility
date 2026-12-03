# A person's NpcID entry and a door's link row each hold the hash of the label that names them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on [`field-units-names-exits-static.md`](field-units-names-exits-static.md),
  [`field-npc-prompt-type-static.md`](field-npc-prompt-type-static.md),
  [`field-layout-tables-name-people-and-examine-points-static.md`](field-layout-tables-name-people-and-examine-points-static.md)
  and [`title-names-voice-tutorials-static.md`](title-names-voice-tutorials-static.md)
- **Functions:**
  - fldDoorLink::vf5 | 0x591bb0 | .ecode | Field | known only | Parses a field's `.doortbl` rows, in file order, into the door link table's rows. | finding
  - fldDoorLink::vf6 | 0x592090 | .ecode | Field | known only | Builds the field's `.doortbl` path. | finding
  - fldNpcLayout::vf5 | 0x5a37f0 | .ecode | Field | known only | Parses a field's `.npctbl` rows into the people's layout table's rows. | finding
  - unnamed, at 0x699c00 | 0x699c00 | .ecode | Field | known only | A door's link row: none for -1, else row `+0x28c4` of the table at `fldDatabase+0x109b8`. | finding
  - unnamed, at 0x58ded0 | 0x58ded0 | .ecode | Field | known only | Appends a row to a database table's row list. | finding
  - unnamed, at 0x9e8820 | 0x9e8820 | .ecode | Field | known only | A person's prompt name from their NpcID index, through its CharaID entry. | finding

For #687. A person of NpcID kind 0, 6 or 7 has an NpcID index (the [units note](field-units-names-exits-static.md)'s
`0x67a650`); their `NpcID.bin` entry holds the MD5 of an `NpcName.msg` label at `+0x10`. A door's link row (`door+0x28c4`
into `fldDatabase+0x109b8`) is its `.doortbl` row, and holds the MD5 of an `AccessPointName.msg` or `MapName.msg` label
at `+0x34`: where the door leads. So the mod names both from the game's own tables, with no position match. That the
reads hold in memory is `[NEEDS VERIFICATION]`: the mod logs each unit's hash as `label=`.

## Evidence

- **NpcID entries.** All 978 non-empty hashes at `+0x10` of `NpcID.bin`'s 2,462 entries (`0x20` bytes from `+0x10`) are
  `NpcName.msg` labels; the other 1,484 are the empty string's MD5. 64 entries have a CharaID at `+0x4` and no hash
  (story characters, whom `0x9e8820` names through CharaID). Of `NpcName.msg`'s 935 English labels, 864 start
  `CharaName_NPC_`, 70 `CharaName_Npc_` and one `CharaName_` with another name.
- **Kind 0's index.** `fldNpcLayout::vf5` stores a `.npctbl` row's first `int` at `+0x1e0` of its table row and its
  prompt type at `+0x254`, the two offsets the [units note](field-units-names-exits-static.md) and the
  [prompt note](field-npc-prompt-type-static.md) read in the table at `fldDatabase+0x10950`. On map 1 (`f_0001_001`), 104
  of its 131 `.npctbl` rows have an index, 97 of them to an entry with a hash. The rows for the placements
  `KING_07_01` and `KING_07_02`, the two named people the [layout note](field-layout-tables-name-people-and-examine-points-static.md)
  matched by position, give indexes 12 and 13, whose hashes are those placements' own labels. 81 rows' hashes differ
  from their placement's name, as a spot is reused by another person in a later story phase, so a match by position
  would misname them. Kind 6 (`+0x8` of row `npc+0x3658` at `fldDatabase+0x10bb8`) is the units note's, unchecked here.
- **Doors.** `fldDoorLink::vf6` names `COMMON/field/source/layout/door/f_%04d_%03d.doortbl`. `fldDoorLink::vf5` reads its
  count at `+0x8` and `0x70`-byte rows from `+0x10`, and appends each (`0x58ded0`) to a row list, so a row's index is its
  file position. Each `0x88`-byte row gets the file's `+0x0` `int` at `+0x8`, its name at `+0x10`, the file's `+0x26` to
  `+0x45` (two MD5s) at `+0x34`, and the file's `u16` at `+0x48` at `+0x58`: the link flag `FldDoorGetLinkFlag_ED`
  reads through `0x699c00`. That the table at `fldDatabase+0x109b8` is this one rests on that `+0x58` and on `0x699680`
  reading a row's `+0xc` and `+0x10` as the loader fills them; its constructor wasn't found (medium confidence).
- **Door labels.** Across the 151 `.doortbl` files, 180 of 313 used rows have a first hash: 30 `AccessPointName_Door_*`
  (shops and buildings), the rest other `AccessPointName_*` labels (39 of them `AccessPointName_DNG_*`) and `MapName_*`
  labels (the area beyond). Of the 40 most common words, every labelled one names a place, a room or a door; the
  other rows hold the empty string's MD5. That every first hash, beyond those 40, names a place the door leads to, and
  what the second hash (`+0x44` in memory) is for, are `[NEEDS VERIFICATION]`: the mod reads the first. Map 1's three rows name its tavern, magic association and church.

## Steps

.NET SDK 9.0.319, Python 3.12.10, Ghidra 12.2 with JDK 25.0.5+8, the shared project built by
`pwsh scripts/dev/ghidra.ps1 build`, 2026-12-03; game found by `Find-MetaphorGame`.

1. `pwsh scripts/dev/ghidra.ps1 batch` with `decompile 0x699c00`, `offset 0x28c4`, `global 0x17fe8f0` (the `.doortbl`
   path string), `vtable app::fld::fldDoorLink`, `decompile 0x591bb0`, `decompile 0x58ded0`, `decompile 0x58e2f0`,
   `vtable app::fld::fldNpcLayout`, `decompile 0x5a37f0`, `decompile 0x67a5f0`, `decompile 0x9e8820`.
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` every `.doortbl` and `.npc`
   under `COMMON/field/source/layout/`, `.../npc/f_0001_001.npctbl`, `COMMON/init/data/NpcID.bin` and
   `EN/message/{NpcName,AccessPointName,MapName}.msg`, `--out extracted/<dir>`.
3. A throwaway Python script outside the repository hashed every label of the three message files, matched the hashes
   at `NpcID.bin` entry `+0x10` and `.doortbl` row `+0x26`, and followed each `.npctbl` row's first `int` into
   `NpcID.bin`.
