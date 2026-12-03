# The affinities the player knows are a bit array at G+0x237f4, bit id*9+element

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and our own Reloaded-II mod reading the running game's memory
- **Sources:** none, see Steps; builds on
  [`battle-results-rewards-static.md`](battle-results-rewards-static.md) (the data block diff probe) and
  [`battle-party-units-static.md`](battle-party-units-static.md) (the pointer `G` at `0x272e310`)
- **Functions:**
  - unnamed, at 0x3b07b0 | 0x3b07b0 | .ecode | Battle | read | Returns the known-affinity bit array, `G+0x237f4`. | finding; [NEEDS VERIFICATION] section
  - AnalyzeOpenAttribute | 0x37fd80 | .ecode | Battle | known only | Sets one enemy's known bit for one element. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x37fdc0 | 0x37fdc0 | .ecode | Battle | known only | Sets all nine of one enemy's known bits. | finding; [NEEDS VERIFICATION] section

For #255. The game keeps which affinities the player knows for each enemy in a bit array at `G+0x237f4` (`G` the
pointer at `0x272e310`): bit `id*9 + element` for an `Enemy.TBL` row id and an element from Slash (0) to Dark (8),
in 32-bit words, so Almighty has no bit. The array is 900 bytes long, since another array's bits start at
`+900` (0x384), so ids 0 to 799 fit. `Enemy.TBL` has 801 rows; whether row 800 is ever a real enemy is
`[NEEDS VERIFICATION]` (the mod reads nothing for it and falls back to its own tracking). The game sets a bit 50 to
330 ms after the mod's own tracking logs the hit, so a line said in between leaves out the element just found. Confidence: high (the static reads and five captured bits agree). That this is
exactly what the Analyse page shows is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **Static.** `0x3b07b0` loads the pointer at `0x272e310` and adds `0x237f4`. Its caller `0x37fd80`, which the
  game's script table registers as `AnalyzeOpenAttribute` (via a thunk at `0x903750`), takes `(id, element)` and
  ORs in bit `element + id*9` of that array in 32-bit words. `0x37fdc0` takes an id and sets its nine bits at once.
  `0x37fe80`, another caller, sets or clears bit n of a second array at `+900` from the same base.
- **Running game.** The Debug log of the maintainer's 2026-12-01c session (mod main `91885fd6`, the `capture data`
  diff of `G`) shows one bit set each time the mod's own tracking logged an affinity found:

  | Found (mod log) | `capture data` change | Bit from `G+0x237f4` | `id*9+element` |
  |---|---|---|---|
  | id 49 Strike | `+0x23828` `0x1ffffff>0x9ffffff` | 0x34×8+27 = 443 | 49×9+2 = 443 |
  | id 57 Strike | `+0x23834` +8 | 0x40×8+3 = 515 | 57×9+2 = 515 |
  | id 65 Strike | `+0x2383c` +0x800 | 0x48×8+11 = 587 | 65×9+2 = 587 |
  | id 49 Light | `+0x2382c` `-2048>-2047` | 0x38×8+0 = 448 | 49×9+7 = 448 |
  | id 57 Fire (no affinity) | `+0x23834` +0x10 | 0x40×8+4 = 516 | 57×9+3 = 516 |

  The Fire row had no weakness or resistance, so a bit marks the element known, whatever its affinity; the affinity
  itself comes from `Enemy.TBL`. Whether other ways of learning an affinity (informants, items) set the same bits is
  `[NEEDS VERIFICATION]`.

## Steps

1. Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`), build above, 2026-12-03: `decompile 0x903750` (a thunk to
   `0x37fd80`), `decompile 0x37fd80`, `disasm 0x3b07b0`, `callers 0x3b07b0`, `decompile 0x37fdc0`,
   `decompile 0x37fe80`.
2. The script name: the Debug log's `register name=AnalyzeOpenAttribute rva=0x903750` line, logged as the game
   registers its script calls.
3. The bits: in a Debug build with the data block probe (#1247), hit enemies with elements not yet known, and match
   each `EnemyAffinities found id=… element=…` line to the `capture data` line beside it.
