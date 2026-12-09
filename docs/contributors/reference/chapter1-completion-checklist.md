# Chapter 1 completion checklist

Every objective, door, pickup and examine point that our decoded chapter 1 data places, map by map in story order,
with three ticks per row. Part of #627; for #951.

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018). A row is
  only as true as that build.
- **Written from:** `data/fields/chapter1-geometry.json` (now the chapter's files in `data/fields/maps/`),
  `data/fields/chapter1-interactables.json`,
  `data/objectives/story-triggers.json` and `data/scenes/chapter1-scenes.json`; the evidence for each is in
  [`field-geometry-chapter1-static.md`](../../findings/field-geometry-chapter1-static.md),
  [`field-items-chapter1-static.md`](../../findings/field-items-chapter1-static.md),
  [`field-door-positions-static.md`](../../findings/field-door-positions-static.md) and
  [`story-order-from-scripts-static.md`](../../findings/story-order-from-scripts-static.md). Nothing is taken from a
  guide, and no game dialogue is quoted.

## How to use

1. Play (or replay a recorded session of) a map, then tick its rows. One pass can tick some columns and leave others.
2. **Near** ticks when the thing is in the nearby list, **Guide** when guidance (the beacon, auto-walk or the mission
   line) reaches it, **Says** when the mod says what it is rather than a bare "Door" or "Item".
3. Leave a box blank if it wasn't tried. Never tick from memory or from this data alone.
4. Each miss is filed as its own bug (one issue per row or per cause), linked from the row; the ticks stay blank until
   a fix passes. Date and build go in the commit that ticks.
5. A row with no spoken name is still a row: the mod's names for items, doors and examine points come from the game's
   own text at run time (the repo ships ids and label hashes, never text). The Says column is where you write what you
   heard, if it helps the bug.

Other notes: "Label" is the first 8 characters of the MD5 label hash the game's own name tables use. A flag in
"needs" is a story flag, not an item: **no item the story requires is decoded in the repo** `[NEEDS VERIFICATION]`,
so the Required items column below is empty until a pass finds one. The maps' names are from the
[geometry note](../../findings/field-geometry-chapter1-static.md#4-what-the-data-holds-chapter-1); the fort's name in
play is `[NEEDS VERIFICATION]`. Scenes (`data/scenes`) name the trigger that plays them.

Pre-ticked: only Sunlumeo Street's three doors, in Says, from the by-ear pass of 2026-12-05 (Debug, build 548ddc95,
Steam 18330018) that passed `field.doorDestinations` (#1165, commit `6515dbbe`). Everything else is blank.

Objective rows are in story order by step (`0x1166` to `0x1193`). "Step" is the story step a trigger belongs to; "Needs"
is the flag that must be on.

## 1. Sandstorm Barrens (`f_0150_001`, map 137)

Scenes: `e01_004_002m`. No pickups, doors or examine points in the data.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x1167`, entry `init` | `f_0150_001.cnut:init` | [ ] | [ ] | [ ] |
| Objective: step `0x1167`, exit to Main Road (map 151) | `c002` (`collision_002`) | [ ] | [ ] | [ ] |
| Spawn / arrivals | 2 arrivals | [ ] | [ ] | [ ] |

## 2. Main Road (`f_0150_004`, map 151)

Scenes: `e01_005_001`, `e01_006_001`, `e01_007_001`, `e01_008_001`, `e02_001_001m`. No doors, chests or examine points.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x1167`, exit to Sunlumeo Street (map 1, position 10) | `c001` (`collision_001` to `_008`), sets `0x1167`, `0x1168` | [ ] | [ ] | [ ] |
| Optional pickup: Medicinal Herb | `gather_pos_000`, bit 294, item `0x4001` | [ ] | [ ] | [ ] |
| Optional pickup: Medicinal Herb | `gather_pos_001`, bit 295, item `0x4001` | [ ] | [ ] | [ ] |

## 3. Sunlumeo Street (`f_0001_001`, map 1)

Scenes: `e02_002_001`, `d03_006_000`. Objectives:

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x1169`, needs `0x1168` | `Col_e02_002_001` (`collision_e02_002_001`, to map 1 position 11) | [ ] | [ ] | [ ] |
| Objective: step `0x117f`, needs `0x117e` | `Col_Action04` | [ ] | [ ] | [ ] |

Doors (3):

| Row | Id | Label | Leads to | Near | Guide | Says |
|---|---|---|---|---|---|---|
| Door | 1 `KING01_CHURCH01` | `BBE7481C` | map 114 (`f_0030_001`) | [ ] | [ ] | [x] |
| Door | 2 `KING01_INN02` | `1A0C6769` | not in data | [ ] | [ ] | [x] |
| Door | 3 `KING01_MADOUKI01` | `385A34BC` | not in data | [ ] | [ ] | [x] |

Examine points, one row per label (volumes in brackets); no pickups on this map:

| Row | Label | Volumes | Needs / done | Near | Guide | Says |
|---|---|---|---|---|---|---|
| Examine | `17E65710` | `collision_action_001_00` to `_13` (14) | done `0x11f1` | [ ] | [ ] | [ ] |
| Examine | `7082755D` | `collision_action_002_00` to `_04` (5) | done `0x11f1` | [ ] | [ ] | [ ] |
| Examine | `C567EEF5` | `collision_action_004` | needs `0x117e`, done `0x1208` | [ ] | [ ] | [ ] |
| Examine | `4C9B0FE7` | `collision_action_005` | none | [ ] | [ ] | [ ] |
| Examine | `58FAEDCA` | `collision_action_006`, `_009` | done `0x11f1` | [ ] | [ ] | [ ] |
| Examine | `25307F19` | `collision_action_007`, `collision_026` | needs `0x117b` / `0x118b` | [ ] | [ ] | [ ] |
| Examine | `FD98189E` | `collision_action_010` to `_012` | done `0x11f1` | [ ] | [ ] | [ ] |
| Examine | `328BCEF5` | `collision_poster1` to `_3` | needs `0x1193` | [ ] | [ ] | [ ] |
| Examine | `D3368D3B` | `collision_corpse_01` to `_03` | needs `0x1179` / `0x1184` / `0x11fb` | [ ] | [ ] | [ ] |
| Examine | `3B963EBA` | `collision_054` | none | [ ] | [ ] | [ ] |
| Examine | `17930728` | `collision_027` (needs `0x1e7d`) and `collision_003` (an area, not a prompt) | | [ ] | [ ] | [ ] |

## 4. Regalith Grand Cathedral (`f_0001_003`, map 3)

Scenes: `e02_002_002m`, `e02_003_001`, `e04_009_001`, `e04_011_001`, `e04_012_001`, `e04_013_001`, `e04_015_001`,
`e04_017_001`, `e04_017_003m`, `e05_002_002m`.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x1169`, entry `init` | `f_0001_003.cnut:init` | [ ] | [ ] | [ ] |
| Objective: step `0x116a`, needs `0x1168` | `Col_e02_002_002m` (to barracks, map 26) | [ ] | [ ] | [ ] |
| Objective: step `0x1179`, needs `0x1177` | `Col_e04_008_001` (to map 156) | [ ] | [ ] | [ ] |
| Objective: step `0x1187`, needs `0x1186` | `Col_e05_002_001m` | [ ] | [ ] | [ ] |
| Exit, not a story step | `Col_e11_005_001` (to map 18), needs `0x11f2` | [ ] | [ ] | [ ] |
| Door 1 | `KING03_CharnelHouse_Gate`, label `891E1954`, leads nowhere in data | [ ] | [ ] | [ ] |
| Door 2 | `KING03_BARRACK01`, label `A6113AAC`, leads nowhere in data | [ ] | [ ] | [ ] |
| Optional pickup: Gold Beetle | `gather_GoldBug_000`, bit 307, item `0x50af`, flag `0x2116` | [ ] | [ ] | [ ] |
| Examine | `28546D83`: `collision_006`, `collision_055` | [ ] | [ ] | [ ] |
| Examine | `DB2C660D`: `collision_action_004` and `collision_033` to `_044` (13 areas) | [ ] | [ ] | [ ] |
| Examine | `A472382F`: `collision_action_006`, `_008` | [ ] | [ ] | [ ] |
| Examine | `3E543AE7`: `collision_action_007`, `_009` | [ ] | [ ] | [ ] |
| Examine | `D3155C2E`: `collision_013` | [ ] | [ ] | [ ] |
| Examine | `328BCEF5`: `collision_poster1`, `_2` | [ ] | [ ] | [ ] |
| Examine | `D3368D3B`: `collision_corpse_01` | [ ] | [ ] | [ ] |

## 5. The barracks (`f_0011_007`, map 26; no name in the notes)

Scenes: none name it.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x116b`, needs `0x116a` | `Col_e02_003_001` | [ ] | [ ] | [ ] |
| Door back | 1 `BARRACK01_KING03`, label `5F3F5D62`, no position in data | [ ] | [ ] | [ ] |
| Optional pickup: Gold Beetle | `gather_GoldBug_000`, bit 306, item `0x50af` | [ ] | [ ] | [ ] |
| Examine | `2205B2C2`: `collision_001` | [ ] | [ ] | [ ] |
| Examine | `8805CF9B`: `collision_004`, needs `0x116a` | [ ] | [ ] | [ ] |
| Examine | `590C0EF9`: `collision_006`, `_007` | [ ] | [ ] | [ ] |
| Examine | `A33A8001`: `collision_008` | [ ] | [ ] | [ ] |

## 6. Royal Army Camp, the fort (`f_0150_002`, map 138)

Scenes: `e03_004_001`, `e03_004_002m`, `e03_004_004`, `e03_005_001`, `e03_006_001`. Waypoints and a marker for this map
are in `data/objectives/waypoints.json`; the place is `data/objectives/places.json` (region 0, place 1).

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x116e`, door | `door_0001`, sets `0x3c0f`, `0x2937`; leads within the map (position 1) | [ ] | [ ] | [ ] |
| Objective: step `0x116e`, exit | `e_3` (to position 6), done `0x2948` | [ ] | [ ] | [ ] |
| Objective: step `0x116e`, door | `door_0013`, sets `0x2936`, `0x293c` to `0x293e` | [ ] | [ ] | [ ] |
| Door | `door_0004` (id 4), no destination in data | [ ] | [ ] | [ ] |
| Door | `door_0012` (id 12), no destination in data | [ ] | [ ] | [ ] |
| Person | `NPC_001`, label `09D774FC`, needs `0x293c` | [ ] | [ ] | [ ] |
| Person | `NPC_002`, label `E7F09CAE`, needs `0x293d` | [ ] | [ ] | [ ] |
| Person | `NPC_003`, label `3896A747`, needs `0x293e` | [ ] | [ ] | [ ] |
| Examine | `CAFD75B7`: `collision_014`, `_015`, `_017` | [ ] | [ ] | [ ] |
| Optional pickup: Revival Medicine | `gather_pos_000`, bit 3, item `0x401a` | [ ] | [ ] | [ ] |
| Optional pickup: Medicinal Herb (3) | `gather_pos_001`, bit 4, item `0x4001` | [ ] | [ ] | [ ] |
| Optional pickup: Broken Igniter | `gather_pos_002`, bit 5, item `0x412d` | [ ] | [ ] | [ ] |
| Optional pickup: Medicine | `gather_pos_003`, bit 6, item `0x4002` | [ ] | [ ] | [ ] |
| Optional pickup: Magla Pill | `gather_pos_004`, bit 7, item `0x4015` | [ ] | [ ] | [ ] |
| Optional pickup: Medicine | `gather_pos_005`, bit 8, item `0x4002` | [ ] | [ ] | [ ] |
| Optional pickup: Old Coin | `gather_pos_006`, bit 9, item `0x412e` | [ ] | [ ] | [ ] |
| Optional pickup: Medicine | `gather_pos_007`, bit 10, item `0x4002` | [ ] | [ ] | [ ] |
| Objects (crates and the like, not decoded) | `obj_000` to `obj_143` (144) | [ ] | [ ] | [ ] |

Item names follow the order in the [items note](../../findings/field-items-chapter1-static.md) (names from
`ItemConsumable.TBL` and `Item_Message_1.msg`); the order is how this table pairs ids with names.

## 7. Sunshade Row (`f_0001_002`, map 2)

Scenes: `e04_001_003m`, `e04_007_003m`.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Objective: step `0x1175`, needs `0x1174` | `Col_e04_001_003m` | [ ] | [ ] | [ ] |
| Objective: step `0x1176`, door | 21 `KING02_INN01`, label `AEDC106B`, to map 20 (`f_0011_001`) | [ ] | [ ] | [ ] |
| Objective: step `0x1178`, needs `0x1177` | `Col_e04_007_003m` | [ ] | [ ] | [ ] |
| Objective: step `0x118c`, entry | `func_D4_sword` | [ ] | [ ] | [ ] |
| Door | 4 `KING02_MAGIC01`, label `251FE5D4`, no destination | [ ] | [ ] | [ ] |
| Door | 1 `KING02_WEAPON01`, label `F884F77F`, no destination | [ ] | [ ] | [ ] |
| Door | 2 `KING02_ARMOR01`, label `C02970DE`, no destination | [ ] | [ ] | [ ] |
| Door | 3 `KING02_GENERAL01`, label `2196F3B7`, no destination | [ ] | [ ] | [ ] |
| Optional pickup: Gold Beetle | `gather_GoldBug_001`, bit 329, item `0x50af` | [ ] | [ ] | [ ] |
| Examine | `DA7B7672`: `collision_action_001`; `AF8E6E3E`: `_002` | [ ] | [ ] | [ ] |
| Examine | `8AE09300`: `collision_action_003`; `95A4BCFE`: `_007` | [ ] | [ ] | [ ] |
| Examine | `799A9841`: `collision_action_005`; `F00E37DB`: `_006` | [ ] | [ ] | [ ] |
| Examine | `328BCEF5`: `collision_poster1` to `_3` | [ ] | [ ] | [ ] |
| Examine | `D3368D3B`: `collision_corpse_01` to `_03` | [ ] | [ ] | [ ] |

## 8. Desert, tower and study (no trigger of their own)

`f_0195_001` Tradia Desert Entrance (map 389): two area volumes `w_1`, `w_2` and 3 arrivals, no pickups.
`f_0150_005` Watchtower Roof (map 150): no data beyond its mesh.
`f_0016_001` Novelist's Study (map 58): one door back, `backToField`, to `f_0151_004` (map 142), and the rest below.

| Row | Id | Near | Guide | Says |
|---|---|---|---|---|
| Tradia Desert Entrance: area `w_1` | `f_0195_001` | [ ] | [ ] | [ ] |
| Tradia Desert Entrance: area `w_2` | `f_0195_001` | [ ] | [ ] | [ ] |
| Watchtower Roof: arrival | `f_0150_005` | [ ] | [ ] | [ ] |
| Study: door back | 1 `backToField`, to map 142 | [ ] | [ ] | [ ] |
| Study: examine | `C47C37CC`: `collision_002`, `_029` | [ ] | [ ] | [ ] |
| Study: examine | `67195001`: `collision_020`; `5E00B3D7`: `collision_027` | [ ] | [ ] | [ ] |
| Study: examine | `C9A868F6`: `collision_030`, `_031`; `068A80A8`: `collision_032` | [ ] | [ ] | [ ] |

The study's 22 bookshelf access points (no item; each also has a `collision_005` to `_028` volume of the same label),
`gather_pos_006` to `_027`. Tick as one row per shelf; the label ties it to its volume.

| Shelf (bit) | Label | Near | Guide | Says |
|---|---|---|---|---|
| `_006` (349) | `4355961A` | [ ] | [ ] | [ ] |
| `_007` (350) | `92134F6E` | [ ] | [ ] | [ ] |
| `_008` (351) | `3B905952` | [ ] | [ ] | [ ] |
| `_009` (352) | `A09EC5A2` | [ ] | [ ] | [ ] |
| `_010` (353) | `83F413D8` | [ ] | [ ] | [ ] |
| `_011` (354) | `91F247C6` | [ ] | [ ] | [ ] |
| `_012` (355) | `9DCA9364` | [ ] | [ ] | [ ] |
| `_013` (356) | `17F20FF0` | [ ] | [ ] | [ ] |
| `_014` (357) | `11287447` | [ ] | [ ] | [ ] |
| `_015` (358) | `84A3A983` | [ ] | [ ] | [ ] |
| `_016` (359) | `463505E5` | [ ] | [ ] | [ ] |
| `_017` (360) | `2B32FBB9` | [ ] | [ ] | [ ] |
| `_018` (361) | `F1F2F1B5` | [ ] | [ ] | [ ] |
| `_019` (362) | `1D1258ED` | [ ] | [ ] | [ ] |
| `_020` (363) | `C2420241` | [ ] | [ ] | [ ] |
| `_021` (364) | `B8E4DFBE` | [ ] | [ ] | [ ] |
| `_022` (365) | `5E7C93B5` | [ ] | [ ] | [ ] |
| `_023` (366) | `C230C4FE` | [ ] | [ ] | [ ] |
| `_024` (367) | `E7DE92C4` | [ ] | [ ] | [ ] |
| `_025` (348) | `2F3CD6BE` | [ ] | [ ] | [ ] |
| `_026` (347) | `BA0D9E31` | [ ] | [ ] | [ ] |
| `_027` (346) | `BA0D9E31` | [ ] | [ ] | [ ] |

## Outside these ten maps

`data/objectives/story-triggers.json` also holds triggers on maps whose geometry and items we haven't decoded:
`f_0150_006`, `f_0190_001` (step `0x116e`), `f_0151_001`, `_003`, `_004`, `_006`, `_007`, `_008` (`0x1171` to `0x1172`),
`f_3020_001` (`0x1173`), `f_0153_002` to `_021` (`0x117a` to `0x1184`) and `f_0030_001` (`0x118e`). They are not rows
here; each is a gap in chapter 1 coverage to add once its map is decoded.
