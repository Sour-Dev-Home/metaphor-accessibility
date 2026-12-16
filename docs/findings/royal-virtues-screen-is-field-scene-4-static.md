# The Royal Virtues screen is up while the field's scene is `fldScene_HumanParam`, scene 4; its thresholds come from `PCParamTable.bin`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-state-and-map-2026-11-16.md`](../raw-sources/field-state-and-map-2026-11-16.md) (the scene
  machine), [`field-state-map-session6-2026-11-17.md`](../raw-sources/field-state-map-session6-2026-11-17.md) (the
  scene's class read live), [`game-names-static-2026-11-20.md`](../raw-sources/game-names-static-2026-11-20.md) (the
  table check `0x89b3b0`); builds on [the virtue screen note](virtue-and-follower-detail-screens-have-no-rows-static.md)
- **Functions:**
  - fldScene_HumanParam vtable | 0x1801fc8 | .udata | Field | known only | The field scene registered as id 4; five slots. | finding
  - unnamed, at 0x5f1630 | 0x5f1630 | .ecode | Field | known only | `fldScene_HumanParam`'s constructor: a jump into `.text1` whose target sets the vtable and clears `+0x8`. | finding
  - fldScene_HumanParam::vf1 | 0x5f16a0 | .ecode | Field | known only | On entry: asks the `UUIC_Common_ParamUP_Controller` to open (`0xf7d4a0`), then sets its next scene, `+0x10`, to 1. | finding
  - fldScene_HumanParam::vf3 | 0x5f1730 | .ecode | Field | known only | Each frame: done when the controller's slot at `+0x48` returns non-zero. | finding
  - fldScene_HumanParam::vf4 | 0x5f1690 | .ecode | Field | known only | Returns `+0x10`, the next scene. | finding
  - unnamed, at 0x5efa10 | 0x5efa10 | .ecode | Field | known only | `fldScene_Root`'s init: registers each field scene by id; id 4 is `0x5f1630`'s. | finding; docs/raw-sources/field-state-and-map-2026-11-16.md
  - unnamed, at 0x6ff1b0 | 0x6ff1b0 | .ecode | Field | known only | Requests a field scene: sets bit 0 of `fldWorld+0x8` and the id at `+0xc`, which `fldScene_Idle::vf3` takes. | finding
  - fldCharaCtrl_Field::vf4 | 0x640590 | .ecode | Field | known only | The player's field controller: requests scenes 3, 4, 8 and others through `0x6ff1b0`, each behind a check in `.text1`. | finding
  - unnamed, at 0xf7d4a0 | 0xf7d4a0 | .ecode | Menus | known only | Opens the `UUIC_Common_ParamUP_Controller`'s screen; also called by `HumanParamUP1`, `UP2` and `UPQuest`. | finding
  - unnamed, at 0x414be0 | 0x414be0 | .ecode | Menus | known only | Finds the `UUIC_Common_ParamUP_Controller` by its type descriptor `0x2bba1a8` in the map at `[0x2ca3248]+0x1a0`. | finding
  - PCParamTable global | 0x2eebc68 | .debug | Menus | read | `PCParamTable.bin`'s holder, loaded by `lea` at `0x89b3b0+0x68` and read by `0x8990e0`. | finding; src/Metaphor.Hooks/GameNameReads.cs
  - unnamed, at 0x8994a0 | 0x8994a0 | .ecode | Menus | known only | Loads the `COMMON/init/data` tables; stores `PCParamTable.bin`'s holder at `0x2eebc68`. | finding

For #1917. The field's current scene, the class of `[[[fldScene_Root]+0x10]+0x10]` that the mod already reads for
battles and free roam, is `fldScene_HumanParam` from the moment the Royal Virtues screen is asked for until it closes,
and only then: the scene opens the screen on entry, waits for it to close, and hands back to scene 1, `fldScene_Idle`.
The mod reads that as "the screen is up" (`RoyalVirtuesMemory`, testing setting `royalVirtues`). The four thresholds
`0x3b3610` compares a virtue's points against are bytes `0x0e` to `0x15` of entry `id` (`0x16` bytes each) of
`PCParamTable.bin`, read as the mod reads its other tables, from `[[global]+0x40]+0x10`.

## Evidence

- **Scene 4 is `fldScene_HumanParam`.** `0x5efa10` makes each scene and registers it through `0x14a48b720` with ids
  0 to `0x10`; id 4's object comes from `0x5f1630`, whose target stores the vtable `0x1801fc8`, the RTTI vtable of
  `fldScene_HumanParam@fld@app`. No analysed code loads that vtable, as expected of a constructor body in `.text1`.
