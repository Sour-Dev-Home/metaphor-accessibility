# A `.hittbl` row of kind 2 with an `AccessPointName` label is an examine point, and chapter 1's maps lay out no other collectible

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`field-examine-points-name-things-to-examine.md`](field-examine-points-name-things-to-examine.md) and
  [`field-script-exits-open-by-story-flags-static.md`](field-script-exits-open-by-story-flags-static.md)
- **Functions:** none

For #949. The `u16` at `+0x2c` of a `.hittbl` row splits the volumes in two: kind 2 rows are the ones that carry a
prompt's name (`AccessPointName.msg`), kind 1 rows are walk-into triggers that carry none. So the kind 2 rows with such
a label are the field's examine points, the game's prompt on each `[NEEDS VERIFICATION]` by ear. On map 1 they include
things nothing in the unit lists the mod reads stands on (the shop's "Glass Window" row, "Flower Bed", "Candidate
Poster", "Viewing Platform") and a building you can't enter ("Luxurious Inn"). The royal capital's maps (`f_0001_001`
to `_003`, the `KING` maps of the door tables) have empty gimmick (`.gmk`), gem (`.gem`) and action (`.act`) layouts, so
beyond chests, pickups and these points their layout files place nothing else to collect; a thing a script spawns at run
time isn't ruled out `[NEEDS VERIFICATION]`.

## Evidence

- **Kinds against labels.** Over the 1,273 used rows of the 175 fields with both a `.hit` and a `.hittbl`: kind 2 has
  457 rows, 402 with an `AccessPointName.msg` label, 18 with a `MapName.msg` one, 37 with none or another hash; kind 1 has 784, 725 with none,
  44 `MapName.msg` (the exits of the [exits note](field-script-exits-open-by-story-flags-static.md)) and only 15
  `AccessPointName.msg`; kind 0 (29) and kind 3 (3) have none.
- **Map 1.** All 36 kind 2 rows hold an `AccessPointName.msg` label: 14 "Glass Window"
  (`Col_Action01`), 5 "Shop Igniter", 3 "Flower Bed", 3 "Candidate Poster", 3 "Unidentified Corpse", 2 "Luxurious Inn",
  2 "Gauntlet Runner", "View of The Royal Capital", "Accumulator", "Viewing Platform" and "Gate to Outside"
  (`Col_Gate_yoru`, needing flag `0x1e7d`). Its kind 1 rows are the test gates to other places, the camera boxes and the
  `…Stop` walls (`MitubatiStop`, `Col_Church_Rella_Stop_01`, `Col_StreetToWestRoad`): unlabelled but for the test
  gates' `MapName.msg` places and `collision_003`'s "Gate to Outside".
- **Flags.** Many map 1 points need a flag on (`+0x30`, posters `0x1193`, corpses `0x1179`) or off (`+0x32`, the
  windows `0x11f1`), so the mod lists a point only while it is open by the reading of the exits note; the `+0x32` reading
  is medium there, and for these rows `[NEEDS VERIFICATION]`.
- **Chapter 1's other layouts.** `layout/gimmick/f_0001_00{1,2,3}.gmk`, `layout/gem/f_0001_00{1,2,3}.gem` and
  `layout/action/f_0001_00{1,2,3}.act` are 16 bytes each, a header with no rows. The gimmick table
  (`f_0000_000.gmctbl`) names dungeon pieces (`gargoyle_01`, `hitsugi`, `sekihi_1`), the action table climbing and
  crossing points (`up_001`, `down_T_001`, `in_1`/`out_1`); the only gem rows are in the test field `f_2000_001`.
- **Doors.** Map 1's three `.doortbl` rows are the tavern, the igniter shop and the church; the game's lines for
  refusing them are in `field/door_0001_001_KING_01.msg` (`MES_Door_Church_Stop_00`). That these rows are the
  `fldGmcDoor` units the list already says as doors, refused or not, is `[NEEDS VERIFICATION]`. A building with an
  examine point but no door row, which the Luxurious Inn seems to be (`KING01_INN02` may be the tavern or the inn), has
  only its examine point `[NEEDS VERIFICATION]`.

## Steps

.NET SDK 9.0, Python 3.12, 2026-12-03; game found by `Find-MetaphorGame`, `METAPHOR_GAME_EXE` set to it.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk field/source/layout/` lists the
   layout folders and their files.
2. `... -- extract base.cpk` every `layout/collision/*.hit` and `*.hittbl`, `layout/door/*.doortbl`,
   `layout/gimmick/*`, `layout/gem/*`, `layout/action/*`, `EN/message/AccessPointName.msg`, `EN/message/MapName.msg`
   and `EN/message/field/door_0001_001_KING_01.msg`, with `--out extracted/949`.
3. A throwaway Python script outside the repository took the MD5 of every `@label` in the message files, and for each
   `.hittbl` row printed its volume, function, the `u16`s at `+0x2c`, `+0x30` and `+0x32`, its label's text and its
   `.hit` centre, then counted rows by kind and label file.
