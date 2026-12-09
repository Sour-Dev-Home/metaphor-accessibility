# An archetype's affinities are `ClassAffinity.TBL`'s row at its class ID, and `ACADEMIA.bin` gives each prerequisite's rank

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`metaphor-010-templates-tables-2026-11-17.md`](../raw-sources/metaphor-010-templates-tables-2026-11-17.md)
  (`ClassAffinity.bt`); builds on [`class-id-is-class-name-position.md`](class-id-is-class-name-position.md) and
  [`archetype-description-serials-static.md`](archetype-description-serials-static.md)
- **Functions:** none

For #160 and #933. `COMMON/battle/table/ClassAffinity.TBL` in `base.cpk` holds one `0x26`-byte affinity row per class
ID, from offset 0 with no header, in the entry layout the enemy affinity table uses. `COMMON/growth/source/bin/ACADEMIA.bin`
holds a `0x28`-byte study record per archetype on the Archetype Tree: its class ID, up to three prerequisite archetypes
each with the rank it needs, and a `u32` that rises along a lineage (likely the study cost, `[NEEDS VERIFICATION]`). It
has no field for a follower's rank, the protagonist's level or a virtue, so the tree's other requirements aren't here.

## Evidence

- **`ClassAffinity.TBL`.** 2357 bytes: 62 rows of `0x26` (2356) and one trailing byte. Row 0 is all `14 00` (20, the
  plain multiplier, no flags), as the file's first bytes show, so rows start at offset 0. Each row is 19 entries of a
  multiplier byte and a flags byte, the template's layout and the one `EnemyAffinity.TBL` uses
  ([enemy tables](enemy-tables-affinities-exp-drops.md)): bit 3 weak, bit 4 resist, and so on.
- **Row = class ID.** Read with that layout, each lineage's run of rows matches its class IDs (ID = position in
  `ClassName.msg` from 1, `ClassName_<lineage>_<step>`): rows 1 to 3 (Seeker's line) are all weak to Fire and resist
  Wind; 9 to 12 (Warrior to Royal Warrior) resist Fire and are weak to Wind; 14 to 18 (Knight's line) resist Slash and
  are weak to Electric; 19 to 21 (Brawler's) resist Strike and are weak to Ice; 30 to 33 (Thief's) are weak to Electric
  and resist Dark; 47 to 49 (Masked Dancer's) resist Ice and are weak to Electric. Read one row early or late, the
  runs straddle two lines. One exception: row 13 (`ClassName_03_05`, Berserker) resists Strike only, unlike rows 9 to
  12, while its lineage number is the Warrior's. `ClassName.msg` names both ID 13 (`ClassName_03_05`) and ID 55
  (`ClassName_17_01`) "Berserker"; which one the tree shows is `[NEEDS VERIFICATION]`. That the screen's icons agree
  is `[NEEDS VERIFICATION]` by ear.
- **`ACADEMIA.bin`.** 1896 bytes: `ACADEM` and two zero bytes, a `u32` count of 47 at `+0x8`, then 47 records of `0x28`
  bytes from `+0x10` (`0x10 + 47 × 0x28` is 1896). Record 0 is all zero. In the others, `+0x0` is a class ID (1, 2, 3,
  4, … 58, each once); `+0x4`/`+0x6`, `+0x8`/`+0xa` and `+0xc`/`+0xe` are `u16` (class ID, rank) pairs, a zero class
  for none; `+0x10` is a `u32` from 500 to 40000. For example, class 2 (Magic Seeker) needs class 1 at rank 20; class 7
  (Warlock) needs 5 at 20 and 31 (Assassin) at 10; class 18 (Royal Knight) needs 16 at 20, 17 at 15 and 6 at 15;
  class 55 (Berserker, `ClassName_17_01`) needs 9 at 10, 19 at 10 and 14 at 10. Every rank is 10, 15 or 20, and the
  base archetypes of each line (1, 4, 9, 14, 19, 24, 27, 30, 35, 38, 44) need nothing. Which prerequisites the tree
  fetches as names is in [class-name serials](class-name-and-battle-item-tab-serials.md); the ranks aren't fetched.
- **No other requirement kinds.** The rest of each record (`+0x14` to `+0x27`) is zero in all 47, so the requirement
  kinds `Academy_Message_1` names ("Protagonist Level", "Follower Rank", the virtues) come from elsewhere,
  `[NEEDS VERIFICATION]`.

## Steps

`tools/Metaphor.CpkExtract` (this repository at the commit that adds this note), on the build above, 2026-12-09:

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk battle/table` lists `Class.TBL`,
   `ClassAffinity.TBL` (2357) and `ClassTrait.TBL`; `list base.cpk` with no filter shows
   `COMMON/growth/source/bin/ACADEMIA.bin` (1896).
2. `extract base.cpk COMMON/battle/table/ClassAffinity.TBL COMMON/growth/source/bin/ACADEMIA.bin --out extracted/classtables`.
3. Read `ClassAffinity.TBL` as `0x26`-byte rows from 0, entry `e` at `2e` (multiplier) and `2e + 1` (flags), and print
   each row's weak (bit 3) and resist (bit 4) elements beside `ClassName.msg`'s labels in order.
4. Read `ACADEMIA.bin`'s count at `+0x8` and its records from `+0x10` as 20 `u16`s each; print the non-zero fields.