- **The scene spans the screen.** `vf1` builds a request (a `StaticArray<unsigned int,5>` holding one 0, a `0xffff`
  and flags), gets the object `0x414be0` finds by the type descriptor at `0x2bba1a8`, whose name is
  `.?AVUUIC_Common_ParamUP_Controller@ui@app@@` (read from the exe's bytes), and hands both to `0xf7d4a0`; then it sets
  `+0x10` to 1. `vf3` calls the controller's slot at `+0x48` and returns whether it was non-zero; the scene machine
  (`0x976220`, raw source above) then takes `vf4`'s `+0x10`, scene 1. The other callers of `0xf7d4a0` are the script
  functions `HumanParamUP1` (`0x90acc0`), `HumanParamUP2` (`0x90ad50`) and `HumanParamUPQuest` (`0x90ae10`), which
  raise a virtue; they don't change the field's scene, so a virtue rise in an event is not this signal.
- **Who asks for it.** `0x6ff1b0(world, id)` sets bit 0 of `world+0x8` and `world+0xc = id`, the request
  `fldScene_Idle::vf3` copies into its next scene. `fldCharaCtrl_Field::vf4` calls it with `fldWorld` and 4 once its
  `.text1` check passes and `0x7ae460(…, 8, …)` returns true; the same function asks for 3, 8 and other ids the
  same way. That this check is the field bar's Royal Virtues key, the mod's
  `RoyalVirtues` action (`src/Metaphor.Core/Input/BoundKeys.cs`), is `[NEEDS VERIFICATION]`: the check is in
  `.text1`. The 2026-11-17 session read the class `fldScene_HumanParam` twice near party members, unexplained then.
- **That `ParamUP` draws the Royal Virtues** is read from the script functions that share it and the scene's name;
  whether it is the `HumanParamChoice` of the [earlier note](virtue-and-follower-detail-screens-have-no-rows-static.md)
  is not shown. Whether the camp menu opens the same screen without this scene is `[NEEDS VERIFICATION]`.
- **The thresholds.** `0x8990e0` returns `[[0x2eebc68]+0x40]` (0 when the global is 0). `0x3b3610` loads 14 bytes
  from `+0x18 + id × 0x16` of it and compares the `short`s at `+0x1e`, `+0x20`, `+0x22`, `+0x24` against the points,
  from the last down; the first reached gives its position (from 1) + 1, and none gives 1. `0x89b3b0` loads the global
  with `lea rcx,[rip+disp32]` at `+0x68`, inside the `ResourceTablesLoaded` signature's pattern with the displacement
  wildcarded (bytes `48 8d 0d`, disp32 `0x02650849` from `0x89b41f`). `0x8994a0` fills the global from the file whose
  name string at `0x210c710` reads `COMMON/init/data/PCParamTable.bin`. The values themselves aren't read here.
- **Names.** The virtues' names are the game's messages `PcParam_01` to `PcParam_05`
  ([placeholder tags note](placeholder-tags-name-file-positions.md)). Whether the screen shows ranks as numbers or
  as the file's level names is `[NEEDS VERIFICATION]`; the mod says the number.

## What the next session must check

With `royalVirtues` on: open the Royal Virtues screen from the field with its key. The line says "Royal Virtues"
then the five virtues, each as its number, with "max" at the top rank; compare each with the screen. X says it again; close
the screen, press X: nothing about the virtues.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable app::fld::fldScene_HumanParam`; `decompile 0x5f16a0`, `0x5f1730`, `0x5f1690`, `0x5f1630`;
   `disasm 0x5f1630`; `global 0x1801fc8`.
2. `decompile 0x5efa10`; `vtable app::fld::fldScene_Camp`, `vtable app::fld::fldScene_SkillList` and their `vf1`
   for comparison.
3. `decompile 0xf7d4a0`, `0x414be0`; `callers 0xf7d4a0`; `global 0x2bba1a8`. The type name: the exe's bytes at RVA
   `0x2bba1b8` (section `.debug`), read with a PE section walk.
4. A byte scan of `.ecode` for `or dword [reg+8],1` beside `mov [reg+0xc],reg` found `0x6ff1b0`; `decompile 0x6ff1b0`;
   `callers 0x6ff1b0`; `decompile 0x640590`; `decompile 0x5f0310` for the request's use.
5. `decompile 0x8990e0`, `0x3b3610`, `0x8994a0`; `global 0x2eebc68`; the exe's bytes at `0x89b418` (7) and `0x210c710`.
