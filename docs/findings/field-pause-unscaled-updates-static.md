# The F2 field pause slows only four field subsystems; twenty-five others get unscaled time

- **Game build:** 548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504 (Steam build 18330018)
- **Method:** static reading of the shipped exe (ADR 0002): the shared Ghidra project's `decompile` and `global`
- **Sources:** [`field-pause-byte-setter-and-free-slot-static.md`](field-pause-byte-setter-and-free-slot-static.md),
  [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md),
  [`field-units-names-exits-static.md`](field-units-names-exits-static.md)
- **Functions:**
  - fldScene_Idle::vf3 | 0x5f0310 | .ecode | Field | known only | The field frame: four subsystems get the frame time times the slot rates, the rest get it unscaled. | finding; docs/findings/field-pause-byte-setter-and-free-slot-static.md; [NEEDS VERIFICATION] section
  - fldMobGenerator::vf4 | 0x6ad7d0 | .ecode | Field | known only | Spawns passers-by on a timer: `0x3760`-byte units pushed onto the unit manager's list at `+0x98`. | finding
  - fldCharaCtrl_Npc::vf4 | 0x676990 | .ecode | Field | known only | An NPC's controller: runs the script AI's "StandardUpdate", then reads its navigation agent's velocity. | finding
  - unnamed, at 0x1011b90 | 0x1011b90 | .ecode | Field | known only | The field navigation object's frame update: steps its crowd with the caller's frame time, not the slot rates. | finding
  - FieldCrowdStep | 0x13f6990 | .ecode | Field | hooked | The crowd wrapper's step: `0x15541a0` on `+0xf8`, then `0x154d0c0` on the crowd at `+0x140`, with one time. | finding; src/Metaphor.Hooks/FieldCrowdStepHook.cs
  - unnamed, at 0x154d0c0 | 0x154d0c0 | .ecode | Field | known only | Likely Detour's `dtCrowd::update(dt, debug)`: what moves the crowd's agents. | finding; [NEEDS VERIFICATION] name
  - unnamed, at 0x2ee76d0 | 0x2ee76d0 | .debug | Field | known only | The field navigation object; its crowd wrapper at `+0x90`, its flags at `+0x1c`. | finding

For #1483. The mod's F2 pause (#955) sets slot 4's second rate to 0.0 through `0x5e6a50`. In the field frame that zeroes
the time of only four subsystems; twenty-five others, called beside them, get the frame time unscaled. With F2 open on
Sunlumeo Street, passers-by stopped animating but kept sliding, and the player could still walk, only forward. Movement
run on unscaled time, with animation following the rate `0x5e6a50` pushes to every unit, would fit both; which
subsystem moves crowds or the player, and whether turning follows the rate, is `[NEEDS VERIFICATION]`.

