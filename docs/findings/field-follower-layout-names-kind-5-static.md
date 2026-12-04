# A kind-5 person's NpcID index is in their fldFollowerLayout row, found by group key and position

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output
  kept in git-ignored `extracted/`; the live check is our own Reloaded-II mod's message log
- **Sources:** none, see Steps; builds on [`field-npc-kinds-objects-static.md`](field-npc-kinds-objects-static.md),
  [`field-units-names-exits-static.md`](field-units-names-exits-static.md) and
  [`field-people-and-door-labels-static.md`](field-people-and-door-labels-static.md)
- **Functions:**
  - FieldFollowerLayoutRead | 0x539640 | .ecode | Field | read | A kind-5 person's follower row from their group key and position; loads the `fldFollowerLayout` global. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/FieldGlobal.cs
  - fldFollowerLayout | 0x2ee73f0 | .debug | Field | read | The global holding the follower layout. | finding; src/Metaphor.Hooks/FieldGlobal.cs
  - unnamed, at 0x537850 | 0x537850 | .ecode | Field | known only | `fldFollowerLayout`'s constructor: its map at `+0x20`. | finding
  - unnamed, at 0x539820 | 0x539820 | .ecode | Field | known only | Fills the follower layout's map with `0xe0`-byte rows. | finding
  - unnamed, at 0x5d0fc60 | 0x5d0fc60 | .text1 | Field | known only | The map's find-or-insert, through the `.ecode` jump `0x536e10`; never called or hooked. | finding

For #1404. A field person of kind 5 (`npc+0x3630`; the `followTalbe` the [kinds note](field-npc-kinds-objects-static.md)
names) has no NpcID index in the unit: `0x67a650` gets it from `0x539640([npc+0x3650], [npc+0x3654])`, the row's `int`
at `+0xc`. `0x539640` looks up the group key `[npc+0x3650]` in an `unordered_map<int, vector<row*>*>` at `+0x20` of the
`fldFollowerLayout` singleton (`[0x2ee73f0]`) and returns element `[npc+0x3654]` of that group's vector. The NpcID entry
then names the person as for kinds 0, 6 and 7: the MD5 of an `NpcName.msg` label at its `+0x10`
([labels note](field-people-and-door-labels-static.md)). That the reads hold in memory, and that this label is the name
the screen shows (#1404's "Paripus Woman"), are `[NEEDS VERIFICATION]`.

**Update, 2026-12-04 (by ear, still "Person").** The Paripus Woman's NpcID entry has no label: its `+0x10` is the empty
string's MD5, which the mod reads as none. Her group 11's seven rows in `FollowerLayout.bin` all name NpcID 1922, whose
entry has model `41` (the `model=41` the session logged, so the group key is right) and CharaID `41` at `+0x4`. The
screen's name comes from that character: `CharaName.msg` has `CharaName_FO02_Cathelina_01` "Paripus Woman" beside
`CharaName_FO02_Cathelina` "Catherina", the pick by story flag the mod already makes for kind 7. So a person whose
entry has no label is now keyed by their CharaID's chosen `CharaName.msg` label. That the walk reads row 1922 in
memory, and that CharaID 41 picks "Paripus Woman" there, are `[NEEDS VERIFICATION]` by ear.

## Evidence

- `0x67a650` (`FldNpcGetNpcID`'s body) for kind 5 calls `0x539640` with the `int`s at `npc+0x3650` and `npc+0x3654` and
  returns the `int` at `+0xc` of the row it gets. `fldNpc::vf5` (`0x67b9e0`) writes both `int`s when it sets kind 5,
  then sets the model id at `npc+0x3634` from the NpcID entry that index names.
- `0x539640` loads `[0x2ee73f0]` with a `mov rcx,[rip+disp32]` at `+0x9`, adds `0x20`, and calls `0x536e10`, a jump to
  `0x5d0fc60` in `.text1`. That function is MSVC's `unordered_map` find-or-insert (its `"unordered_map/set too long"`
  error string): the bucket vector at map `+0x18`, mask at `+0x30`, list size at `+0x10`, an identity hash (key AND
  mask), nodes with next at `+0x0`, previous at `+0x8`, key `int` at `+0x10` and value at `+0x18`. `0x539640` then reads
  the node's value as a pointer to a vector (begin `+0x0`, end `+0x8`) and returns `begin[position]`, with no bounds
  check, or 0 when the vector pointer is null or the vector empty.
- The list head's offset in `0x5d0fc60` is computed from an obfuscated constant. `fldFollowerLayout`'s constructor
  `0x537850` (vtable `app::fld::fldFollowerLayout::vftable`, RTTI `.?AVfldFollowerLayout@fld@app@@`) settles it: it sets
  the float `1.0` at `+0x20`, a pointer at `+0x28` (map `+0x8`) to a newly allocated, self-linked 0x20-byte head node, size `0` at `+0x30`, the bucket
  vector at `+0x38` to `+0x48`, mask `7` at `+0x50` and bucket count `8` at `+0x58`.
- `0x539820` (paths in `followerLayout\fldFollowerLayout.cpp`) fills it: per group it allocates a `0x18`-byte vector,
  per row a `0xe0`-byte row whose `+0xc` is the source record's first `u16` (`0xffff` by default), pushes each row
  pointer onto the vector, and stores the vector at the group's node `+0x18`.
- `0x2ee73f0` is set by the field's singleton setup `0x536410` (a `0xe0`-byte object built by `0x537850`) and cleared by
  `0x535e60`.

So the mod reads the chain without calling the `.text1` function: it walks the map's list from its head (keys are
unique, so the walk finds what the bucket lookup finds), at most the list's size and 4,096 nodes, and bounds-checks the
position against the vector. It never inserts a missing key, as the game's lookup does.

