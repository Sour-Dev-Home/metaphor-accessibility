# The F2 field pause slows only four field subsystems; twenty-five others get unscaled time

- **Game build:** 548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504 (Steam build 18330018)
- **Method:** static reading of the shipped exe (ADR 0002): the shared Ghidra project's `decompile` and `global`
- **Sources:** [`field-pause-byte-setter-and-free-slot-static.md`](field-pause-byte-setter-and-free-slot-static.md),
  [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md)
- **Functions:**
  - fldScene_Idle::vf3 | 0x5f0310 | .ecode | Field | known only | The field frame: four subsystems get the frame time times the slot rates, the rest get it unscaled. | finding; docs/findings/field-pause-byte-setter-and-free-slot-static.md; [NEEDS VERIFICATION] section

For #1483. The mod's F2 pause (#955) sets slot 4's second rate to 0.0 through `0x5e6a50`. In the field frame that zeroes
the time of only four subsystems; twenty-five others, called beside them, get the frame time unscaled. With F2 open on
Sunlumeo Street, passers-by stopped animating but kept sliding, and the player could still walk, only forward. Movement
run on unscaled time, with animation following the rate `0x5e6a50` pushes to every unit, would fit both; which
subsystem moves crowds or the player, and whether turning follows the rate, is `[NEEDS VERIFICATION]`.

## Evidence

- **Scaled.** `fldScene_Idle::vf3` (`0x5f0310`) multiplies the frame time by `0x5e6570()` and `0x5e6590(-1)` and hands
  the product to `0x576410` (`world+0x30`), `0x6961d0` (`world+0x20`, the field enemies), `0x576890` (`world+0x38`) and
  `0x5f4460` (`world+0x18`), as the sources above say.
- **Unscaled.** Its other calls pass the frame time as it came in: `0x5ed050` (`world+0x28`), `0x580ec0`
  (`world+0x10`), and twenty-three managers read from globals, one call each, from `0x5f087d` to the call at
  `0x5f0a25`: `0x6b8620` (`[0x2ee7778]`), `0x6bd520` (`[0x2ee7788]`), `0x6b30f0` (`[0x2ee7790]`), `0x6d9560`
  (`[0x2ee7770]`), `0x6bce70` (`[0x2ee76f8]`), `0x6d6d80` (`[0x2ee7620]`), `0x6b59c0` (`[0x2ee76e8]`), `0x6b42a0`
  (`[0x2ee7780]`), `0x6b2e90` (`[0x2ee7798]`), `0x6cee80` (`[0x2ee7700]`), `0x6dbbc0` (`[0x2ee77a0]`), `0x6c1640`
  (`[0x2ee77c0]`), `0x6d48b0` (`[0x2ee77a8]`), `0x6b2ad0` (`[0x2ee77b0]`), `0x6efc30` (`[0x2ee77b8]`), `0x6dcf90`
  (`[0x2ee77c8]`), `0x6bc2f0` (`[0x2ee77d0]`), `0x6d7c90` (`[0x2ee77d8]`), `0x6da220` (`[0x2ee77e0]`), `0x6d3e40`
  (`[0x2ee77e8]`), a thunk to `0x6dc560` (`[0x2ee77f0]`), `0x6b3800` (`[0x2ee77f8]`) and `0x6d8680` (`[0x2ee7800]`).
- **No names.** `global` on the first sixteen pointers finds readers but no RTTI-named writer, so none is known to be
  the crowd's; the last seven weren't asked. `[0x2ee77b8]` is read by the `fldCharaAct_*` actions and the
  `fldReportJob` jobs, so it is likely a character or report service, not a crowd `[NEEDS VERIFICATION]`.
- **Not reached by the existing pause.** The pause zeroes only the scaled product above, so the slot-4 rate alone
  can't stop an update handed the unscaled time, unless that update reads the pushed rate itself
  `[NEEDS VERIFICATION]`. Stopping crowds would need its own hook on the crowd's update. Left for now: the sliding only
  looks odd. The player's walking is stopped on the input side instead (#1483: while the settings menu's block holds,
  the game gets both sticks at rest).

## Steps

1. `pwsh scripts/dev/ghidra.ps1 decompile 0x5f0310` (Ghidra 12.2, the project built for this game build): the calls
   after the `0x5e6570`/`0x5e6590` products; `disasm 0x5f0310` for the call addresses.
2. `pwsh scripts/dev/ghidra.ps1 batch <file>` with `global 0x2ee7778` and the fifteen pointers after it in the list
   above, one per line: each pointer's readers and writers.
3. Not done: naming the crowd mover takes more static reading of the twenty-five updates above, or a capture build
   that logs which of them runs while a passer-by's position changes with F2 open on Sunlumeo Street.
