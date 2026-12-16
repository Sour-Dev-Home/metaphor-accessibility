# A dungeon field's first kind-5 point waits for a flag that a volume on the same field sets, which the collision script names

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.FieldGeometry`
  and the mod's own readers), nothing extracted to disk; only numbers, ids and names are written
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md) and
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md)
- **Functions:** none

For #2022: on `f_0153_004` (map 159), entered in objective row 11, the objective key had no target.

## Evidence

1. **The gap.** `fini_0153_001`'s `init` sets dungeon flag `0x3c16`. `f_0153_004`'s three kind-5 points have the indices
   of `0x3c17`, `0x3c18` and `0x3c19`, and a point is current only while its flag is the top one
   (`DungeonMissionFlags`), so on entry none is.
2. **The volume.** `f_0153_004.cnut`'s function `e_2` calls `BitOn` with the constants `0x2b08` and `0x3c17`. The
   `.hittbl` row of volume `e_2`, at (3581, 1141, 7862), names that function and `0x2b08` as the flag its firing sets.
   #1870's story events have the same.
3. **Every field.** The call reads as three instructions in a row: `PREPCALLK` of the constant `BitOn`, one `LOADINT`,
   `CALL`. Over the 375 fields of `data/fields/maps`, 28 pairs of a volume and a dungeon flag
   (`0x3c0c` to `0x3c98`) read this way. In chapter 1's fields: `f_0151_007` `e_1` (`0x3c13`), `e_2` and `e_4`
   (`0x3c14`); `f_0153_004` `e_2` (`0x3c17`), `e_3` (`0x3c18`); `f_0153_013` `collision_021` (`0x3c1f`),
   `collision_023` (`0x3c21`); `f_0153_014` `e_1` (`0x3c22`); `f_0153_016` `e_1` (`0x3c24`).
4. **What the mod does with it.** With no marker and no story trigger on the field, the key guides to the open volume
   that sets the flag right after the top one (`DungeonStages`). Other flags are left alone: a door, a field's entry or
   another field may have to set one first.
5. **Routes.** On map 159 the mod's planner finds a route to `e_2` from arrivals 0, 2, 3 and 7, the entrance among
   them, and none from the other seven, which are further up.

That walking into `e_2` sets the flag, and that the engine checks the row's flags first, is `[NEEDS VERIFICATION]`: no
play log holds it yet.

## Steps

.NET SDK 9.0.319, 2026-12-16, main `8e56569b`; `METAPHOR_GAME_EXE` set to the Steam install, its SHA-256 matching the
header.

1. The flags: a throwaway program read each field with `FieldExitSource.Stages` over `base.cpk` and printed the volumes;
   for `e_2` it also listed the function's instructions (`SquirrelScript.Read`).
2. The routes: the same program asked `NavRoutePlanner.Plan` from each arrival in `data/fields/maps/f_0153_004.json` to
   `DungeonStages.Next`'s volume with the dungeon flags up to `0x3c16` on.
3. The walk: `RealMapsTests.TheObjectiveKeyLeadsOnFromTwoChapterOneMapsWithNoMarker`, which runs where the game's
   archive is.
