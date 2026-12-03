# An affinity is known when its bit is set, or when story flag 0x40c is on and the enemy isn't excepted

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and our own Reloaded-II mod reading the running game's memory
- **Sources:** none, see Steps; builds on
  [`analyse-known-affinities-static.md`](analyse-known-affinities-static.md) (the bit array at `G+0x237f4`),
  [`battle-party-units-static.md`](battle-party-units-static.md) (the story-flag test `0x3b0ab0`) and
  [`enemy-tables-affinities-exp-drops.md`](enemy-tables-affinities-exp-drops.md) (`Enemy.TBL`'s rows)
- **Functions:**
  - unnamed, at 0x37fa90 | 0x37fa90 | .ecode | Battle | known only | Whether an enemy id's element is known: the ability override, else the bit array. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x37faf0 | 0x37faf0 | .ecode | Battle | known only | An enemy id's nine known bits, all nine under the ability override. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x37c650 | 0x37c650 | .ecode | Battle | known only | Whether an `AbilityTable.bin` row's story flag is set. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3901a0 | 0x3901a0 | .ecode | Battle | known only | Bit 2 of an enemy's `Enemy.TBL` flags: left out of the override. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x3308b0 | 0x3308b0 | .ecode | Battle | known only | A unit's element is weak and known. | finding; [NEEDS VERIFICATION] section

For #1409. The game's "is this affinity known" test, `0x37fa90(id, element)`, answers yes for every element of an enemy
when story flag `0x40c` is set and the enemy's `Enemy.TBL` flags (`+0x0`) lack bit 2 (`0x4`); only otherwise does it
read the bit array at `G+0x237f4`. Flag `0x40c` is `AbilityTable.bin` row `0x119`'s, which is most likely the follower
ability "Unlocks Analyse data for all enemies with certain exceptions" `[NEEDS VERIFICATION]`. So the screen can show a
weakness as known while its bit is clear. Confidence: high for the static chain; that the skill list's WEAK tag uses
this test, and that the 2026-12-03 save had the flag on, are `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The override.** `0x37fa90` and `0x37faf0` (all nine bits as a mask) both start by testing `0x3901a0` and then
  `0x37c650(0, 0x119)`. If the first is 0 and the second is true, they return true and `0x1ff`; otherwise they read the
  array `0x3b07b0` returns.
- **The exceptions.** `0x3901a0` returns bit 2 of the byte `0x3e11a0` gives, `id * 100 + [0x2dff9b0]`.
  `0x3dd7b0` loads `COMMON/battle/table/Enemy.TBL` and copies 80,000 bytes of it to a new buffer stored at
  `0x2dff9b0`, so that is `Enemy.TBL`'s row `id` (rows of `0x64` = 100 bytes) and its `+0x0` flags. 112 of the 801
  rows set bit 2, all ids 403 and up; ids 48, 49, 56, 57, 64 and 65 have flags `0x2`.
- **The flag.** `0x37c650(follower, ability)` reads row `ability` of the `app::dat::Ability` singleton at `0x2ca6628`
  (rows of `0x18` bytes after a `0x10`-byte header, as its siblings `0x37c790` and `0x37cc20` index them); with
  follower 0 it skips the `+0x4` check and returns `0x3b0ab0` (the story-flag test) of the `u16` at `+0x6`.
  `0x37cc20` sets that same `+0x6` value as a bit of `G+0x22c5c`, the story flags. In `COMMON/init/data/AbilityTable.bin`
  (`ABL\0` header, 410 rows), row `0x119` holds `+0x4` = 12 and `+0x6` = `0x40c`. The English text label
  `Abilitytext_12_06_02` reads "Unlocks Analyse data for all enemies with certain exceptions."; matching it to row
  `0x119` by its 12 and its `+0xc` of 6 is `[NEEDS VERIFICATION]`.
- **The weak test.** `0x3308b0(?, unit, element)` returns bit 3 (weak) of the unit's affinity flags only when
  `0x37fa90` says the element is known; `0x3307b0` and `0xf28ef0` use `0x37fa90` the same way.
- **The session.** The 2026-12-03 by-ear session's Debug log (with `battleSkillWeak` on) has the data
  block diff `+0x23834 1341652993>1341653001` 72 ms after the mod logged Strike found on id 57: the bit for id 57's
  Strike was clear until that hit, while the screen already showed WEAK. Ids 49 and 65's words show the same. The
  override is the reading that fits both; the log's start-of-game diff is cut short, so it doesn't show flag `0x40c`.

## Steps

1. Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`), build above, 2026-12-03: `callers 0x3b07b0`, then
   `decompile` each caller (`0x37f850` to `0x37ff80`); `callers 0x37fa90`, `callers 0x37faf0`; `decompile 0x3901a0`,
   `0x3e11a0`, `0x37c650`, `0x37c4c0`, `0x37c790`, `0x37cc20`, `0x3307b0`, `0x3308b0`, `0xf28ef0`;
   `global 0x2ca6628`, `global 0x2dff9b0`; `decompile 0x3dd7b0` (the `Enemy.TBL` copy) and `decompile 0x8994a0`
   (where the Ability singleton is made).
2. `tools/Metaphor.CpkExtract` from `base.cpk`: `COMMON/init/data/AbilityTable.bin`,
   `COMMON/battle/table/Enemy.TBL`, into the git-ignored `extracted/`. Read row `0x119` at file offset
   `0x10 + 0x119 * 0x18`, and bit 2 of byte `+0x0` of every `Enemy.TBL` row.
3. The text label: grep the Debug message log for "Analyse data for all enemies" (not committed).
4. The session: grep the 2026-12-03 Debug message log for `capture data` lines naming `+0x2382x` to `+0x2383x`, beside
   the `EnemyAffinities found` lines (not committed).