## Steps

Ghidra 12.2 on the shared project ([query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md)):

1. `pwsh scripts/dev/ghidra.ps1 decompile 0x67a650`: the kind-5 branch above.
2. `pwsh scripts/dev/ghidra.ps1 disasm 0x539640`: the global load at `+0x9`, the `+0x20`, the vector read.
3. `pwsh scripts/dev/ghidra.ps1 decompile 0x5d0fc60`: the map's find-or-insert and its error string.
4. `pwsh scripts/dev/ghidra.ps1 decompile 0x537850`: the vtable and the map's fields.
5. `pwsh scripts/dev/ghidra.ps1 decompile 0x539820`: the rows and the vector stored at the node.
6. `pwsh scripts/dev/ghidra.ps1 global 0x2ee73f0`: its writers `0x536410` and `0x535e60` and readers.
7. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes "$METAPHOR_GAME_EXE" <probes file>` with
   the `FieldFollowerLayoutRead` pattern: one match, at `0x539640` in `.ecode`.
8. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk COMMON/init/data/FollowerLayout.bin
   COMMON/init/data/NpcID.bin --out extracted/follower`. `FollowerLayout.bin` (magic `FLWLYT`) holds a group count at
   `+0x8`, then from `+0x10` per group a `u16` key, a `u16` row count and that many `0xa8`-byte records, as `0x539820`
   reads them; the walk ends exactly at the file's end (88,272 bytes). Group 11's records all start with `u16` 1922.
   `NpcID.bin` entry 1922 is at `0x10 + 1922 × 0x20`: model `0x29`, CharaID `u16` `0x29` at `+0x4`, and
   `d41d8cd98f00b204e9800998ecf8427e` (the empty string's MD5) at `+0x10`.
9. The 2026-12-04 session's message log lists `CharaName.msg`'s `CharaName_FO02_Cathelina_01` as "Paripus Woman", and
   the unit as `npcKind=5 source=11 model=41 label=?`.

Session check (Debug, `field.peopleNames` on): beside a kind-5 person, press `I`; the record's `npcKind=5` row should
carry a `label=` hash, and the nearby list should say the name the screen shows. If `label=?`, the inspector's `read`
and `follow` on `[0x2ee73f0]+0x28` (the list head) and the unit's `+0x3650` and `+0x3654` show where the chain breaks;
`rtti` on `[0x2ee73f0]` should name `fldFollowerLayout`.
