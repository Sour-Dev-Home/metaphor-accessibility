# The Archetype Tree's cursor is a free 2D cursor in its layout, which the mod can move onto a node through the game's own cursor move

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`archetype-tree-scene-and-choice-static.md`](archetype-tree-scene-and-choice-static.md),
  [`class-id-is-class-name-position.md`](class-id-is-class-name-position.md),
  [`archetype-tree-class-session6-2026-11-17.md`](../raw-sources/archetype-tree-class-session6-2026-11-17.md)
- **Functions:**
  - ArchetypeTreeMainStep | 0xacd050 | .ecode | Menus | hooked | `academia::tree::Main::vf1`: each frame, in mode 1, snaps the cursor toward the nearest node, hit-tests it and focuses a new node. | finding; src/Metaphor.Hooks/ArchetypeTreeCursorHook.cs
  - ArchetypeTreeMoveCursor | 0xab4000 | .ecode | Menus | known only | Moves the cursor by a delta within the tree's bounds, scrolling the view, and holds off the snap; the mod calls it. | finding; src/Metaphor.Hooks/ArchetypeTreeCursorHook.cs
  - ArchetypeTreeNodePosition | 0xaa64b0 | .ecode | Menus | known only | Writes a node's position, by class id, into a vector; the mod calls it. | finding; src/Metaphor.Hooks/ArchetypeTreeCursorHook.cs
  - unnamed, at 0xaa4680 | 0xaa4680 | .ecode | Menus | known only | The hit test: the first node, by class id, whose box around view plus position holds the cursor. | finding
  - unnamed, at 0x50c6f0 | 0x50c6f0 | .ecode | Menus | known only | The tree scene's input step (scene state 9): reads the stick and calls the cursor moves. | finding

The tree has no cursor manager ([session 6](../raw-sources/archetype-tree-class-session6-2026-11-17.md)): its cursor is
two floats in the `academia::tree::Main` layout, moved by the stick and snapped to the nearest node. Giving the game's
own move the difference between a node's spot and the cursor puts the cursor on that node, and the next frame's hit
test focuses it as a hand move would.

## Evidence

- **The layout.** `vtable app::ui::layout::academia::tree::Main` (`0x2157cc8`): `vf0` frees `0x38570` bytes; its
  destructor names `+0x379c0` a `fw::StaticArray<archetype_select::NodeInfoItem, 58>`, items inline at `+0x379d0`,
  `0x30` bytes each, count at `+0x379c8`. The hit test takes item `id - 1` for class id `id` (its loop counter, which
  it also passes to the position getter and returns as the focused id), skips it unless the item's first `int` is 1
  to 58, and skips state 2, the item's second `int`. Whether the first `int` always equals the id is
  `[NEEDS VERIFICATION]`; the mod uses the counter, as the game does. The states are in
  [`archetype-tree-character-and-buttons-static.md`](archetype-tree-character-and-buttons-static.md); the list logs
  one on each landing.
- **The cursor.** `0xaa4680` (and its twin `0xaa4970`) loop class ids 1 to 58, take each node's position from
  `0xaa64b0(layout+0x4880, &out, id)`, add the view's offset `+0x384f0`, build a box scaled by `+0x384e8`, and return
  the first whose box holds the cursor `+0x384f8`. Whether the scale moves the box's centre is `[NEEDS VERIFICATION]`;
  the list moves again each frame until the node is under the cursor, for at most 30 frames.
- **The move.** `0xab4000(layout, const float2* delta)` shows the cursor part (`+0x5e8`'s slot 30), calls `0xaba830`,
  which adds the delta to `+0x384f8`, clamps it to `+0x38540`..`+0x38528`, moves the cursor part `+0x610` and scrolls
  `+0x384f0`, then sets the snap delay `+0x38554` and `+0x38558`. The scene reaches it through `0xab3f00`, which looks the
  layout up by key `0x6e`; its twin `0xab4090` takes the delta as two arguments.
- **The frame.** `Main::vf1` (`0xacd050`, `this` in `rcx`, the frame time in `xmm1`): in mode `+0x38548` = 1 it counts
  the snap delay down and then calls `0xabcc60` (the snap), hit-tests with `0xaa4680`, and on a change of `+0x384e4`
  (the focused class id) focuses the new node, which fetches its name and study state (#220, #933).
- **Taking input.** The scene's state 9 step `0x50c6f0` returns at once unless `0xab2020` reads the layout's byte
  `+0x3855e` as set. So the list asks for mode 1 and that byte.
- **What the calls touch through the mod's buffers (#1798).** The getter `0xaa64b0` keeps the out pointer in `rsi`,
  writes nothing through it itself, and hands it as `rdx` to `0x141c190` on both paths (a node's part, or the fixed
  spot at its first argument plus `0x5048`, so `layout+0x88c8`, for an id outside 1 to 58). `0x141c190` stores through it twice, both 8-byte `qword` moves:
  zero first (`0x141c19b`), then x and y packed (`0x141c1f2`). So the store is 8 bytes, x and y. The move `0xab4000`
  keeps the delta pointer in `rsi` and only passes it as `rdx` to `0xaba830`, which reads one `qword` from it
  (`0xaba862`) and then reuses `rdx`: an 8-byte read, no store. The hook's arrays are 64 bytes each
  (`src/Metaphor.Hooks/ArchetypeTreeCallBuffers.cs`) and it reads back only x and y.
- **Entries.** `--bytes` shows real prologues at `0xacd050` (`40 55 57 48 8B EC`), `0xab4000` (`48 89 5C 24 10`) and
  `0xaa64b0` (`48 89 5C 24 10`); each signature matches once on disk.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build`, 2026-12-06. Queries:
`decompile` `0x50c6f0`, `0x50a100`, `0xab2020`, `0xab3f00`, `0xab4000`, `0xab4090`, `0xaba830`, `0xaa4680`,
`0xaa4970`, `0xaa64b0`, `0xacd050`, `0xa98a40`; `vtable app::ui::layout::academia::tree::Main`; `callers 0xaa64b0`,
`callers 0xaba830`. Signatures: `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes
"$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/archetype-tree-cursor-probes.json` (3 of 3 matched once).
Buffer widths, 2026-12-09, same Ghidra, JDK and project: `pwsh scripts/dev/ghidra.ps1 batch` with `disasm 0xaa64b0`,
`disasm 0xab4000`, `disasm 0x141c190`, `disasm 0xaba830`.
