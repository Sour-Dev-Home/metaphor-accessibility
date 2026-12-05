# An enemy's battle unit holds its world X at +0x90, which ran left to right on screen in one 3-enemy fight

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do (the Debug
  inspector, by-ear session 2026-12-04 (second) on #1447)
- **Sources:** none, see Steps; builds on [`battle-enemy-screen-order-unsettled.md`](battle-enemy-screen-order-unsettled.md)
  and [`battle-enemy-list-maps-hits-to-slots-static.md`](battle-enemy-list-maps-hits-to-slots-static.md)
- **Functions:** none

For #1447 and #750. An enemy's `btl::Unit` (`[[node+0x28]+0x30]` in the package's enemy list) holds a float at `+0x90`
equal to its actor's world X (actor `+0x60`, `+0xa0` and `+0xb0`). In the one fight checked, X grew from the leftmost
enemy on screen to the rightmost. That this holds for every battle camera, and in fights of 2 and of 4 or 5 enemies, is
`[NEEDS VERIFICATION]`: the X axis only matches the screen while the camera faces the same way.

## Evidence

One fight of three Scourge Malmorta, before acting. The list's units and actors were read with the inspector (dumps
kept with the session, not committed). Moving the cursor across the enemies by ear, each "N of 3" named a list index
(N is index + 1), which tied each list index to a side: left = index 1, middle = index 0, right = index 2.

| List index | Unit `+0x8` is the log's `record=` | Unit `+0x28` (actor, RTTI `Actor@gfw`) | Unit `+0x90` | Actor `+0x60`, `+0xa0`, `+0xb0` | Unit `+0x8c` | On screen |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | yes | the middle one's | 1.0 | 1.0 each | 0 | middle |
| 1 | yes | the left one's | -169.0 | -169.0 each | 1 | left |
| 2 | yes | the right one's | 171.4 | 171.4 each | 2 | right |

- Actor `+0x68` (Z) is about -225 to -242 for all three; the actor's floats from `+0x30` look like a transform with
  the position repeated, which is a reading of the dump, not a checked layout `[NEEDS VERIFICATION]`.
- Unit `+0x8c` is the list index itself, not a screen slot. No small integer orders the three left to right.
- Only one snapshot was read, before acting. Whether X stays put through the fight (after a move or an ambush) and
  whether it is set by the first frame of the package update, where the mod takes the list, are
  `[NEEDS VERIFICATION]`; the mod treats every X equal as unread and tries again for a short while.

## Steps

Debug build of `main` at `7260c6f0` with the [inspector](../contributors/how-to/inspect-the-running-game.md) on, this
game build. Take `P` from the message log's `package=0x…` line when the fight's list is taken.

1. For list node `n` (`n` times `0x0` after `P+0x130`): `follow <P+0x130> [0x0 ...] 0x28 0x30 0x0` gives the unit;
   `read <unit> 0x200`. Check that the unit's `+0x8` is the log's `record=` for index `n`.
2. `follow ... 0x28 0x30 0x28 0x0` gives the actor; `rtti` it (`Actor@gfw`) and `read` 0x200 bytes.
3. Move the target cursor left to right, noting each "N of 3" by ear.
4. Decode the floats at unit `+0x90` and actor `+0x60`, `+0xa0`, `+0xb0`; order them against step 3.
5. To settle the open part: repeat in a fight of two enemies and one of four or five, and after an ambush.
