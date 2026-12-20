# Quest people's talks are named by QuestNpcLayout.bin, with each row's script and map id

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; and opening the shipped executable in a disassembler as-is (the shared
  Ghidra 12.2 project, [query-the-ghidra-project.md](../contributors/how-to/query-the-ghidra-project.md))
- **Sources:** none, see Steps; builds on
  [`field-quest-npc-layout-names-kind-1-static.md`](field-quest-npc-layout-names-kind-1-static.md) (the table's
  groups and `0x1d4`-byte records, as `0x55d5e0` reads them),
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md) (item 12) and
  [`field-navmesh-file-from-map-data.md`](field-navmesh-file-from-map-data.md) (`MapData.bin`'s rows)
- **Functions:**
  - unnamed, at 0x5b1940 | 0x5b1940 | .ecode | Field | known only | Formats an NPC script's path, `COMMON/field/source/script/npc/%s`, from a record's script name. | finding

For #1870. The 92 talk functions in the 29 numbered `npc_QUEST_<quest>_<n>` scripts, which no field's `.npctbl`
names, are named by `COMMON/init/data/QuestNpcLayout.bin`, the table the
[kind-1 note](field-quest-npc-layout-names-kind-1-static.md) decodes for names. The script name is stored whole in it,
not built at run time, which settles item 12 of the story events note. A record gives the map id the person stands on,
their name, their script and their talk functions; its group's key is the quest number. `MapData.bin` turns the map id
into the field. With it, `story-flags --events` links all 92 talk functions to a field (none stay unknown). At run time
the quest test fails a row whose map id is `0xffff` and, when its caller asks, one whose map isn't the one it checks
against ([quest givers](people-placements-static.md#quest-givers), #2249); the map ids here are read from the data (57
of 57 rows agree, below).

## Evidence

1. **The records' names and slots.** The kind-1 note gives the walk: from `+0x10`, per group a `u32` key, a `u32`
   type (`0x55d5e0` keeps its low `u16`, `0xffff` in 103 groups and 2 to 15 in 32) and a `u32` count, then that
   many `0x1d4`-byte records; 135 groups, 62 records. `0x55d5e0` also copies three strings at `+0xec`, `+0x10c` and
   `+0x12c` and walks 15 slots, 8 bytes apart, from `+0x14c`, with a byte each from `+0x1c4`. In the data they are
   the person's name (`npc_0001_002_KING_13`), the script (`npc_QUEST_002_001`), the message file (the script's
   name again in every record with a script), and talk functions (each slot empty, `-` or `talk01` to `talk06`,
   `talk10`).
2. **The key is the quest number.** In all 49 records with a numbered script, the key equals its number (`npc_QUEST_017_001`
   in group 17). The other scripts are `npc_QUEST_Arena` (groups 66, 131 and 132), `npc_QUEST_aronzo` (79),
   `npc_QUEST_ex_EDENI` (98) and `npc_0004_001_PAGAN_EDENI` (133).
3. **`+0x4` is the map id.** The record's `u16` at `+0x4`, looked up in `MapData.bin` (the `u16`s at row `+0x8` and
   `+0xa`), gives the field written in the person's name in all 57 records whose name holds one (map 2 is
   `f_0001_002` for `npc_0001_002_KING_13`; map 21 is `f_0011_002` for `npc_0011_002_INN_QUEST_01`). 4 names hold
   no field (`npc_001`), and quest 26's one record has no map (`0xffff`). No script is on two maps.
4. **Every quest script is named.** All 32 `npc_QUEST_*.cnut` scripts are in the table: the 29 numbered ones,
   `npc_QUEST_Arena` (which `f_0013_010.npctbl` names too), `npc_QUEST_aronzo` and `npc_QUEST_ex_EDENI`. It also
   names 10 scripts the archive has no `.cnut` for (such as `npc_QUEST_026_001`), and 7 records have no script.
5. **No run-time name.** The exe holds `npc_` 19 times, each followed by a letter or digit (`npc_quest_01`,
   `npc_0013_010_ARENA_100`); item 12's "bare `npc_`, 7 times" came from a pattern that stopped before digits.
   Script paths come from `COMMON/field/source/script/npc/%s` (at `0x1800928`), which `0x5b1940` formats with a
   record's name string when the record's kind is 2.
6. **The result.** `story-flags --events` on the same files, with and without `QuestNpcLayout.bin`: 52 records are
   linked (62, less 7 with no script, quest 26's with no map and 2 with no talk); `talk` events go from 250 to 348 and
   `call` from 1,155 to 1,060 (5,044 events to 5,047, as functions that were merged across scripts while unlinked
   now stay per script). Before, 85 `npc_QUEST_*` talk functions had the `call` trigger, `npc_QUEST_Arena`'s one had
   `talk`, and `*:talk04` to `*:talk06` (shared by several of them) were `call`; after, all 92 are `talk` events and
   no `*:talk04` to `*:talk06` is left.

## Steps

.NET SDK 9.0 and Ghidra 12.2 (JDK 25), 2026-12-09; `METAPHOR_GAME_EXE` set to the Steam install's exe. In Git Bash
from the repository root, with `cpk='dotnet run --project tools/Metaphor.CpkExtract -c Release -v q --'`:

1. Extract as in [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md) step 1, adding
   `COMMON/init/data/QuestNpcLayout.bin` and `COMMON/init/data/MapData.bin` to the list.
2. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events extracted/1870 --out out/sf` prints the
   events line; `out/sf/story-events.json`'s `counts.tables` has `"QuestNpcLayout.bin": 52`. Then
   `jq -r '.events[] | select(.id|test("npc_QUEST_.*:talk[0-9]+")) | "\(.trigger) \(.id|sub("#.*";""))"'
   out/sf/story-events.json | sort -u | cut -d' ' -f1 | uniq -c`. Move `QuestNpcLayout.bin` aside and run again for
   the before counts.
3. `LC_ALL=C grep -abo 'npc_' METAPHOR.exe | wc -l` and `LC_ALL=C grep -abo 'npc_[[:alnum:]]' METAPHOR.exe | wc -l`
   both give 19. `LC_ALL=C grep -abo 'COMMON/field/source/script/npc/%s' METAPHOR.exe` gives its file offset (RVA
   `0x1800928` in `.udata`).
4. In PowerShell, a `pwsh scripts/dev/ghidra.ps1 batch` file of `global 0x1800928`, `decompile 0x5b1940` and
   `decompile 0x55d5e0`.
5. Items 2 to 4 compare each record's key, script, name and map (its `MapData.bin` row) with a few lines of
   PowerShell over the two files, using the offsets above.
6. Delete `extracted/` and `out/sf` afterwards; nothing from them is committed.
