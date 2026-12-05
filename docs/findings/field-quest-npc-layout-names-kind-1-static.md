# A kind-1 person's NpcID index is in their fldQuestNpcLayout row (with a side survey of map 138's labels)

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output
  kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on [`field-follower-layout-names-kind-5-static.md`](field-follower-layout-names-kind-5-static.md),
  [`field-npc-kinds-objects-static.md`](field-npc-kinds-objects-static.md) and
  [`field-examine-points-name-things-to-examine.md`](field-examine-points-name-things-to-examine.md)
- **Functions:**
  - FieldQuestNpcLayoutRead | 0x55d360 | .ecode | Field | read | A kind-1 person's quest row from their group key and position; loads the `fldQuestNpcLayout` global. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/FieldGlobal.cs
  - fldQuestNpcLayout | 0x2ee73e8 | .debug | Field | read | The global holding the quest NPC layout. | finding; src/Metaphor.Hooks/FieldGlobal.cs
  - unnamed, at 0x6061ab0 | 0x6061ab0 | .text1 | Field | known only | `fldQuestNpcLayout`'s constructor: its map at `+0x20`. | finding
  - unnamed, at 0x60674e0 | 0x60674e0 | .text1 | Field | known only | Starts loading `QuestNpcLayout.bin` into it. | finding
  - unnamed, at 0x55b530 | 0x55b530 | .ecode | Field | known only | The map's find-or-insert, a jump into `.text1`; never called or hooked. | finding

For #687. A field person of kind 1 (`npc+0x3630`; the `questNpcTalbe` the [kinds note](field-npc-kinds-objects-static.md)
names) is the kind 5 case with another table: `0x67a650` returns the `int` at `+0x10` of the row
`0x55d360([npc+0x363c], [npc+0x3640])` gives. `0x55d360` looks the key `[npc+0x363c]` up in the map at `+0x20` of the
`fldQuestNpcLayout` singleton (`[0x2ee73e8]`) and returns element `[npc+0x3640]` of that key's vector, exactly as
`0x539640` does for followers. The map has the follower layout's shape, so the mod walks it the same way and names the
person by that NpcID entry as for the other kinds (its `NpcName.msg` label, else its CharaID's `CharaName.msg` one).
That the reads hold in memory, and which chapter 1 people are kind 1, are `[NEEDS VERIFICATION]`.

## Evidence

- `0x67a650` (`FldNpcGetNpcID`'s body): for kind 1, `0x55d360(*(npc+0x363c), *(npc+0x3640))`, then the `int` at the
  returned row's `+0x10`.
- `0x55d360` loads `[0x2ee73e8]` with `mov rbx,[rip+disp32]` (`48 8B 1D`) at `+0xe`, adds `0x20`, calls `0x55b530`
  with the key, checks the node's `+0x18` vector is set and not empty, and returns `[[node+0x18]] + position × 8`.
- `0x6061ab0` sets `app::fld::fldQuestNpcLayout::vftable`, a float at `+0x20`, a self-linked 0x20-byte head node at
  `+0x28` (map `+0x8`), size `0` at `+0x30`, mask `7` and bucket count `8` at `+0x50` and `+0x58`: the follower
  layout's fields at the same offsets.
- `0x536410`, the field's singleton setup, builds it (`0x298` bytes) between `0x2ee73e0` and `fldFollowerLayout`, and
  `0x60674e0` names `COMMON/init/data/QuestNpcLayout.bin` (magic `QNPCL`, 30,652 bytes, `0x87` at `+0x8`). Its record
  layout isn't decoded here.
- **Map 138** (`f_0150_002`, the Royal Army Camp). Its `.hittbl` has 32 rows, 14 of them named: 6 hold `AccessPointName.msg`
  labels (`AccessPointName_DNG_D01_05`, `_06`, `_08` on `NPC_001` to `NPC_003`, and `_07` on three `collision_*`
  volumes), which the mod already reads; the other 8 (`r_*`, `e_*`) and the 18 unnamed rows hold the empty string's MD5. Its
  `.doortbl` and `.layout` hold no MD5 of any English message label. So the 2026-12-04 session's "Door, in reach" on
  map 138 (`door-182` to `door-187`, `door-194`) is a door these two files leave unnamed; whether the field
  database's link table (`+0x109b8`, which the mod reads) names it from another file is `[NEEDS VERIFICATION]`. The seven things to
  examine there without a name sit more than 250 units from all six labelled volumes `[NEEDS VERIFICATION]`: which
  units they are needs the inspector key there.

## Steps

Ghidra 12.2 on the shared project ([query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md)),
.NET SDK 9.0, Python 3.12, 2026-12-05:

1. `pwsh scripts/dev/ghidra.ps1 decompile 0x67a650`: the kind-1 branch above.
2. `pwsh scripts/dev/ghidra.ps1 disasm 0x55d360`: the global load at `+0xe`, the `+0x20`, the vector read.
3. `pwsh scripts/dev/ghidra.ps1 global 0x2ee73e8`: written by `0x536410` and `0x535e60`, read by `0x55d360` and others.
4. `pwsh scripts/dev/ghidra.ps1 decompile 0x536410`, then `decompile 0x6061ab0` and `decompile 0x60674e0`.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- "$METAPHOR_GAME_EXE"`: `FieldQuestNpcLayoutRead`
   matches once, at `0x55d360` in `.ecode`.
6. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk` of `EN/message/**/*.msg` (not the
   event folder), `COMMON/field/source/layout/collision/f_0150_002.hit`, `.hittbl`, `layout/door/f_0150_002.doortbl`,
   `layout/f_0150_002.layout` and `COMMON/init/data/QuestNpcLayout.bin`, `--out extracted/687`. A throwaway Python
   script in the git-ignored `artifacts/` folder took the MD5 of every `@label` in those message files and matched each `.hittbl`
   row's first 16 bytes, and every 16-byte window of the `.doortbl` and `.layout`, against them.
7. The session log of 2026-12-04 (run 2) gives the map of each "Door, in reach" line and the door ids beside them.

Session check (Debug, `field.peopleNames` on): beside a quest giver, press `I`; the record's `npcKind=1` row should
carry a `label=` hash, and the nearby list should say the name the screen shows.
