# The `MapIcon_*_Quest_*` markers are field-map icons shown while a quest is accepted, not world-map icons

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), joined with the repository's generated quest, travel and world model files
- **Sources:** none, see Steps; builds on [`side-quests-static.md`](side-quests-static.md),
  [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md),
  [`travel-map-pin-jump-static.md`](travel-map-pin-jump-static.md) (the panel's quest count) and
  [`world-map-destination-panel-static.md`](world-map-destination-panel-static.md) (the panel's quest rows)
- **Functions:** none

For #2242. `script/map/mapIconPointLink.cnut` has 15 `MapIcon_<node>_Quest_<id>` functions. Each shows its icon while
`Quest_GetStatus(<id>)` is 2, accepted, and each icon is a point on a field's own map, on the floor the quest's target
is on. So they are field-map markers for a quest under way. None says a quest is there to take or to hand in, and none
is on the travel map.

## Evidence

- **The rule.** All 15 functions make one call, `Quest_GetStatus` with their own number, and compare it with 2 by `EQ`.
  State 2 is accepted ([calendar note](calendar-date-time-and-quests-static.md#3-quests)).
- **The places.** Each name is on one point of one `map_icon_point` file, kind 6. All 15 fields are the field of the
  quest's script site (or person) in `data/quests/quests.json`:

| Quest | Icon's field | Destination's field |
|---|---|---|
| 8 | `f_0173_032` | `f_0173_031` |
| 14 | `f_0184_002` | `f_0184_001` |
| 21 | `f_0175_012` | `f_0175_011` |
| 40, 97 | `f_0178_042` | `f_0178_041` |
| 41, 98 | `f_0178_012` | `f_0178_011` |
| 42, 99 | `f_0177_002` | `f_0177_001` |
| 46 | `f_0180_002` | `f_0180_001` |
| 63 | `f_0174_012` | `f_0174_011` |
| 80 | `f_0181_012` | `f_0181_011` |
| 89 | `f_0183_042` | `f_0183_041` |
| 100 | `f_0157_011` | `f_0157_001` |
| 113 | `f_0186_002` | `f_0186_001` |

- **No fallback target gains from them.** All 15 quests' targets were already proven by a script site or a person; none
  is placed only by a destination's arrival.
- **The travel map's own quests.** Its panel is handed a list of up to three quests per destination, and the mod's list
  keys already read their count. What fills that list isn't read: this worker had no Ghidra, and the list itself is game
  memory the mod doesn't read. So the mod works the states out itself
  (`src/Metaphor.Features.Field/TravelQuests.cs`): in state 2 a quest is at its target's field, in state 3 at its
  turn-in, and in state 0 or 1, with its flags passing, at its giver or the bounty clerk. That this matches the panel's
  rows is [NEEDS VERIFICATION].
- **Cities.** A destination is matched by its name's label (`data/travel`). A city's fields `f_000N_*` and interiors
  `f_001N_*` count for `f_000N_001`: the world model's exits lead from those destinations to `f_0001_002`, `_003`,
  `f_0011_007`, `f_0002_001`, `f_0012_002`, `f_0005_002` to `_004` and `f_0015_007`. For `f_0003_003` and `f_0013_010` no
  exit chain was found (the control: the same walk, step 4, found the fields above), so those two rest on the
  numbering [NEEDS VERIFICATION].
- **What no destination says.** By the same join over `quests.json` (the control: the other quests resolve):
  - to hand in: quests 30 to 32 and 59 turn in at field scripts on `f_0156_003`, `_006`, `_008` and `f_0016_001`,
    none a destination's field; a quest with an empty `ends.turnIn` (97 to 100 among them) is never "to hand in";
  - in progress: quests 1, 3, 4, 6, 29 and 52 target `f_0153_002`, which is no destination's field.
  The list keys then keep the game's bare count.

## Steps

.NET SDK 9.0, 2026-12-21, `METAPHOR_GAME_EXE` set:

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk --out extracted/w
   COMMON/field/source/script/map/mapIconPointLink.cnut`, and the same for every `map_icon_point` file that
   `list base.cpk map_icon_point/` prints.
2. `grep -aoE 'MapIcon_[A-Za-z0-9_]+_Quest_[0-9]{4}'` over the script and the layout files: 15 names, each once in a
   `mip` file.
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk map/mapIconPointLink <the 15
   names>`.
4. A throwaway Python script read each `mip` entry's name, kind and file (layout in
   [the icon points note](objective-map-icon-points-static.md#the-file)) and joined the field with `quests.json`; another
   walked `data/fields/maps/*.json` from each destination's field, following every door's and volume's `to.field`
   and not walking on past another destination's field.
