# The Archetype Tree's "MAG needed" is `0xf2d4a0`'s figure: the table cost less a follower's discount

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`)
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
  (`AcademiaLearnTalk_GetNeedMag`); builds on
  [`archetype-affinities-and-study-prerequisites-tables.md`](archetype-affinities-and-study-prerequisites-tables.md) and
  [`archetype-tree-scene-and-choice-static.md`](archetype-tree-scene-and-choice-static.md)
- **Functions:**
  - unnamed, at 0xf2d4a0 | 0xf2d4a0 | .ecode | Menus | read | The MAG studying a class ID costs, discounts included, from an `int*` to the ID; 0 once studied. | finding; src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0x37d8b0 | 0x37d8b0 | .ecode | Menus | known only | The table cost scaled by a follower's study discount, rounded, doubled in one mode. | finding
  - unnamed, at 0xabb350 | 0xabb350 | .ecode | Menus | known only | The tree's requirement panel; it hands `0xf2d4a0`'s figure and the MAG held to the "MAG needed" item. | finding
  - AcademiaLearnTalk_GetNeedMag | 0x903220 | .ecode | Menus | known only | Script function returning `fclAcademiaTree +0x68`, which the scene sets from `0xf2d4a0` on a study. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding
  - unnamed, at 0x37ca20 | 0x37ca20 | .ecode | Menus | known only | An ability's effect: `u16 +0xe` of its `AbilityTable.bin` record. | finding

For #933. The by-ear report (2026-12-09, main `975bd96f`) heard the mod say `ACADEMIA.bin`'s cost while the screen
showed 75% of it: Pugilist 6900 against 9200, Magic Knight 6750 against 9000. The screen's figure is the return of
`0xf2d4a0(int* classId)`, which scales the table cost by a percentage from `GameDefine_Data.bin` when a follower's
"reduces the MAG cost of studying the <line> Lineage" ability is in effect. The mod now calls that function itself
for the focused node, on the game's thread, and says its figure. Prerequisites come whole from the `ACADEMIA.bin`
record, which already held Pugilist's Brawler 20 and Magic Knight's Knight 20 and Mage 10.

## Evidence

- **Who shows the figure.** The tree's requirement panel `0xabb350` calls `0xf2d4a0` with the node's class ID and
  hands its result, with the MAG held, to `0xac7d80`, which fills the "MAG needed" item. The scene `fclAcademiaTree`'s
  step `0x50d280` (case `0x12`, a study chosen) calls it again and stores the result at `+0x68`, which
  `AcademiaLearnTalk_GetNeedMag` (`0x903220`) returns to the script. `callers 0xf2d4a0` lists these three and one data
  reference. Its body reads only the `int` its argument points to (no write through it); its signature matches once
  in `.ecode` (`tools/Metaphor.SignatureCheck`, `archetype-tree-cursor-probes.json`).
- **What `0xf2d4a0` does.** It returns 0 when `0x3896a0(classId)` is true (likely "studied", `[NEEDS VERIFICATION]`).
  Otherwise it takes `0x37d8b0`'s figure and halves it for class 1 (Seeker), 4 (Mage) or 9 (Warrior) when flag
  `0x93a`, `0x93b` or `0x93c` is set through `0x3b0ab0`; what sets those flags is `[NEEDS VERIFICATION]`.
- **What `0x37d8b0` does.** It reads the `app::dat::Academia` singleton at `0x2ca6630` (the vtable `0x17e43f0` names the
  class; its destructor `0x37d270` shows 59 `ClassData` records of `0x60` bytes from `+0x50`) and takes the record's
  `int` at `+0x30` as the base cost. For the class's follower (`0x392b30`, an index 1 to 22) it walks the follower's
  abilities and, for each one `0x37ca60` reports in effect, reads the ability's effect with `0x37ca20`: `u16 +0xe` of
  its record in `AbilityTable.bin`. Effect 5 wins over effect 4; with either, the percentage is
  `GameDefine_Data.bin`'s entry at that key (read through `0xa26670` on `GameDefine` at `0x2ca6638`), else 100. The
  cost is then `base × percent × 0.01` (the float at `0x17c4150`), rounded half away from zero (`0.5` at `0x17c5e5c`),
  and doubled when `0x3b0a80()` returns 4; what that value is (a difficulty, perhaps) is `[NEEDS VERIFICATION]`.
- **The percentages.** `COMMON/game/define/GameDefine_Data.bin` (436 bytes) starts with a `u16` data start in `u16`
  units (`0x6e`, so byte `0xdc`) and a `u16` column count (1), then a (`u16` offset, `u16` size) pair per key from
  byte 4, which is how `0xa26670` indexes it (`(columns × key + column) × 2 + 2` `u16`s in). Key 4 is offset `0x10`,
  the `u32` 90; key 5 is offset `0x14`, the `u32` 75. So effect 4 costs 90% and effect 5 75%. The by-ear figures fit
  effect 5: 9200 × 0.75 = 6900 and 9000 × 0.75 = 6750.
- **Which abilities.** `COMMON/init/data/AbilityTable.bin` (9856 bytes): `ABL` and a `u32` count of 410 at `+0x8`,
  then 410 records of `0x18` from `+0x10`. `u16 +0x4` is a follower number, `u16 +0xc` a kind and `u16 +0xe` the
  effect. Each follower that has a lineage has one record of kind 2 with effect 4 and one with effect 5 (follower 1:
  records 6 and 17; follower 3: 31 and 33). `Ability_Message_2.msg` has two texts per lineage, "Reduces the MAG cost
  of studying the <line> Lineage" (`Abilitytext_<nn>_03_01`) and "Significantly reduces …" (`Abilitytext_<nn>_06_0x`),
  so effect 4 is likely the first and effect 5 the second; that pairing is inferred, `[NEEDS VERIFICATION]`.
- **The cost in the file and in memory.** `ACADEMIA.bin`'s record keeps the cost at `+0x10`; the loaded `ClassData`
  keeps it at `+0x30` of `0x60` bytes. The same values match by class (Pugilist 9200, Magic Knight 9000), so the loader
  widens the record. Its code isn't in analysed code (the singleton's writer isn't found by `global 0x2ca6630`).
- **Prerequisites.** The `ACADEMIA.bin` records (dumped as in the affinities note, step 4) give class 20 (Pugilist)
  Brawler (19) at 20, and class 15 (Magic Knight) Knight (14) at 20 and Mage (4) at 10, as the screen showed. The mod
  had named only the archetypes the tree fetched with flags 9 after `System_Academy_02`; the by-ear session heard none
  for these two. Why the tree fetched no names for them is `[NEEDS VERIFICATION]`; the mod no longer depends on it.

## Steps

Ghidra 12.2 project of the build above, through `scripts/dev/ghidra.ps1` (2026-12-10):

1. `AcademiaLearnTalk_GetNeedMag` is at `0x903220` in the raw source's list. `decompile 0x903220`: it returns the
   tree scene's `+0x68`. `offset 0x68` on the scene's callees finds the write in `0x50d280`, after a call to `0xf2d4a0`.
2. `decompile 0xf2d4a0`, `decompile 0x37d8b0`, `decompile 0x37ca20`, `decompile 0x392b30`, `decompile 0xa26670`;
   `callers 0xf2d4a0` gives `0xabb350`, `0x50a5b0` and `0x50d280`. `rtti 0x37d0d8` names `app::dat::Academia`;
   `global 0x2ca6638` lists `app::dat::GameDefine::vf2` among its readers.
3. Read the floats at `0x17c4150` (0.01) and `0x17c5e5c` (0.5) from the exe file's `.udata` section.
4. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/init/data/AbilityTable.bin COMMON/game/define/GameDefine_Data.bin --out extracted/classtables` (with
   `METAPHOR_GAME_EXE` set); read `GameDefine_Data.bin` as above and `AbilityTable.bin` as 12 `u16`s per record.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -v q -- --probes <game exe>
   tools/Metaphor.SignatureCheck/archetype-tree-cursor-probes.json`: `ArchetypeStudyCost: 1 match at rva 0xf2d4a0`.
