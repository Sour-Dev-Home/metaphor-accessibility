# Passers-by copy their place from the navigation crowd, which one function steps on time the F2 pause doesn't reach

- **Game build:** 548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504 (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-pause-unscaled-updates-static.md`](field-pause-unscaled-updates-static.md),
  [`field-pause-byte-setter-and-free-slot-static.md`](field-pause-byte-setter-and-free-slot-static.md),
  [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md)
- **Functions:**
  - NaviWalkMove | 0x639a30 | .ecode | Field | known only | AI script function: puts the unit at its navigation agent's position, walking. | finding
  - NaviRunMove | 0x639820 | .ecode | Field | known only | AI script function: puts the unit at its navigation agent's position, running. | finding
  - FieldCrowdStep | 0x13f6990 | .ecode | Field | hooked | Steps a navigation crowd by the seconds in `xmm1`. | finding; src/Metaphor.Hooks/FieldCrowdStepHook.cs
  - unnamed, at 0x638200 | 0x638200 | .ecode | Field | known only | Registers the field AI's script functions by name. | finding
  - unnamed, at 0x154d0c0 | 0x154d0c0 | .ecode | Field | known only | Moves every agent of a crowd by velocity times time; likely Detour's `dtCrowd::update`. | finding; [NEEDS VERIFICATION] name

For #1483, settling what the [earlier note](field-pause-unscaled-updates-static.md) left open. The walking
functions a passer-by's script names set its place from its navigation agent, so it goes where the agent goes; that the
script calls them every frame is inferred from its name table `[NEEDS VERIFICATION]`. Agents move in
`0x154d0c0`, by velocity times the seconds it is given, and its one direct caller is `0x13f6990`. The F2 pause's slot
never scales those seconds. So giving `0x13f6990` 0 seconds holds the agents, and with them the passers-by. That the
passers-by on Sunlumeo Street stop is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The unit copies the agent.** `0x639a30` and `0x639820` take the unit's agent handle at `+0x9b8`, get the agent's
  position through `0xfe9000` (the agent's `+0x1a0`), put it in the unit's transform and push it with `0x971ad0`. It is
  a copy, not a step, so an agent that stays put keeps its unit in place. `0x638200` registers them under the names
  `NaviWalkMove` and `NaviRunMove`.
- **Crowd scripts name them.** Of the ten `script/mob/mob_*.cnut` files, `mob_010`, `011`, `020`, `040`, `041` and `101`
  hold the name `NaviWalkMove` and `mob_100` holds `NaviRunMove`, each beside `CreateNaviAgentByParam`. `mob_030` holds
  only `WalkMove` (`0x63b4d0`, which sets a walk state and no position); `mob_000` and `mob_042` hold none of the three.
  The names show neither the call nor how often
  it is made, and which script each street's passers-by run isn't known either `[NEEDS VERIFICATION]`.
- **The pause doesn't stop the copying.** `fldCharaCtrl_Npc::vf4` (`0x676990`) runs the script's `StandardUpdate`
  without testing the frame time, so at a rate of 0 the unit still follows its agent.
- **Where agents move.** In `0x154d0c0` each walking agent's velocity (`+0x1d0`) times the time is added to its position
  (`+0x1a0`), then agents that overlap are pushed apart, which needs no time.
- **One way in.** A search of every section of the exe for a 32-bit relative or a 64-bit absolute reference finds one to
  `0x154d0c0`, in `0x13f6990`, and three to `0x13f6990`: `0x1011b90`, and `0x9b31c0` and `0x9bce90`, both by the
  `takeuchi` test code. None is in `.text1`. `0x1011b90` is called only by the resource update `0x863c00`, with its
  own frame time. A call through a computed address would not show `[NEEDS VERIFICATION]`.
- **0 seconds is a time the game uses.** `0x1011b90` multiplies the time by the clock scale (`0x1091ef0`), which the
  facility menus' freeze `0xfdaf10` sets to 0.0
  ([note](field-pause-byte-setter-and-free-slot-static.md#who-sets-the-paused-byte)). `0x13ede00` also calls the other
  half of the step, `0x15541a0`, with 0. In `0x154d0c0` nothing divides by the time: a speed limit of 0 leaves each
  velocity as it was, so agents walk on at their old speed once time returns.

## What the mod does

`FieldCrowdStepHook` hooks `0x13f6990` and always runs it, with 0 seconds while `SettingsFieldPause` pauses the field.
The hold is a count that each paused field frame sets to 30 steps and any other field frame sets to 0, so it needs no
undoing: with no field frame, as in a battle or a map change, it runs out after 30 steps,
about half a second if the crowd is stepped once a frame `[NEEDS VERIFICATION]`.

As the pause ends the mod logs `field pause: crowd steps held=<n>`. Passers-by still sliding with that line there means
the crowd isn't what moves them; no line means the crowd's step never ran, or the hook isn't in.

## Steps

1. `pwsh scripts/dev/ghidra.ps1 batch <file>` (Ghidra 12.2, the project built for this game build) with `decompile` of
   `0x638200`, `0x639820`, `0x639a30`, `0x971ad0`, `0x676990`, `0x63b4d0`, `0x154d0c0`, `0x154c050`, `0x154eed0`,
   `0x13ede00`; `disasm` of `0x13f6990`, `0x13f2220`, `0xfe9000`, `0x1011b90`; `callers` of `0x13f6990`, `0x154d0c0`,
   `0x1011b90`.
2. The references: PowerShell 7 over the exe's bytes on disk, every offset of every section read as a 32-bit
   displacement from its own end and as a 64-bit address. Nothing in `.text1` was decoded.
3. The scripts: `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/field/source/script/mob/mob_000.cnut --out extracted/mob` and the same for the other nine, then
   `grep -a -o` for the function names.
4. The signature: `Metaphor.SignatureCheck --bytes <game exe> 0x13f6990 80`, then `--probes <game exe>
   tools/Metaphor.SignatureCheck/field-pause-probes.json`: one match, on disk.
