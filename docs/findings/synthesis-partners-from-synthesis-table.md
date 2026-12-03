# A Synthesis's partners are archetype lines, readable offline from `Synthesis.TBL`'s three slots

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline, as
  [`skill-cost-from-skill-tables.md`](skill-cost-from-skill-tables.md) did, and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-synthesis-cost-and-rows-static.md`](battle-synthesis-cost-and-rows-static.md),
  [`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md) and
  [`class-name-and-battle-item-tab-serials.md`](class-name-and-battle-item-tab-serials.md)
- **Functions:**
  - unnamed, at 0x3e71d0 | 0x3e71d0 | .ecode | Battle | known only | Matches the battle party's other members against a Synthesis record's partner slots. | finding; docs/findings/battle-synthesis-cost-and-rows-static.md
  - unnamed, at 0x3e1060 | 0x3e1060 | .ecode | Battle | known only | Returns archetype `id`'s `0x6c`-byte `Class.TBL` record at `base+0x2ebf500`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x388a10 | 0x388a10 | .ecode | Battle | known only | An archetype's line: its `Class.TBL` record's byte `+0x2`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x389840 | 0x389840 | .ecode | Battle | known only | Whether an archetype is `0x3a`, which fills any partner slot. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x389850 | 0x389850 | .ecode | Battle | known only | Whether an archetype other than `0x3a` is rank 4 (`Class.TBL` `+0x4`). | finding; [NEEDS VERIFICATION] section

For #1104. **A Synthesis needs partners by archetype line, not by character.** Each `Synthesis.TBL` record (the
Synthesis ID minus 1 its index) has three 8-byte slots from `+0x48`, one per partner: `u16 +0x0` a specific archetype,
or, when 0, `u32 +0x4` a mask of archetype lines (bit *n* is line *n*, the `ATCategoryName_<n>` label). A partner fills
a slot when its current archetype is the slot's, is in one of the mask's lines, or is archetype `0x3a`. So the camp
list's row, named by its skill (`u16 +0x0`), gives its partner lines with no memory read.

## Evidence

- **The file.** `Synthesis.TBL` is 24,480 bytes: 255 records of `0x60`, no header, 196 naming a skill. Of those, 195 use
  slot masks only, 183 with one slot and 12 with two; every mask holds three lines but record 189's, which holds all 14
  lines the table uses. The one with specific archetypes in all three slots is ID `0xbe` (record 190), which `0x3e71d0`
  handles apart (below). 131 skills appear; 127 have the same slots in every record that names them, and 4 (skills 4,
  30, 133, 780) have a one-slot and a two-slot form. No two records share both the skill and `u16 +0x2`, which runs 1
  to 58 and may be the owner's archetype (record 189's is `0x3a`) `[NEEDS VERIFICATION]`.
- **The slots.** In `0x3e71d0`, after a partner set passes the owner's requirement record (the `0x18`-byte map at
  `0x2ed2030`, [rows note](battle-synthesis-cost-and-rows-static.md)), each partner is checked against the three slots of
  `0x3e1510(id)`'s record from `+0x4c` in 8-byte steps: with a zero `u16` at `+0x48`, the slot matches when
  `1 << 0x388a10(archetype)` is in its mask; else when the partner's archetype equals that `u16`; either way also when
  `0x389840(archetype)`. Every partner must match a slot, and the matched slots' popcount must equal the record's
  partner count.
- **Archetype, not character.** The value checked is `0x3b1cc50(character ID)`, which returns the `+0x4` of the
  character's current archetype slot (unit `+0x98 + [+0x94] × 0x5c`): the archetype ID
  ([rank note](archetype-rank-slot-and-max-static.md)). `0x3b1cc50` is in `.text1` and isn't relied on beyond that.
- **The line.** `0x3e1060(id)` is `base+0x2ebf500 + id × 0x6c`. `Class.TBL` in `base.cpk` is 6,588 bytes, 61 records of
  `0x6c`: byte `+0x2` runs 0 (record 0) and 1 to 18 in blocks and `u16 +0x4` 1 to 4 within each, as `ClassName_<line>_<rank>` labels do,
  and `ATCategoryName.msg` holds 18 lines. That the table at `0x2ebf500` is `Class.TBL` is from the record size and
  that match; its loader wasn't traced, so it is `[NEEDS VERIFICATION]`. The masks use lines 1 to 10, 12, 13, 15
  and 17.
- **ID `0xbe`.** When the record is `0xbe`, `0x3e71d0` instead requires three partners for which `0x389850` holds
  (rank 4) and the owner's archetype to be `0x3a`; its slots aren't read there. The mod says no needs for it.
- **Not checked:** which record the camp list shows for a skill with two forms (the mod says both), what the screen's
  requirement panel shows, and whether `0x3a` is the protagonist's archetype, all `[NEEDS VERIFICATION]` by ear.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk COMMON/battle/table/Synthesis.TBL
   COMMON/battle/table/Class.TBL --out extracted/<dir>` (repository HEAD `dc36d2da`), then read the records as above in
   a hex viewer: records of `0x60` (Synthesis) and `0x6c` (Class).
2. In the shared Ghidra project ([how](../contributors/how-to/query-the-ghidra-project.md)), `decompile` `0x3e71d0`,
   `0x388a10`, `0x389840`, `0x389850`, `0x3e1060` and `0x3b1cc50`, and follow the slot loop as above.
