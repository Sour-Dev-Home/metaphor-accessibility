# Metaphor 010 Editor template: the per-character level table `Growth_CHR.bin` (#1412)

- **Source:** `DeathChaos25/metaphor-010-templates` at commit `cfccaa2f4e4352d2881884b1c7d61c53661259d3`, file
  `Growth_CHR.bin.bt`, read through the GitHub REST API (`gh api .../contents/Growth_CHR.bin.bt?ref=<commit>`). No
  licence file, so nothing is copied, only field names, order and types.
- **Saved:** 2026-12-04.
- **Game build:** the source names none; checked against `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504`
  (Steam build 18330018) in [`../findings/level-exp-table-growth-chr.md`](../findings/level-exp-table-growth-chr.md).

What the template says:

- The data starts at file offset `0xB9A4` (an `FSeek`), and runs for `26136` bytes: blocks of `0x882` bytes, one per
  character.
- A block is 99 records of `0x16` bytes, one per level: character ID (`u16`, the `CharacterID` enum: 1 protagonist,
  2 Strohl, 3 Hulkenberg, 4 Heismay, 5 Junah, 6 Eupha, 7 Fidelio, 8 Basilio, 10 Grius), level (`u16`), "EXP Required"
  (`u16`), an unnamed `u16` (`field06`), then bonus HP, MP, St, Ma, En, Ag and Lk (`u16` each).

The other templates in the same repository that touch levels or stats (`Growth_MASTER.bt`: an archetype's mastery
bonus to HP, MP and St to Lk; `PCParamTable.bt`: Royal Virtue rank thresholds) hold no EXP or ATK and DEF figures.
