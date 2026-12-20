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
(`f_0151_006`), where the 2026-12-17 by-ear session placed the sneak-past, registers nothing. Dungeon `f_0156`
registers through the shared helpers instead, with no trigger volume: three more sections, on maps 212, 215 and 217
(#2384, [below](#dungeon-7s-sneak-sections-f_0156)).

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
- Dungeon `f_0156` registers through the shared helpers: see the next section.

Outside the shared library's copy, map 144's scripts (`collision`, `door`, `gimmick` and `init` `_0151_006`) call
neither `FldEntryEnemyDiscoverScript_Register` nor any `EnemySetUp` function. Its entry scene turns the field's enemies' AI on
(`FldEnemyAllSetAIActive(1)`), as many fields do. Whether the by-ear session's "map 144" was the cavern of map 145 is
`[NEEDS VERIFICATION by ear]`; a note on #2143 already put the tunnel on map 145, and
[`chapter1-area-descriptions-after-the-first-boss-static.md`](chapter1-area-descriptions-after-the-first-boss-static.md)
left both open. Since #2384 the area descriptions (`data/fields/area-descriptions.json`) call map 145, not 144, a
sneak-past stretch, and a test holds every description that says so to a map in the data file below.

## Dungeon 7's sneak sections (`f_0156`)

For #2384. The dungeon's scripts open `message/field/dng_D07_*.msg`, so the shared helpers named `D7` are its own.
Three of its fields are stealth sections: the player stuns each patrolling enemy from behind, and being seen starts a
fight.

| Map | Field | Starts | Ends | Under way while |
| --- | --- | --- | --- | --- |
| 212 | `f_0156_002` | each of four NPCs' `talk01` (`npc/npc_D07_02_01_2` to `_04_2`) calls `DNG_G_D7_NPC_TALKEDEVENT` with its own flag (`0x2e43` to `0x2e46`); it sets that flag and starts the section once all four are set | `DNG_G_D7_2_EN_END` | `0x2e62` set; `0x2e15`, `0x3c42` clear |
| 215 | `f_0156_005` | `init/fini_0156_005`'s `pre_fadein_init`, while `0x2e19` is clear | `DNG_G_D7_5_EN_END` | `0x2e62` set; `0x2e3e`, `0x3c45` clear |
| 217 | `f_0156_007` | `init/fini_0156_007`'s `pre_fadein_init`, while `0x2e1c` is clear | `DNG_G_D7_7_EN_END` | `0x2e62` set; `0x2e3d`, `0x3c46` clear |

- **Start.** Each start sets `0x2e62`, sets counter `0xeb` to the number of enemies (3, 7 and 8) and calls
  `DNG_G_EnemySetUp_Sneak(Hakken<n>, Break<n>, <table no>)` per enemy, which calls
  `FldEntryEnemyDiscoverScript_Register`, `FldEnemySetTargetActive(<enemy>, False)` and `FldEnemySetAccessGmc` with
  `AccessPointName_DNG_GLOBAL_ACTION_STUN`. Only these three set `0x2e62` (`--script-calls ... BitOn 0x2e62`). The
  talk also sets `0x3c41`; map 215's entry scene sets `0x3c44` after it. `init` turns on
  `DNG_G_ACTION_TABOO_D7_Stealth(True)` while the map's end flag (`0x2e3e`, `0x2e3d`) is clear, which calls
  `FldBgmSetForceFastBattle(True)`.
- **Stunning an enemy.** Each `Break<n>` in `entry/entry_0156_<b>` calls `DNG_G_EnemyBreak_Sneak(<table no>, <flag>,
  <b>, ...)`, which unregisters the enemy's discover script and counts `0xeb` down. At zero it calls
  `DNG_G_D7_2_EN_END`, `_5_` or `_7_` by its third argument (2, 5 or 7, the field's number; its instructions compare
  the argument with each).
- **End.** Each `EN_END` clears `0x2e62` (`_7_` also `0x2e63`), turns the stealth rules off
  (`DNG_G_ACTION_TABOO_D7_Stealth(False)`), and sets its own two flags (`0x2e15` and `0x3c42`; `0x2e3e` and `0x3c45`;
  `0x2e3d` and `0x3c46`), which nothing else sets, and `0x2906`, which many functions set.
- **Being seen.** Each `Hakken<n>` calls `DNG_G_EnemyHakken`: a scene, then `DNG_G_callbattle(0xe0)`. When
  `BtlGetResult()` returns 3 it sets the enemies up again (`DNG_G_EnemySetUp_Re`), sets `0x2903` and calls
  `GAMEOVER_SCRIPTEVENT`; any other result goes on to that enemy's `Break<n>`, as if it had been stunned. What result
  3 is, so whether losing or fleeing ends the game, is `[NEEDS VERIFICATION]`.
- **Mid-section.** `collision/f_0156_005`'s `e_2` drops `Hakken7`, `Hakken8` and registers `Hakken5`, `Hakken6`;
  `f_0156_007`'s drops `Hakken4` and registers `Hakken9`. `gimmick/gimmick_0156_<b>`'s `setup` calls
  `DNG_G_EnemySetUp_Sneak_Down` for each enemy, which registers nothing: it lays an enemy whose flag says it was
  stunned back down.

The entry scene registers only while `0x2e19` (or `0x2e1c`) is clear, and the scene itself sets it. Whether the
registrations outlast leaving the map and coming back mid-section is `[NEEDS VERIFICATION]`: the flags stay, so the
warning would still speak there even if the game no longer watched for the player. Whether `FieldUnit.Stunned`
reads an enemy stunned here as stunned, so the warning drops it, is `[NEEDS VERIFICATION by ear]`.

`tools/Metaphor.FieldGeometry --stealth` reads this into `data/fields/stealth-sections.json`: for each released field,
the one trigger volume that reaches `FldEntryEnemyDiscoverScript_Register` (directly or one level into the script's own
functions, never a `DNG_` helper), the volumes that reach `..._Unregister`, and the flags between. Over the released
fields it finds map 145 alone. Since #2384 it adds the sections registered outside a volume
(`tools/Metaphor.FieldGeometry/StealthSectionEntryScan.cs`): their start and end functions are the table above, the
one part written by hand, and their flags are read from the scripts: the flags the start sets (two calls deep, through
the shared helpers) that the end clears, and those the end sets that no other function of the start's script sets. The
start must still reach the registration, or the section drops out. The mod's enemy-close warning speaks only while a
section's window is open (`src/Metaphor.Features.Field/StealthSections.cs`).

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
5. Dungeon 7, from step 1's full output: filter each `f_0156` script's lines against those of a script that is the
   shared library alone (`gimmick/gimmick_0156_001`) to see its own calls. `... --script-dump base.cpk
   init/fini_0156_005 init pre_fadein_init`, `... entry/entry_0156_005 DNG_G_EnemyBreak_Sneak` and
   `... entry/entry_0156_005 DNG_G_EnemyHakken` give the branches quoted above (output kept outside the repository).
   `... --script-calls base.cpk BitOn,BitOff 0x2e62` (and each end flag) for their setters.
