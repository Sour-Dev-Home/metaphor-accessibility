# EXP to the next level is `Growth_CHR.bin`'s next-level row less the character's EXP; ATK and DEF stay unknown

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; and opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable
- **Sources:** [`growth-chr-template-2026-12-04.md`](../raw-sources/growth-chr-template-2026-12-04.md); builds on
  [`status-page-stats-with-equipment-static.md`](status-page-stats-with-equipment-static.md)
- **Functions:**
  - unnamed, at 0xf2eeb0 | 0xf2eeb0 | .ecode | Menus | known only | EXP to the next level: `0x3c8630`'s threshold less a `.text1` call's EXP; 0 at level 99. | docs/findings/status-page-stats-with-equipment-static.md
  - unnamed, at 0x3c8630 | 0x3c8630 | .ecode | Menus | known only | The next level's EXP threshold, from `.text1` `0x40b38e0` (through the stub at `0x3b9060`); 0 when level + 1 reaches 100. | docs/findings/status-page-stats-with-equipment-static.md; finding
  - unnamed, at 0xf29b70 | 0xf29b70 | .ecode | Menus | known only | ATK for the Status panel: `.text1` `0x46517d0(unit, 0, 0)` through the stub at `0x3e5ff0`. | finding
  - unnamed, at 0xf2b400 | 0xf2b400 | .ecode | Menus | known only | DEF for the Status panel: `.text1` `0x4649270(unit, 1, 0)` through the stub at `0x3e5e40`. | finding

For #1412. `COMMON/growth/source/bin/Growth_CHR.bin` in `base.cpk` holds, per character and level, the total EXP that
level starts at, as a `u32` at row `+0x4`. The EXP to the next level the Status page draws is the next level's row less
the character's EXP (unit `+0x24`), so the mod reads the table and computes it. ATK and DEF are computed in `.text1` and
no data file or readable code gives the formula, so the mod still doesn't say them; the steps below find out.

## Evidence

- **The table.** 73660 bytes. From `0xB9A4`, 12 blocks of 99 rows of `0x16` bytes, as the template says. Every row's
  `u16` at `+0x0` is its block's character ID (1 to 8, 10, 11, 14, 15) and its `u16` at `+0x2` is 1 to 99 in order. The
  template calls the `u16` at `+0x4` "EXP Required" and `+0x6` unnamed; read together as a `u32`, they rise with the
  level in every block but 15 (all zero), from 0 at level 1. Read as the template's `u16` alone they don't rise.
- **It matches the screen.** The protagonist (ID 1), level 60, total EXP 349465, showed 15985 to next (#1412's by-ear,
  2026-12-03). Their level 60 row is 347772 and level 61 is 365450: 365450 − 349465 = 15985, and 349465 lies between
  the two. Strohl's earlier 8640 to next at level 59 needs a total of 339132, between his level 59 (330671) and 60
  (347772) rows; his total wasn't recorded, so that is consistent, not a check. Characters 2 to 6, 8 and 10 share
  thresholds from level 3 on; 7, 11 and 14 have a lower curve (level 61 at 317783).
- **The same shape in code.** `0xf2eeb0` is the threshold less the EXP, and `0xf2e7f0` (the gauge's span) is the
  difference of `.text1` `0x40b38e0` for one level and the next: a per-level threshold, as the table holds. That
  `0x40b38e0` reads this file, and that its ID is the unit number (`0xf2eeb0` passes the same number to `0x3b0eb0`,
  the unit lookup), is `[NEEDS VERIFICATION]`.
- **ATK and DEF.** `0xf29b70` and `0xf2b400` call into `.text1` (`0x46517d0` and `0x4649270`) through `.ecode` stubs
  at `0x3e5ff0` and `0x3e5e40`, which can't be hooked or read. The only other references to them are data
  (`0x2501964`, `0x2501974` for DEF; not followed). No `metaphor-010-templates` table holds an ATK or DEF total. Known
  values: the protagonist, level 60, ATK 350, DEF 468; Hulkenberg ATK 340, DEF 450 (#1412). One point per character
  can't fit a formula with weapon, armour, gear, stats and archetype all in it. `[NEEDS VERIFICATION]`

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk growth`, then
   `extract base.cpk COMMON/growth/source/bin/Growth_CHR.bin --out extracted/growth` (stored uncompressed, 73660 bytes).
2. Read it with a throwaway script, not committed: from `0xB9A4`, each `0x16`-byte row as `u16`, `u16`, `u32`; check
   the IDs and levels and that the `u32` rises; print levels 59 to 61 for each ID.
3. Ghidra 12.2 project built by `scripts/dev/ghidra.ps1 build`: `decompile` `0x3c8630`, `0xf2eeb0`, `0xf2e7f0`,
   `0xf29b70`, `0xf2b400`; `callers` `0x46517d0`, `0x4649270`, `0x40b38e0`, `0x4336f80`.

### For ATK and DEF: a Debug session with the inspector

`G` is `base+0x2ca66f0` and unit `n` sits at `G+0x228 + n × 0x16A8`
([`battle-party-units-static.md`](battle-party-units-static.md)): the protagonist (unit 1) at `base+0x2ca7fc0`,
Hulkenberg (unit 3) at `base+0x2caad10`.

1. `pwsh scripts/dev/session.ps1 run -Seconds 3600 -OptIn inspector`; load a save, open Party, Y on the protagonist.
   Note the screen's ATK, DEF, level, St to Lk, and on Equipment the weapon's Attack and the armour's and gear's Defence.
2. `pwsh scripts/dev/session.ps1 inspect 'read base+0x2ca7fc0 4096' 'read base+0x2ca8fc0 0x6a8'`, and save the output
   outside the repository. Offline, search both for the shown ATK and DEF as `u16` and `u32`. A hit means the game caches
   them: name the offset, and check it on Hulkenberg (`base+0x2caad10`, `base+0x2cabd10`).
3. If neither is found, the values are computed each time. Swap the protagonist's weapon for one with a different
   Attack, reopen the Status page and note ATK; do the same for armour and DEF; then raise St or En by a level-up
   point if one is free. The change in ATK or DEF against the change in each input gives the formula's terms.
4. Repeat step 1 for two more characters with different archetypes, to see whether the archetype adds to ATK or DEF.
