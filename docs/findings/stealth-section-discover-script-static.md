# The mine's stealth section is map 145's, marked by an enemy-discover script that two trigger volumes register and drop

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline: field scripts disassembled with our Squirrel reader
  (`tools/Metaphor.FieldGeometry --script-calls`). No executable code was read; nothing here was seen in the running
  game
- **Sources:** none, see Steps; builds on
  [`dungeon-mechanisms-static.md`](dungeon-mechanisms-static.md) (trigger volumes and the flags they set) and
  [`mine-walk-stage-by-stage-static.md`](mine-walk-stage-by-stage-static.md) (the mine's stages)
- **Functions:** none

For #2144. A field script marks a stealth section by calling `FldEntryEnemyDiscoverScript_Register(<function>,
<enemy table no>)`: from then on, the named script function runs when that enemy discovers the player. In the released
fields one section does this from a trigger volume: map 145 (`f_0151_007`), the cavern after map 144. Its `e_1` volume
registers it and sets `0x2a16` and `0x3c13`; its `e_2` volume drops it and sets `0x2a04` and `0x3c14`. Map 144
(`f_0151_006`), where the 2026-12-17 by-ear session placed the sneak-past, registers nothing.

## Evidence

Map 145's collision script (`collision/f_0151_007`):

| Function | Calls that matter |
| --- | --- |
| `e_1` (volume) | a scene, then `EnemySetUp_ALL()`, `FldPlayerSetActionLock(True)`, `BitOn` `0x2903`, `0x2a16`, `0x3c13` |
| `EnemySetUp_ALL` | `FldEntryEnemyDiscoverScript_Register` with `Hakken1` to `Hakken4` for enemy table nos `0xf9` to `0xfc`; `FldEnemySetTargetActive(<each>, False)` |
| `e_2` (volume) | `BitOff` `0x2903`, `EnemySetUp_Clear()`, then `BitOn` `0x3c14`, `0x2a04` and a map change to 146 |
| `EnemySetUp_Clear` | `FldEntryEnemyDiscoverScript_Unregister` of `Hakken1` to `Hakken4`; `FldEnemySetTargetActive(<each>, True)` |
| `e_4` (volume) | the dragon's fight (battle `0x26c`); deletes five enemies, `FldPlayerSetActionLock(False)`, `BitOff` `0x2903`, `BitOn` `0x3c14`, `0x2a04`; it drops no discover script |

Being seen fails the section. Map 145's entry script (`entry/entry_0151_007`) holds `Hakken1` to `Hakken4`, each calling
`EnemyHakken(<table no>)`, which plays a short scene, sets the party with `DNG_G_SetFormation` at the same position and
pose as `e_1` leaves them, registers the four discover scripts again and sets `0x2903` again. So the player goes back to
the section's start, and the section's flags don't change (`0x3c13` stays set, `0x3c14` stays clear).
"Discover" is read from the call's name and the scripts around it: when the engine counts the player as discovered is
`[NEEDS VERIFICATION]`, and so is which of the field's enemies table nos `0xf9` to `0xfc` are (the `.enm` ids in
`data/fields/field-enemies.json` run 1 to 9).

Neither `e_2` nor `e_4` reads a flag first, so whether they are two ways out of the section or follow one another
is `[NEEDS VERIFICATION]`; either one sets the end flags, so either closes the window.

So the section is bounded by story flags: under way while `0x2a16` and `0x3c13` are set and `0x2a04` and `0x3c14` are
clear. `0x2903` isn't a stealth marker of its own: the shared helpers every script carries (`DNG_G_ACTION_TABOO`, the
slide-door warps) set and clear it too, and `EnemyHakken` clears it for its scene.

Other registrations, not taken:

- The shared library every field script carries (some 640 copies) registers through `DNG_G_EnemySetUp_Sneak`, called
  by `DNG_G_D7_NPC_TALKEDEVENT` and `DNG_G_EnemyHakken`, dungeon 7's helpers. No released field's trigger volume calls
  them.
- Dungeon `f_0156` registers through the shared helpers on several released fields: `DNG_G_EnemySetUp_Sneak` from
  `init/fini_0156_005` and `_007`'s `pre_fadein_init` (on map entry), `DNG_G_EnemySetUp_Sneak_Down` from
  `gimmick/gimmick_0156_002`, `_005` and `_007`'s `setup`, and their `e_2` volumes swap registrations
  (`f_0156_005`'s drops `Hakken7`, `Hakken8` and registers `Hakken5`, `Hakken6`; `f_0156_007`'s drops `Hakken4` and
  registers `Hakken9`). That looks like stealth too, but it starts on map entry with no volume and no start flags, so
  the generator leaves it out; whether, and between which flags, it is a stealth section is `[NEEDS VERIFICATION]`.
  The maintainer scoped the warning to the mine's section.

Outside the shared library's copy, map 144's scripts (`collision`, `door`, `gimmick` and `init` `_0151_006`) call
neither `FldEntryEnemyDiscoverScript_Register` nor any `EnemySetUp` function. Its entry scene turns the field's enemies' AI on
(`FldEnemyAllSetAIActive(1)`), as many fields do. Whether the by-ear session's "map 144" was the cavern of map 145 is
`[NEEDS VERIFICATION by ear]`; a note on #2143 already put the tunnel on map 145, and
[`chapter1-area-descriptions-after-the-first-boss-static.md`](chapter1-area-descriptions-after-the-first-boss-static.md)
left both open.

`tools/Metaphor.FieldGeometry --stealth` reads this into `data/fields/stealth-sections.json`: for each released field,
the one trigger volume that reaches `FldEntryEnemyDiscoverScript_Register` (directly or one level into the script's own
functions, never a `DNG_` helper), the volumes that reach `..._Unregister`, and the flags between. Over the released
fields it finds map 145 alone. The mod's enemy-close warning speaks only while that window is open
(`src/Metaphor.Features.Field/StealthSections.cs`).

## Steps

.NET SDK 9.0, 2026-12-20. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the header.

1. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- --script-calls base.cpk
   FldEntryEnemyDiscoverScript_Register,FldEntryEnemyDiscoverScript_Unregister` lists every registration by script
   and function. `... --script-calls base.cpk '*'`, with its output kept outside the repository, gives every
   function's calls: grep it for `collision/f_0151_007`, `entry/entry_0151_007` and `_0151_006`.
2. `... --script-calls base.cpk DNG_G_EnemySetUp_Sneak,DNG_G_EnemySetUp_Sneak_Down` for the shared helpers' callers;
   `... --script-calls base.cpk BitOn,BitOff 0x2903` for the flag's other setters.
3. Volumes and their functions: `data/fields/maps/f_0151_007.json` (`e_1`, `e_2`, `e_4` among eight).
4. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --stealth base.cpk` writes the data file; `--check`
   compares it.
