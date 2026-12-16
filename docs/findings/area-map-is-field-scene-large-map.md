# The area map is open while the field's scene is `fldScene_LargeMap`; its rows are the area's shortcuts

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-state-map-session6-2026-11-17.md`](../raw-sources/field-state-map-session6-2026-11-17.md) (the
  scene's class read live), [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [the Royal Virtues scene](royal-virtues-screen-is-field-scene-4-static.md) (the scene machine),
  [enemy name serials](battle-banner-enemy-name-serials-static.md) (the files before and after), and six message logs
  of 2026-11-23 to 2026-12-15, kept locally
- **Functions:**
  - fldScene_LargeMap vtable | 0x1802028 | .udata | Field | known only | The field scene of the large map; five slots. | finding
  - fldScene_LargeMap::vf1 | 0x5f1aa0 | .ecode | Field | known only | On entry: hands the map id to the large map's component to open. | finding
  - fldScene_LargeMap::vf3 | 0x5f1b30 | .ecode | Field | known only | Each frame: done when the component has closed; with a place picked, it starts a move there. | finding
  - unnamed, at 0x5f18a0 | 0x5f18a0 | .ecode | Field | known only | Finds the large map's component in the UI registry. | finding
  - unnamed, at 0xfc4da0 | 0xfc4da0 | .ecode | Field | known only | Opens the component on a map id; scripts call it too. | finding

For #2025. The field's current scene, the class of `[[[fldScene_Root]+0x10]+0x10]` that the mod already reads, is
`fldScene_LargeMap@fld@app` from the area map's opening until it closes, and the map's heading is fetched by serial with
flags 6 just after it begins. The mod says the map from those two (`AreaMapScreen`, testing setting `areaMap`).

## Evidence

- **The scene spans the map.** Six logs hold a close animation of `TownMapLayout@ui@app`, one each, and the same six,
  of all the message logs kept, hold a span of this scene, one each. In the five whose log reads the scene often, it begins 20
  to 26 ms after the field's bars animate away and is last read 25 to 35 ms after the close animation:

  | Log | Map id | Scene first to last read (ms) | Close animation (ms) | Rows | Heading serial |
  |---|---|---|---|---|---|
  | 2026-11-23 | 1 | 745495 (one read) | 745570 | 1 | 545 |
  | 2026-11-30 | 1 | 2890006 to 2890708 | 2890678 | 1 | 545 |
  | 2026-12-01 | 1 | 2533359 to 2533988 | 2533958 | 1 | 545 |
  | 2026-12-06 | 20 | 294655 to 298093 | 298068 | 15 | 546, then 547, 546, 545, 657 as the cursor moved |
  | 2026-12-08 | 1 | 323188 to 323985 | 323952 | 1 | 545 |
  | 2026-12-15 | 1 | 758233 to 760329 | 760296 | 1 | 545 |

- **The scene opens and waits for the map.** `vf1` asks the UI registry for a component (`0x5f18a0`, by the type
  descriptor at `0x2bbd628`) and hands it the map id; `vf3` returns done once that component's slot at `+0x48` says so.
  That it is `UUIC_Field_LargeMap@ui@app` (vtable `0x2258ed0`) is inferred from the names and the neighbouring code
  addresses `[NEEDS VERIFICATION]`. `vf1`, `vf3` and the finder are read, never hooked.
- **The heading.** Each log fetches one `MapName.msg` serial with flags 6, 39 to 65 ms after the scene's first read (in
  2026-11-23's, whose scene read is late, before it). On 2026-12-15 that message's text slides in 6 ms later at the
  left, under the region's name, and once more at the right, the one row. It names the part of the town the map shows, not always the player's map: on map 20, an inn, it was
  546, the street outside.
- **`MapName.msg` is serials 543 to 1081.** `EnemyName.msg` is 122 to 542 and `ClassName.msg` starts at 1082; the file
  compiles to 539 messages. Position 2 is serial 545 and is the name drawn on 2026-12-15.
- **The rows are shortcuts.** The 15-row map fetched its rows' names with flags 14: `MapName_Shortcut_nn` labels (shops,
  the inn, the tavern), the streets' own names, and row 0, the Gauntlet Runner (serial 656). The one-row map fetched only
  its street, so that row is the street itself. The cursor input, class RVA `0x22045e8`, flags `0x46`, names no screen;
  it carries index, top and count, so the rows can be followed.
- **Confirm moves the player.** On 2026-12-06 Confirm on row 0 closed the map, and the next map read was 114, the
  Gauntlet Runner. `vf3` agrees: with a place picked it calls the map change `0x563c50`; with none it only ends. What
  Confirm does on a row for where the player already is wasn't pressed `[NEEDS VERIFICATION]`.
- **Back closes it.** In five logs the press before the close is pad `0x2000` (B), and the map draws "Back". That it is
  the Cancel action (5) after a remap, and on a keyboard, is `[NEEDS VERIFICATION]`. RB, which opened the map, didn't
  close it (2026-12-01, 2533522 ms).
- **Not covered.** The script functions `MapOpen` (`0x90b9d0`) and `MapOpenWithID` (`0x90ba40`) call the same opener
  without this scene, so a map a script opens is not this signal.
- **A dungeon's map** is another layout, `DungeonMapLayout@ui@app`: it closes eight times in four logs of 2026-11-22 and
  2026-11-23, with no read of this scene near, as those logs read the scene rarely or never. Whether it uses this scene
  too, and so says the same line, is `[NEEDS VERIFICATION]`.

## What the next session must check

With `areaMap` on, in two towns: open the map, hear "Map", the area and the button; press that button and the map
closes. Try it once on the keyboard. Note whether the D-pad or stick moves anything.
Open a dungeon's map once and note whether the line is said there too.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), JDK 25.0.5+8, build above, 2026-12-16.

1. `vtable app::fld::fldScene_LargeMap`; `decompile 0x5f1aa0`, `0x5f1b30`, `0x5f18a0`, `0x5f1960`, `0xfc4da0`;
   `callers 0xfc4da0`, `0x5f18a0`; `vtable app::ui::UUIC_Field_LargeMap`.
2. In every kept `message-log.txt`: the lines naming `TownMapLayout`, `DungeonMapLayout` and `class=fldScene_LargeMap`, then by their times
   the `resolve`, `cursor`, `input` and `locks` lines between. The scene's class there is the dev log's copy of a read
   every build makes.
3. `MapName.msg`, extracted from `base.cpk`: its `@` labels counted from 0.
