# The results screen's setup hands its layout a record of EXP, archetype EXP, money and MAG

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-results-rewards-static.md`](battle-results-rewards-static.md) and
  [`money-follower-rank-and-shop-static.md`](money-follower-rank-and-shop-static.md)
- **Functions:**
  - BattleResultLinesFill | 0xb257b0 | .ecode | Battle | hooked | Fills the results layout's four number lines from the rewards record. | src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/BattleResultsHook.cs
  - unnamed, at 0xb24b10 | 0xb24b10 | .ecode | Battle | known only | Resets one layout part, then tail-calls the line fill with the same record. | finding
  - unnamed, at 0xf1de90 | 0xf1de90 | .ecode | Battle | known only | The results screen's setup: works out the totals, builds the record and passes it on. | finding
  - unnamed, at 0xb1f5d0 | 0xb1f5d0 | .ecode | Battle | known only | `ResultLayout`'s constructor: four `result::Line`s at `+0x1540`, 0x1ce0 bytes each. | finding
  - unnamed, at 0xb26290 | 0xb26290 | .ecode | Battle | known only | Sets a `result::Line`'s shown number (`+0x1cd0`) and its digits. | finding
  - unnamed, at 0x3b00f0 | 0x3b00f0 | .ecode | Battle | known only | Adds an amount to the money at the game data block's `+0x22c58`, capped at 9999999. | finding
  - unnamed, at 0x3b00c0 | 0x3b00c0 | .ecode | Battle | known only | Adds an amount to the MAG at `+0x233fc`, capped at 9999999. | finding

For #1092, the four numbers a won battle's results screen shows are readable as the screen is set up, before the player
presses A: `0xf1de90` passes a rewards record to the line fill `0xb257b0` (through `0xb24b10`), whose `int`s at `+0x0`,
`+0xc`, `+0x18` and `+0x24` are the shown EXP, archetype EXP, money and MAG totals. The money and MAG ones are pinned by
code; the EXP pair's order is `[NEEDS VERIFICATION]`. The earlier note's "through protected code" was about the layouts'
part binding; this path is all in `.ecode`. Static only: when the setup runs, relative to "Victory" and the screen
appearing, is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The layout.** `ResultLayout` (vtable `0x2170828`) is built by `0xb1f5d0`, which `0xf1c6c0` calls. It holds a
  `StaticLayoutArray<result::Line, 4>` at `+0x1540` (0x1ce0 bytes each), whose four parts `ResultLayout::vf17`
  (`0xb23480`) binds to `parts_getlist_01` to `_04`. Each `result::Line` (vtable `0x216fbd8`) keeps a count-up start at
  `+0x1cc8`, its end at `+0x1ccc` and the number shown at `+0x1cd0`; `Line::vf1` (`0xb281f0`) counts `+0x1cd0` toward
  `+0x1ccc`. A line's end is the shown total.
- **The line fill.** `0xb257b0` (`ResultLayout*`, `const int*` record) first copies the record into the layout at
  `+0x20ff0` (`0xb20f60`), then gives a line to each kind whose total is non-zero, in this order: `+0x0` (picture
  `0x1404`), `+0xc` (`0x140a`), `+0x24` (`0x1405`), `+0x18` (`0x1406`). Each line's end is the kind's first `int` and its
  start the second. Its only analysed caller is `0xb24b10`'s tail jump; the other references to it are unwind data.
- **The record.** `0xf1de90` (`UUIC_Battle_Result*`, input) builds it on its stack: per kind three `int`s, the total
  with the bonus percent applied, the base, then the percent. It stores the money total at the component's `+0x40` and
  the MAG total at `+0x44`, and puts the same two at the record's `+0x18` and `+0x24`. `UUIC_Battle_Result::vf13`
  (`0xf1ee00`) state 3 passes `+0x40` to `0x3b00f0`, which adds to `+0x22c58` (money), and `+0x44` to `0x3b00c0`, which
  adds to `+0x233fc` (MAG). So `+0x18` is money and `+0x24` is MAG.
- **EXP and archetype EXP.** `+0x0` and `+0xc` are the other two. The record's `+0x0` comes from `0xf1da20`'s result in
  the branch for the protagonist, which also stores it at the component's `+0x404`. That `+0x0` is EXP and `+0xc`
  archetype EXP is from the screen's order alone (the 2026-12-01d by-ear comment on #1092: EXP 1067, archetype EXP 467,
  MAG 1559, money 444, the fill's order) `[NEEDS VERIFICATION]`; the mod's Debug log line `results screen exp=…` settles
  it in one battle.
- **When.** `0xf1de90` sets the component's state to 0 after the fill, and `vf13` moves on from there to the screen's
  states; the purse is added in state 3, after A (the 2026-12-01c session: all four land within 10 ms of A). So the fill
  comes before A. Whether it comes before or after `TurnInfoLayout`'s "Victory" animation is `[NEEDS VERIFICATION]`;
  the mod handles both. Its callers are battle code (`0x222b80`, `0x223c00`, `0x2512d0`), not read further.
- **The hook point.** `0xb257b0` is in `.ecode` with its own prologue (`--bytes 0xb257b0`), not a jump stub into
  `.text1` (ADR 0010). Its signature matches once on disk (`tools/Metaphor.SignatureCheck/battle-results-probes.json`);
  in memory `[NEEDS VERIFICATION]`.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-03; RTTI names by a byte search of the
exe for `.?AV` strings with `Result` or `Reward`.

1. `vtable` on `app::ui::UUIC_Battle_Result`, `app::ui::ResultLayout`, `app::ui::layout::result::Line`,
   `app::ui::layout::result::RewardLine`, `app::ui::layout::battle::RewardFixLine`.
2. `decompile 0xb23480`, `0xb1f5d0`, `0xb1f400`, `0xb281f0`, `0xb26290`, `0xb257b0`, `0xb24b10`, `0xf1de90`,
   `0xf1ee00`, `0x3b00f0`, `0x3b00c0`; `offset 0x1cc8`, `0x1ccc`, `0x1cd0`; `callers 0xb257b0`, `0xb24b10`,
   `0xf1de90`; `global 0x2170828`.
3. `tools/Metaphor.SignatureCheck -- --probes <exe> tools/Metaphor.SignatureCheck/battle-results-probes.json`: one
   match at rva `0xb257b0`; `--bytes` on each address above names its section.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
