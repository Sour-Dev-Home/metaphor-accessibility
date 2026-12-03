# The Status page shows St to Lk with equipment; ATK, DEF and EXP to the next level come from `.text1`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`camp-status-page-opens-without-a-cursor-logged.md`](camp-status-page-opens-without-a-cursor-logged.md),
  [`equipment-tables-names-and-stats.md`](equipment-tables-names-and-stats.md) and
  [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md)
- **Functions:**
  - unnamed, at 0xba9860 | 0xba9860 | .ecode | Menus | known only | Fills a Status layout's five stat gauges, HP, MP and the ATK and DEF panel for one character. | finding
  - unnamed, at 0xba9b50 | 0xba9b50 | .ecode | Menus | known only | Fills the same layout's level and EXP-to-next gauge. | finding
  - unnamed, at 0x3e67d0 | 0x3e67d0 | .ecode | Menus | known only | A unit's stat with options: base byte, plus a `.text1` bonus unless flag 4, plus four items' bonuses unless flag 2, scaled by condition bit `0x2` unless flag 1, clamped 1..99. | finding
  - unnamed, at 0xf32390 | 0xf32390 | .ecode | Menus | known only | Calls `0x3e67d0` for a character ID and stat with flag 4. | finding
  - unnamed, at 0xc000a0 | 0xc000a0 | .ecode | Menus | known only | Sets a stat gauge: the number from its first value, the bar from both, and the gap between them. | finding
  - unnamed, at 0xf2eeb0 | 0xf2eeb0 | .ecode | Menus | known only | EXP to the next level: `0x3c8630`'s threshold less a `.text1` call's EXP; 0 at level 99. | finding
  - unnamed, at 0x3c8630 | 0x3c8630 | .ecode | Menus | known only | The next level's EXP threshold, from a `.text1` call; 0 at level 99. | finding
  - unnamed, at 0xf29b70 | 0xf29b70 | .ecode | Menus | known only | ATK for the Status panel: a `.text1` call (`0x46517d0`). | finding
  - unnamed, at 0xf2b400 | 0xf2b400 | .ecode | Menus | known only | DEF for the Status panel: a `.text1` call (`0x4649270`). | finding

For #156. The Status layout's stat panel draws each of St to Lk as the base byte plus the four equipped items' bonuses,
and the base beside it, so the number on screen is the one with equipment. ATK, DEF and the EXP still needed for the
next level are computed in `.text1` (ADR 0010), so no field holds them; the mod says the stats with equipment, the
character EXP and the conditions, and leaves ATK, DEF and EXP to next out.

## Evidence

- **Which layout.** `0xba9860` sits in `CampStatusLayout`'s code (its `vf17` is `0xba4050`), and
  `StatusDistributionPointChoice`'s `vf16`, `vf19`, `vf74` and `vf75` reach it through `0xba72a0`, `0xba2e60`,
  `0xba2bc0` and `0xba2460`, each of which calls `0xba9b50` then `0xba9860`. That `StatusMenuChoice`'s page draws
  through them too is `[NEEDS VERIFICATION]`: its calls are not in analysed code.
- **The stats.** For stat 0 to 4, `0xba9860` calls `0xc000a0(gauge, 0xf32390(id, i), UnitStat(id, i), 99, …)`.
  `0xc000a0` writes its first value as the gauge's number (`0xbd0dd0`) and draws the gap between the two. `0xf32390`
  calls `0x3e67d0` with flag 4: the byte at unit `+0x2a + i`, plus `0x3bc940`'s bonus for each `int` at unit
  `+0x1628`, `+0x162c`, `+0x1630` and `+0x1634` (signed bytes, read at `+0x14`, `+0x12`, `+0x12` or `+0xe` of the item's
  record by `ID >> 12`), times a float constant (`0x17c6258`) when bit `0x2` of unit `+0x1c` is set, clamped 1 to 99.
  The constant's value isn't read, so the mod says no stats while that bit is set.
- **ATK and DEF.** The panel's next part (`+0xad50`) takes `0xf29b70` and `0xf2b400`, which return `.text1` calls
  `0x46517d0(unit, 0, 0)` and `0x4649270(unit, 1, 0)`. Their formulas aren't readable statically.
- **EXP.** `0xba9b50` reads the level (`0xf2d470`, the `short` at unit `+0x20`); below 99 it draws a gauge from
  `0xf2eeb0` (the next level's threshold `0x3c8630` less `.text1` `0x4336f80`'s value) and `0xf2e7f0` (the gap between
  two `.text1` thresholds, `0x40b38e0`). So the page shows EXP to the next level, not the total; the mod says the total,
  the `int` at unit `+0x24` (#1092's logged note), as `<n> EXP`. That `0x4336f80` returns that same `int` is
  `[NEEDS VERIFICATION]`.
- **Not checked.** Whether a slot's empty value is an ID whose low 12 bits are 0 (the mod adds nothing for it, as the
  tables' record 0 is empty); the order the page draws conditions in; by ear, every number above.

## Steps

1. Ghidra 12.2 project built by `scripts/dev/ghidra.ps1 build` on this build.
2. `callers 0x3e6630`, `offset 0x1628`; `decompile` `0x3e67d0`, `0x3e6680`, `0x3e6a80`, `0xf32390`, `0xf2f3f0`;
   `callers 0xf32390` and `callers 0xf2f3f0` (both list `0xba9860`).
3. `decompile 0xba9860`, `0xc000a0`, `0xba9b50`, `0xf2eeb0`, `0xf2e7f0`, `0x3c8630`, `0xf29b70`, `0xf2b400`;
   `callers` of `0xba2460`, `0xba2bc0`, `0xba2e60`, `0xba72a0`; `vtable 0x2189b90` (`CampStatusLayout`).
