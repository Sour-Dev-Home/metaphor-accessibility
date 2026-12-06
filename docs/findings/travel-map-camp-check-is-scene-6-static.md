# The travel map's pointer step stops only while scene 6 is in the menus' scene map, not whenever a menu is open

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`travel-map-pin-jump-static.md`](travel-map-pin-jump-static.md),
  [`menus-scene-map-path.md`](menus-scene-map-path.md),
  [`global-query-finds-the-reader-loads.md`](global-query-finds-the-reader-loads.md)
- **Functions:**
  - CampStatusIsOpenBody | 0x51fad0 | .ecode | Menus | read | Given a scene key, whether the menus' scene map holds that scene; key -1 asks another function. | finding; src/Metaphor.Core/hook-signatures.json
  - TravelMapPointerStep | 0xcd4670 | .ecode | Menus | hooked | Asks CampStatusIsOpenBody about key 6 and returns at once when it's there. | finding; src/Metaphor.Hooks/TravelMapPinHook.cs

`0xcd4670` passes key 6 to `CampStatusIsOpenBody`, which walks the menus' scene map for that key. The menus' handle
alone (what the travel map list read as `camp=open` until #1579's by-ear run 4) is set whenever any field menu is
open, as when the map is opened from the Gauntlet Runner's camp menu, while the step still runs.

## Evidence

- **The step.** `decompile 0xcd4670`: its first call is `CampStatusIsOpenBody` on a local holding 6, and it returns
  at once on true; only then does it read the input byte `+0x460005`.
- **The check.** `disasm 0x51fad0`: it reads the key from its argument; for -1 it jumps to `0x7c0380` with the
  handle. For any other key it reads the handle at `0x2ee7338`, then `[H+0x48]` (the scene vector), and for each
  element `E` the map `M = [E+8]`: the bucket at `[M+0x28] + (key & [M+0x40]) × 0x10`, empty when its second pointer
  equals `[M+0x18]`, else walked from that second pointer back through each node's `+8` until the node equals the
  bucket's first, comparing node `+0x10` with the key. A match returns 1, else 0.
- **By ear, 2026-12-06 (run 4).** On a late-game save the travel map was opened from the camp menu (the session's
  `MES_MapOpen_yoru` request) and the report log's three list keys each said `takes no input: state=1 input=1
  camp=open`. The state and input byte took input; only the handle read refused it. Whether scene 6 was absent then
  is `[NEEDS VERIFICATION]` by ear: the next run's U/Y with the fix answer it.
- **What scene 6 is** is `[NEEDS VERIFICATION]`; scene 2 is `fclCampItemMenu` and `0x11` the Archetype Tree
  ([the tree's note](archetype-tree-scene-and-choice-static.md)).

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build`, 2026-12-06:
`disasm 0x51fad0`, `disasm 0xcd4670`, `decompile 0xcd4670`. The by-ear log is the maintainer's
2026-12-06 16.30.37 session (report log lines 680-682), kept locally.
