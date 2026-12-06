# A field object never takes the action prompt; a pickup linked to it is how the game acts on one

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-npc-prompt-type-static.md`](field-npc-prompt-type-static.md),
  [`field-gather-points-and-taken-state-static.md`](field-gather-points-and-taken-state-static.md)
- **Functions:**
  - fldGmcObject::vf3 | 0x69e470 | .ecode | Field | known only | An object's update: the base gimmick update and a show/hide toggle, no prompt. | finding
  - fldGimmick::vf3 | 0x698310 | .ecode | Field | known only | The base gimmick update; calls nothing. | finding
  - fldGmcLadder::vf3 | 0x69d270 | .ecode | Field | known only | A ladder's update; hands the action prompt through `0x69cfb0`. | finding
  - unnamed, at 0x5b3b20 | 0x5b3b20 | .ecode | Field | known only | The action prompt's other hand-over, beside `0x5b3c50`, with a fixed prompt id. | finding

For #1713. `field.examineObjects` listed every `fldGmcObject` (manager list `+0x198`) as something to examine, and on
map 372 (`f_0178_042`) it sounded layout objects where the maintainer found nothing to interact with. No function of
`fldGmcObject` hands the game's action prompt, so an object on its own is scenery. A pickup (`fldGmcGather`) whose
link `+0x28c4` is not -1 acts on the object whose layout index `+0x2888` matches
([gather note](field-gather-points-and-taken-state-static.md)), so those are the objects the player can act on, through
the pickup's prompt. That such linked pickups exist in chapter 1, and that the player hears their prompt at the object,
are `[NEEDS VERIFICATION]` by ear: every pickup read in memory so far had -1.

## Evidence

- **Who hands the prompt.** The callers of `0x5b3c50` ([prompt type note](field-npc-prompt-type-static.md)) and of
  `0x5b3b20` (each also has data references, likely unwind entries `[NEEDS VERIFICATION]`) are `fldEnemy`,
  `fldMember`, `fldNpc` (also through `0x67d280`, NPC code per `field-npc-talk-prompt-flag-static.md`), `fldGmcDoor` (through `0x699970`), `fldGmcLadder` (through
  `0x69cfb0`), `fldGmcOther`, `fldGmcTreasure`, `fldActionHit`, `fldScriptHit` and three functions reached only from
  data (`0x6a08f0`, `0x6a1cf0`, `0x6a35a0`, none in `fldGmcObject`'s vtable).
- **The object's vtable.** `fldGmcObject`'s vtable (`0x1809918`) holds its own functions at `0x69da60` to `0x69e8c0`
  and `fldUnit`/`fldGimmick` ones; none of them is a caller above. Its update `vf3` calls only its own vtable slots,
  `fldGimmick::vf3` (which calls nothing) and `0x6d9370` (a mode test), then `vf29` (`0x69e5a0`), which stores a flag at
  `+0x2870` and sets a draw bit.
- **The link.** `0x69e5e0`, which acts on an object, is called from `fldGmcGather::vf7` (`0x69b690`) and the pickup's
  taken-state setter `0x69b5c0`, the linked case of the [gather note](field-gather-points-and-taken-state-static.md).
- **Map 372.** `tools/Metaphor.FieldGeometry base.cpk f_0178_042 --interactables` lists 130 objects, 7 pickups and no
  labelled examine volumes; the pickups' rows are bits 519 to 525, the bits the 2026-11-29 memory read saw with link -1.

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above, Windows 11 x64,
2026-12-06. Each line is one `pwsh scripts/dev/ghidra.ps1` query, through `batch`.

1. `callers 0x5b3c50`, `callers 0x5b3b20`: who hands the action prompt.
2. `callers 0x69cfb0`, `callers 0x699970`, `callers 0x6a08f0`, `callers 0x6a1cf0`, `callers 0x6a35a0`: whose those are.
3. `vtable app::fld::fldGmcObject`, `vtable app::fld::fldGmcGather`.
4. `decompile 0x69e470`, `callees 0x69e470`, `callees 0x698310`, `decompile 0x69e5a0`, `decompile 0x6d9370`.
5. `callers 0x69e5e0`: what acts on an object.
6. .NET SDK 9.0.319: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk f_0178_042
   --interactables <git-ignored file>`, with `METAPHOR_GAME_EXE` set.
