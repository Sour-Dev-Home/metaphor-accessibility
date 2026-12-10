# The camp Skill list marks a battle-only skill by bit 0 of its `SkillNormal.TBL` byte `+0x2`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's data files from `base.cpk` offline, as
  [`skill-cost-from-skill-tables.md`](skill-cost-from-skill-tables.md) did
- **Sources:** [`metaphor-010-templates-tables-2026-11-17.md`](../raw-sources/metaphor-010-templates-tables-2026-11-17.md);
  follows [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md) and
  [`battle-formation-bit-skill-row-rule-static.md`](battle-formation-bit-skill-row-rule-static.md)
- **Functions:**
  - SkillUsableOutsideBattle | 0x1403d3f90 | .ecode | Menus | known only | For skill IDs 1 to 999, bit 0 of byte `+0x2` of the skill's table entry; false otherwise. | finding
  - SkillFieldUseState | 0x140f31f80 | .ecode | Menus | known only | A skill row's state outside battle: 1 when the skill can't be used outside battle, 2 when the unit can't use it now, else 0. | finding
  - SkillListRows | 0x1404bcef0 | .ecode | Menus | known only | Fills a skill list's rows, each skill ID with its state from `0xf31f80`. | finding
  - SkillCanUse | 0x1403835e0 | .ecode | Battle | known only | Whether a unit can use a skill: 1 for yes, else a refusal code (0xff HP, 0xfe MP, 0xf9 money, among others). | finding

For #159. The camp Skill list (`SkillSelectChoice@ope@ui@app`) gives each row a state from `0xf31f80`, which returns 1
for a skill whose `SkillNormal.TBL` byte `+0x2` has bit 0 clear: the template's "usable outside battle" bit. Attack
skills have it clear and healing skills set, in the shipped table. That the screen greys a state-1 row, and how it shows
state 2, are `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The row's state.** `app::ui::ope::SkillSelectChoice::vf14` (`0xdf40c0`) calls `0x4bd970`, which calls `0x4bcef0`.
  With its mode 0 (a `StaticArray<pair<datSkillID,char>,22>`, the unit's skills) and mode 2 (the same, only the IDs
  whose `char` is set), `0x4bcef0` stores each row as the skill ID and `0xf31f80(unit, &id)`. Mode 1 lists Synthesis IDs
  (a `StaticArray<datSynthesisID,196>`) and stores a fixed 2, with no check.
- **The check.** `0xf31f80` returns 1 when `0x3d3f90(id)` is false. Otherwise it returns 0 when the unit's `u16 +0x4`
  isn't 1, and else 0 or 2 by whether `0x387570(unit, id)`, which calls `0x3835e0(unit, unit, id, 0, 1, 1)`, returns 1.
  `0x3d3f90` returns false for ID 0 or over 999, else bit 0 of byte 2 of the entry `0x3e13f0(id)` returns (the
  `SkillNormal.TBL` record, [cost note](menu-values-party-unit-static.md#3-skill-cost-kind-and-usability)). A passive's
  ID is past 999, so it is state 1 too.
- **The cost refusals.** `0x3835e0` returns 1 for a usable skill. With the cost from `0x3837d0` and the type at `+0x5`:
  HP returns `0xff` when the cost reaches the unit's current HP (or passes it, with bit 0 of `+0x0` set), MP returns
  `0xfe` when it passes current MP, money `0xf9` when it passes the money held. Earlier refusals: `0xfc` (a unit flag
  `0x4000`), `0xf6` (skill `0x60` with flag `0x8d`), `0xfa` (turn icons), `0xf7` (the row rule), `0xf8` (byte `+0x29`).
  Which state-2 reasons the camp list can meet is `[NEEDS VERIFICATION]`.
- **Passive and MP, as the mod says them (#159).** The 010 template's `Skill.TBL` byte `+0x1` is "active or passive"
  ([source](../raw-sources/metaphor-010-templates-tables-2026-11-17.md)); the mod reads 1 as passive (ids 1000 and up),
  `[NEEDS VERIFICATION]` against the shipped table. An MP skill is out of MP when `+0x6` plus `+0x8` (halved by unit flag
  bit 26, quartered by bit 25, free for bit 24, at least 1) passes the unit's MP, and not when bit 4 of `+0x0` makes it a
  percent of max MP (`menu-values-party-unit-static.md`, section 3); that the unit flags are the word at unit `+0x0` and
  the rounding are `[NEEDS VERIFICATION]` by ear.
- **The table.** Bit 0 of `+0x2` across the 1,000 records of `SkillNormal.TBL`, named by matching `Skill.TBL`'s label
  hashes to `Skill_Message_1.msg`'s labels: the 658 MP records with `+0x2` = `0x2` include every `FireMagic`/`IceMagic`
  attack (battle only); the 16 MP records with `0x3` are `Recovery_01` to `_06`, `REC_ALLCOND_01`/`_02`, `MADOU_CURE_01`
  to `_06` and `MADOU_ALLCOND_01`/`_02` (heals and cures, both); `Recovery_10` and `_11` are `0x1`. Of 21 names shared
  by several records, one disagrees on bit 0: `Recovery_03` (ID 603, 18 MP, bit set) against a free copy (ID 887, bit
  clear). So a shared name takes its records with a cost, as the cost lookup does.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-09:

1. `callers 0x3e13f0`; `decompile` `0x3d45b0`, `0x3d3f90` and the other short callers that read the entry's byte 2.
2. `callers 0x3d3f90` (`0xf31f80`, `0x720e00`); `decompile 0xf31f80`, `0x387570`, `0x3e60e0`, `0x4bcef0`, `0x3835e0`.
3. `callers 0x4bcef0` (`0x4bd970`); `callers 0x4bd970` (among them `SkillSelectChoice::vf14`).
4. Sections from the exe's PE header: `.ecode` runs from `0x1000` to `0x17c0000`.

Data, offline: `tools/Metaphor.CpkExtract` `extract base.cpk COMMON/battle/table/Skill.TBL
COMMON/battle/table/SkillNormal.TBL` into `extracted/`; a throwaway Python script grouped the `0x30`-byte records by
byte `+0x2` and `+0x5`, and named them by the MD5 of each label after the `compile … Skill_Message_1.msg` record in a
local 2026-11-23 session message log, as the cost note did.
