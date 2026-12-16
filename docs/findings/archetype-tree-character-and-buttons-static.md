# The Archetype Tree's layout holds the character it shows at `+0x379b8`, and LB and RB switch character as they go down

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
- **Sources:** [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md);
  builds on [`archetype-tree-cursor-jump-static.md`](archetype-tree-cursor-jump-static.md),
  [`archetype-rank-slot-and-max-static.md`](archetype-rank-slot-and-max-static.md) and
  [`class-id-is-class-name-position.md`](class-id-is-class-name-position.md)
- **Functions:**
  - unnamed, at 0x50ec40 | 0x50ec40 | .ecode | Menus | known only | Fills the tree's data for one character: each node's state, then the character. | finding
  - unnamed, at 0xa9a160 | 0xa9a160 | .ecode | Menus | known only | Copies the tree's data, the character first, into the layout at `+0x379b8`. | finding
  - unnamed, at 0x37dbb0 | 0x37dbb0 | .ecode | Menus | known only | Whether a character has an archetype: one of their slots holds its class ID. | finding
  - unnamed, at 0x7ae460 | 0x7ae460 | .ecode | Menus | known only | Whether one of the menus' own button actions was pressed; the tree's step asks it for five of them. | finding

For #1995 and #1996. The rank a character has earned in the focused archetype is their unit's slot for it, so the mod
needs the character: the `int` at layout `+0x379b8`. On this screen the game acts on LB and RB, so a chord on LB has to
be kept from it.

## Evidence

- **The character.** The tree's data is an `int`, then the 58 node items (`+0x8`, items from `+0x18`). `0x50ec40(data,
  character)` sets each item's state for that character and ends in `0xac5bd0`, which writes the character to the
  `int`. `0xa9a160` copies the whole, that `int` first, to the layout's `+0x379b8`; its items land at `+0x379d0`, where
  the cursor note has them. It is called where the tree opens, for each row of the character pick (`0xe0f690`,
  `AcademiaClassGetCharaSel::vf16` and `vf17` fill the data) and where the scene switches character (`0xacb5c0`, from
  the scene's step `0x50c6f0` with the scene's own character, `+0x60`). `Main::vf1` (`0xacd050`), which the mod hooks,
  reads it as a character several times.
- **The rank.** Unit *n* is character *n* (`0x3b0eb0`), and byte `+0x8` of the unit's slot for the class ID is the rank
  (the rank note, checked against the screen for six members' current archetypes). That the same byte of the slots
  not worn is the rank shown is `[NEEDS VERIFICATION]` by ear on the tree.
- **The node states.** `0x50ec40` gives 4 when the character has the archetype (`0xf34d20`, so `0x37dbb0`), else 0 when
  `0xf33e80` says they meet its conditions, 3 when not, and 2 for one not shown. None of them says the
  tree shows it as "Unknown": [`archetype-tree-unknown-static.md`](archetype-tree-unknown-static.md). Confirming on a node where `0xf33e80`
  is false opens the game's "conditions not met" message. The 2026-12-15 log fits: after a switch the cursor stood on
  that character's archetype in state 4, and the nodes said "not studied" were in states 0 and 3.
- **The buttons.** Beside the cursor's stick, the scene's step `0x50c6f0` asks `0x7ae460` for five actions: 10 (twice,
  the second for the direction: the character switch), 3 (back), 0 (confirm), `0x46` (channel an archetype the
  character has) and 5 (details). These are the menus' own numbers, not the input actions of the raw source.
- **LB and RB.** In the log each LB (`0x0400`) and RB (`0x0800`) handed to the game was followed within 2 ms by the
  focus going to none, and within 60 ms by another character's archetype (878081, 880184, 880950, 881501 ms). So the
  switch is action 10, on the press, not the release.
- **LT and RT.** The step asks for no sixth action. One RT tap handed to the game (874530 ms) brought nothing in the
  log; LT alone was never handed to it. That neither does anything here is `[NEEDS VERIFICATION]`, as is whether the
  stick's reader (`0xe9db20`) uses them.
- **The travel map.** It shares the mod's chord. `fclSortieTownMap::vf2` (`0x4e91b0`) asks for action 6, with two
  directions, in the states after a place is chosen. Which pad buttons that is, and whether LB does anything while the
  pin moves freely, are `[NEEDS VERIFICATION]`.
- **The order of a frame.** The focused node changes about 100 ms before its name is fetched (408608 and 408706 ms), and
  the tree's frames start before either, so the character is known when the name is said. Opened from a talk, the tree
  came with no cursor input of any screen before it.
- **Scenes.** The tree's frames also ran through a story scene (286222 to 350030 ms), which focused a node and fetched
  its name with flags 10. Whether the tree takes input then (mode 1 and the ready byte) wasn't read:
  `[NEEDS VERIFICATION]`, as is whether a tree opened from a talk takes it by its first fetch.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build`, 2026-12-15. Queries:
`decompile` `0x50c6f0`, `0x50a450`, `0x508390`, `0x50ec40`, `0xac5bd0`, `0xac5f50`, `0xacb570`, `0xacb5c0`, `0xa9a160`,
`0xab3460`, `0xf34d20`, `0x37dbb0`, `0xf2ebe0`, `0x7ae460`, `0xe0f690`, `0xe0fdc0`, `0xe10dc0`, `0x4e91b0`; `offset
0x379b8`; `callers 0xa9a160`, `callers 0x50ec40`, `callers 0x7ae460`.

The log is the by-ear session of 2026-12-15 (dev build of main `cb8e7132`): in its message log, the `input pad0` lines
and the `resolve` lines with flags 10; in its F8 recordings, the `ArchetypeTreeView.Focused` reads.
