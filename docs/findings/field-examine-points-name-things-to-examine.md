# A map's examine volumes carry the prompt's name and sit on the objects that talk, so the nearby list can name them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** none, see Steps; builds on
  [`field-layout-tables-name-people-and-examine-points-static.md`](field-layout-tables-name-people-and-examine-points-static.md)
  and [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md)
- **Functions:** none

For #687. A `.hittbl` row's first 16 bytes are the MD5 of a prompt label, and the row's volume name (`+0x40`) is a
`.hit` record whose centre is at `+0x44`. Joined, they give each examine point's words and place. On map 1 some of
the people layout's rows sit on such a point: three `.npc` rows lie 0, 1 and 5 units from the three "Unidentified
Corpse" volumes, which fits their being the corpses `[NEEDS VERIFICATION]`. So a thing the nearby list says as "Something to examine" can take the name of the labelled volume
nearest it. That every object that talks sits within 250 units of its point, and that the game compiles the label into
the text the mod reads, are `[NEEDS VERIFICATION]` by ear (`field.examineNames`).

## Evidence

Map 1 (`f_0001_001`), English `AccessPointName.msg`:

- **Rows.** 65 `.hittbl` rows: 37 hold the MD5 of an `AccessPointName.msg` label, 3 a `MapName.msg` label (the
  [layout note](field-layout-tables-name-people-and-examine-points-static.md)), the rest the empty string's MD5
  (`d41d8cd9…`) or another hash. All 37 name a `.hit` volume: `collision_action_001_00` to `_13` "Glass Window",
  `collision_action_002_00` to `_04` "Shop Igniter", `collision_poster1` to `3` "Candidate Poster",
  `collision_corpse_01` to `03` "Unidentified Corpse", `collision_action_010` to `012` "Flower Bed", and others.
- **Spacing.** Same-named volumes stand apart: the shop windows' centres are 286 to 532 units apart along one wall,
  the igniter's 374 to 392. A radius of 250 keeps one thing from taking a neighbour's point; volumes' sizes (`.hit`
  `+0x68`, three `float`s such as 500, 300, 100) are not decoded `[NEEDS VERIFICATION]`.
- **Objects on points.** Of the 113 `.npc` rows, `npc_0001_001_KING_38_02` is 0 units across the ground from
  `collision_corpse_01`, `KING_39_01` 1 from `collision_corpse_02` and `KING_09_01` 5 from `collision_corpse_03`. People
  stand nearer than 250 to some points too (`KING_09_02` 95, `KING_38_01` 122, a passer-by 130 from a flower bed), so
  only things already said as something to examine take a point's name.
- **Objects (`fldGmcObject`) don't name themselves.** `layout/obj/f_<a>_<b>.obj` rows (`OBJ\0`, `0xa0` bytes from
  `+0x10`) hold an index, a layout name (`obj_000`), a position and model numbers; `obj/f_0000_000.objtbl` (`OBJTBL`)
  holds numbers only. Neither holds a label, so an object, too, can only borrow a point's name. Map 1's `.obj` is empty.

## Steps

.NET SDK 9.0.319, Python 3.12.10, 2026-12-03; game found by `Find-MetaphorGame`.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` of
   `COMMON/field/source/layout/collision/f_0001_001.hit`, `.hittbl`, `layout/npc/f_0001_001.npc`,
   `layout/obj/f_0011_001.obj`, `layout/obj/f_0000_000.objtbl` and `EN/message/AccessPointName.msg`, `--out
   extracted/687`.
2. A throwaway Python script outside the repository took the MD5 of every `@label` in the message file, matched each
   `.hittbl` row's first 16 bytes against them, joined the row's volume name to the `.hit` record of that name, and
   measured each `.npc` row's distance across the ground (x, z) to the nearest named volume.
