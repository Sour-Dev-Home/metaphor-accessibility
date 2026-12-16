# The Archetype Tree shows an archetype as "Unknown" while its follower's rank is below the one that unlocks it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
- **Sources:** none, see Steps; builds on
  [`archetype-tree-character-and-buttons-static.md`](archetype-tree-character-and-buttons-static.md),
  [`archetype-tree-cursor-jump-static.md`](archetype-tree-cursor-jump-static.md) and
  [`follower-rank-array-by-follower-id.md`](follower-rank-array-by-follower-id.md)
- **Functions:**
  - ArchetypeTreeNodeSecret | 0xa6b9f0 | .ecode | Menus | known only | Whether the tree shows an archetype, by class ID, as "Unknown" for a character; the mod calls it. | finding; src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0xabb350 | 0xabb350 | .ecode | Menus | known only | Fills the tree's panel for the focused archetype: name, description or unlock condition, requirements and MAG. | finding
  - unnamed, at 0xac5c70 | 0xac5c70 | .ecode | Menus | known only | Fills one requirement row: a needed archetype's name and rank, or "???". | finding
  - unnamed, at 0x37d7e0 | 0x37d7e0 | .ecode | Menus | known only | The follower rank that unlocks an archetype, 1 to 8, or 99 for none. | finding
  - unnamed, at 0xbfcc40 | 0xbfcc40 | .ecode | Menus | known only | Fills a follower rank badge: the needed rank's sprite, and a star for each rank up to it. | finding
  - unnamed, at 0xec2430 | 0xec2430 | .ecode | Menus | known only | Gives a UI sprite its sprite ID, kept at `+0xd0`. | finding
  - unnamed, at 0x392b30 | 0x392b30 | .ecode | Menus | known only | The follower an archetype belongs to. | finding

For #2011, and #2016 for what unlocks one. The test is the game's own function, `0xa6b9f0(int classId, int character)`, so
the mod asks it rather than working the rule out again.

## Evidence

- **The test.** `0xa6b9f0` gives false when the character has the archetype (`0xf34cd0`: `0x37dbb0`, but
  always false for some characters while flag `0x395a` is set; which, wasn't read). Else it gives
  whether the rank of the archetype's follower (`0x392b30`, then `0x3b05d0`, an `int` at `+0x24674` by follower ID) is
  below the rank that unlocks it (`0x37d7e0`), compared unsigned, so an archetype with no follower (rank
  `0xffffffff`) is never "Unknown". It takes both arguments by value (`ecx`, `edx`) and answers in `al`.
- **Off-limits for hooks.** `0x3b05d0` is a jump stub into `.text1` (`0x3e6c070`), and `0xf34cd0` reaches `.text1`
  through `0x3c83a0`. The mod patches neither: it only calls `0xa6b9f0`, as the game does. The rank array is in
  [`follower-rank-array-by-follower-id.md`](follower-rank-array-by-follower-id.md).
- **It isn't the node's state.** The archetype shown as "Unknown" in the log was in state 3, as ones shown by name are.
- **The name.** The panel `0xabb350` asks the test first. When true it gives the name's element serial `0x773` (1907,
  `System_secret_ClassName`, "Unknown" in English), else the ClassName serial. `0xabb070`, which calls it, is called
  from the tree's frame with the layout's character and focused node.
- **The description.** When the follower's rank is too low, the panel hides the element it gave the description
  (`+0x88` with 0) and shows the unlock condition, the follower and the rank needed. The requirement rows and the MAG
  are filled either way.
- **The unlock condition (#2016).** The panel is the tree's `Main + 0x1c9c0` in every call of `0xabb350` but the one in
  `0xab8020`, which has no caller. Unless the archetype is studied (node state 4), it compares the follower's rank with
  the needed one as the test does; too low, it fills three things in the same call that fetched "Unknown":
  - the badge at panel `+0x7c40`, through `0xbfcc40(badge, rank, needed)`: the sprite at badge `+0xb40` gets the ID
    `0x3fa` + needed for 1 to 8, else -1, which `0xec2430` stores at the sprite's `+0xd0`. Of the stars, those below the
    follower's rank get one sprite and those up to the needed rank another;
  - the pane in the array at panel `+0x7b50`, with serial `0x544` (1348, `System_Academy_28`, the follower's icon and
    name filled in at display), the follower's ID having been put where the text's filler looks;
  - the follower's icon, in the array at panel `+0x7a50`.

  It doesn't hide the name by rank itself; whether the filler does for a follower not met is `[NEEDS VERIFICATION]`. The
  mod reads the drawn text, so it says what the screen says. In the log the panes were drawn 1 to 3 ms after the fetch:
  the heading, "Unlock Condition" (serial 1342, `System_Academy_22`, fetched as the tree was built), and the follower's
  name, the same one each time. The name's pane was `0x7b60` above the panel, taking the name pane (array
  `+0x150`, sixth of `0x70` bytes) to place it: an array's first item is `0x10` in. Its text is read as in
  [`ui-text-pane-text-static.md`](ui-text-pane-text-static.md). The rank is a sprite, so the log doesn't show it:
  `[NEEDS VERIFICATION]` by eye.
- **The requirement rows.** `0xac5c70` takes a needed archetype's state. In state 2, or when `0xa6b9f0` is true for it,
  the row's name is serial `0x243c` (9276, `System_General_Unknown`, "???") and its rank is hidden. The mod
  says the panel's "Unknown" for it, since "???" isn't a word. No log has 9276 fetched on the tree, so that fetch is
  `[NEEDS VERIFICATION]`.
- **The log.** Three times in the late-game tree (878691, 881332 and 883961 ms) the focus fetched serial 1907 with
  flags 10 and no ClassName with flags 10, then the needed archetype's name with flags 9 and "Study Requirements". At
  878697 ms the jump had said that archetype's real name; the mod said nothing for the focus itself, since 1907 is no
  ClassName. The early-game tree (289575 to 455418 ms) fetched 1907 never.
- **Not checked.** The function's answer in the running game, what the tree shows for a needed archetype that is
  "???", and that the affinities aren't shown for an "Unknown" one are `[NEEDS VERIFICATION]` by ear and eye.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build`, 2026-12-15. Queries:
`decompile` `0xacd050`, `0xabb070`, `0xabb350`, `0xac5c70`, `0xa6b9f0`, `0xf34cd0`, `0xf2c150`, `0x392b30`, `0x3b05d0`,
`0x37d7e0`, `0xbfcc40`, `0xec2430`, `0xab2a90`, `0xaa3420`, `0xab8020`; `disasm 0xa6b9f0`; `callers` of `0xa6b9f0`,
`0xabb350`, `0xab8020`. Signature: `dotnet run --project tools/Metaphor.SignatureCheck -c
Release -- --probes "$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/archetype-tree-cursor-probes.json` (5 of 5
matched once).

The log is the by-ear session of 2026-12-15 (dev build of main `cb8e7132`): in its message log, the `resolve` lines with
flags 7, 9 and 10; in its report log, the list's `landed on` notes. Serial 9276's label is its position, 6, in
`System_General.msg` (9270 to 9308, [`field-map-region-area-name-static.md`](field-map-region-area-name-static.md)) as
that log's `compile` entry lists it.