The best candidate for the crowd ([below](#the-crowds-navigation-step)): the field's Detour-style navigation crowd,
stepped by `0x1011b90` outside the field frame with unscaled time. That a walking passer-by copies its place from
that crowd, and how the mod holds it, is in
[`field-crowd-step-moves-passers-by-static.md`](field-crowd-step-moves-passers-by-static.md).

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
- **Not reached by the existing pause.** The pause zeroes only the scaled product above, so the slot-4 rate alone can't
  stop an update handed the unscaled time, unless that update reads the pushed rate itself `[NEEDS VERIFICATION]`.
  Stopping crowds needs their own step held ([below](#the-crowds-navigation-step)). The mod now does that
  ([note](field-crowd-step-moves-passers-by-static.md)). The player's walking is stopped on the input side instead
  (#1483: while the settings menu's block holds, the game gets both sticks at rest).

## The crowd's navigation step

- **Passers-by are units the pause reaches.** `fldMobGenerator::vf4` (`0x6ad7d0`) spawns a `0x3760`-byte unit on a
  timer, calls its `vf+0x28` with creation flags (`fldNpc::vf5`, `0x67b9e0`, sits in that slot) and pushes it onto the
  unit manager's list at `M+0x98` ([manager](field-units-names-exits-static.md)). `0x6961d0` calls every list's units
  with the scaled time, so their own updates (`fldNpc::vf3` `0x67d020`, `fldChara::vf4` `0x644580`) get 0 under the
  pause. That the passers-by on Sunlumeo Street are these units is `[NEEDS VERIFICATION]`.
- **Each has a navigation agent.** `fldCharaCtrl_Npc::vf4` (`0x676990`) and `0x66df60` read a handle at unit `+0x9b8`:
  wrapper `+0x10`, active byte `+0x18`, agent index `+0x1c`. `0x13f2220` reads the agent's `+0x1a0` and `0x13f21a0` its
  `+0x1d0`, three floats each, through `0x154c600`: agent = `[crowd+0x8] + index × 0x270`, count at `[crowd]`, crowd =
  `[wrapper+0x140]`. Five vectors 12 bytes apart from `+0x1a0` fit Detour's `dtCrowdAgent` (`npos`, `disp`, `dvel`,
  `nvel`, `vel`), so `+0x1a0` is likely the position and `+0x1d0` the velocity `[NEEDS VERIFICATION]`. `0x66df60` turns
  the velocity into the controller's move vector at `+0x10`.
- **The crowd steps on unscaled time.** `0x863c00`, the field's resource update (called only through data), passes its
  frame time (`XMM1`) to `0x1011b90(nav)` with `nav = [0x2ee76d0]` when `+0x5602` is set. `0x1011b90` (prologue
  `push rbx; sub rsp,0x90`) needs flag `0x2` at `nav+0x1c`, then, when `[nav+0x90]` is set and flag `0x4` is, calls
  `0x13f6990([nav+0x90], time × [[0x2f0d580]+0x240])`. When `[+0x130]` is set, `0x13f6990` calls
  `0x15541a0([+0xf8], t, [+0x130], 0)` and `0x154d0c0([+0x140], t, 0)`, shapes that fit Detour's
  `dtTileCache::update` and `dtCrowd::update` `[NEEDS VERIFICATION]`. No slot rate enters this path, so the crowd keeps
  moving under the F2 pause; that nothing the pause calls (such as `0x5e6a50`, which has no direct write to it) changes
  `[[0x2f0d580]+0x240]` is `[NEEDS VERIFICATION]`.
- **Likely settled since for passers-by**, whose walking functions copy the agent's position; that their scripts call
  them each frame is `[NEEDS VERIFICATION]` ([note](field-crowd-step-moves-passers-by-static.md)). As first written: the
  player also walked with F2 open while its update got 0, so the field integrates movement somewhere not yet found,
  perhaps from the controller's move vector. If so, holding the crowd step freezes each agent's velocity and the
  passers-by could keep sliding on it; if the unit copies the agent's position, holding it stops them.

Ways the pause could hold the crowd. The one built is the second, giving `0x13f6990` 0 seconds instead of skipping it:

| Way | What | Risk |
|---|---|---|
| Clear flag `0x4` | On F2 open clear bit `0x4` of `[[0x2ee76d0]+0x1c]` if set; on close set it back. A write, no hook | No readable writer of bit `0x4` was found, so the game may set or need it during F2 `[NEEDS VERIFICATION]` |
| Skip `0x13f6990` | A hook that returns while the pause holds; real prologue `push rbx; sub rsp,0x30` | A new per-frame hook; also skips the tile cache step |
| Zero the timer rate | `[[0x2f0d580]+0x240]` | Global: likely slows far more than the crowd. Not advised |

## Steps

1. `pwsh scripts/dev/ghidra.ps1 decompile 0x5f0310` (Ghidra 12.2, the project built for this game build): the calls
   after the `0x5e6570`/`0x5e6590` products; `disasm 0x5f0310` for the call addresses.
2. `pwsh scripts/dev/ghidra.ps1 batch <file>` with `global 0x2ee7778` and the fifteen pointers after it in the list
   above, one per line: each pointer's readers and writers.
3. The crowd: `vtable app::fld::fldMobGenerator`, then `decompile` `0x6ad7d0`, `0x6961d0`, `0x676990`, `0x66df60`,
   `0x1011b90` and `0x13f6990`; `disasm` `0x13f2220`, `0x13f21a0`, `0x154c600`, `0x1091ef0`, `0x107f2f0`, and
   `0x863c00` around its call at `0x863c66` for the time in `XMM1`. `global 0x2ee76d0` lists the navigation object's
   users; `callers 0x1011b90` gives only `0x863c66` among readable code. The section ranges are from the exe's PE header,
   read with PowerShell 7 (`[IO.File]::ReadAllBytes`, the section table after the optional header): `.ecode` from
   `0x1000`, `.debug` from `0x2729000`, `.xtext` from `0x34b0000`.
4. Not done, with the [Debug inspector](../contributors/how-to/inspect-the-running-game.md) on Sunlumeo Street, F2 open.
   The inspector takes only `0x…` or `base+0x…` addresses, so work out `U+0x9b8` and the like as hex first:
   1. `follow base+0x2ee7510 0x20 0x98 0x0 0x0` gives the first unit `U` on the spawned list; `rtti U` should say
      `fldNpc`. `read U+0x9b8 0x20` gives the handle: wrapper `W` at `+0x10`, index `i` at `+0x1c`.
   2. `follow W+0x140 0x8 0x0` gives `A0`; the agent is `A = A0 + i × 0x270`. `watch U+0x80 12`, `watch A+0x1a0 12` and
      `watch A+0x1d0 12`, then `changes` a few times with F2 open.
   3. If the unit's `+0x80` changes in step with `A+0x1a0`, the crowd moves it: the flag or the hook above would hold
      it. If `+0x80` changes while `A+0x1a0` doesn't, the mover is elsewhere: look for what integrates the controller's
      move vector. `read base+0x2ee76d0 8`, then `read <nav>+0x1c 4`, gives the flags to check bit `0x4` is set.
