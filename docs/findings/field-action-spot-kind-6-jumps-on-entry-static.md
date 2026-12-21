# A kind 6 action spot jumps the player to its landing as soon as they step in: map 223's climb

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored folders; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`field-action-spots-join-areas-static.md`](field-action-spots-join-areas-static.md) (the table, the pairing and kinds
  1 to 3)
- **Functions:**
  - fldActionHit::vf3 | 0x6a3860 | .ecode | Field | known only | An action spot's update: for kind 6, the player in its volume starts the action, with no prompt. | finding
  - unnamed, at 0x6a31f0 | 0x6a31f0 | .ecode | Field | known only | Does a spot's action, by the row's kind: kind 6 starts act 0x2a. | finding
  - fldChara::vf1 | 0x645d60 | .ecode | Field | known only | Registers the character acts: 0x2a beside class fldCharaAct_DashJump. | finding
  - fldCharaAct_DashJump::vf1 | 0x6040d0 | .ecode | Field | known only | The act's start: takes the kind 6 spot the player stands in and its landing. | finding

For #2387. A kind 6 row of the action table is a jump the game starts by itself: once the player is inside the spot's
volume, the act `0x2a`, beside the class `fldCharaAct_DashJump`, carries them to the landing the row names. No prompt,
no press, no facing test and no story flag. It goes one way. Only map 223 (`f_0156_013`) has kind 6 rows: 26 of them.

## Evidence

**Only map 223.** Of the action table's rows (`f_0000_000.acttbl`, layout in the finding above), the 26 of kind 6 are
all field 156, 13; the one kind 7 row is `f_2000_001`'s, a test field. No other field has a kind 6 row.

**What sets it off.** In `fldActionHit::vf3`, after the volume test (`0x13eb690` on the spot's volume), a row of kind 6
leaves at once: inside the volume, and with the player's word at `+0x34cc` zero, it calls `0x6a31f0`; outside, it does
nothing. The facing test, the camera test and the flag test that kinds 1 to 3 pass, and the prompt that follows them,
come after that branch, so kind 6 never reaches them. What `+0x34cc` holds is `[NEEDS VERIFICATION]`; the same word
gates the prompt for kinds 1 to 3.

**What it does.** `0x6a31f0`'s case 6 starts character act `0x2a`, as cases 1 and 2 start `0x22` and `0x23`. In
`fldChara::vf1` the act registered with id `0x2a` is built from the vtable of `app::fld::fldCharaAct_DashJump` (RTTI at
`0x1806000`, referenced only there). The act's start, `fldCharaAct_DashJump::vf1`, walks the field's action hits, takes
the first of kind 6 whose volume holds the player, then the landing `0x6a3730` finds for it (the row's second name) and
both volumes. So the jump goes from the spot to the row's landing. Its path through the air and where exactly the
player stands after it are `[NEEDS VERIFICATION]` by ear.

**Map 223 sets the paths.** `fini_0156_013.cnut`'s `pre_fadein_init`, when flag `0x2dfb` (11771) is set, calls
`set_jump_path` for `j1` to `j12` with path numbers 1 to 12; `set_jump_path` calls `FldActionHitGetUidByLayoutName`
and `FldActionHitSetDashJumpFollowPath(uid, true, path)`. The first visit (`0x2dfb` clear) plays `e08_021_102m`, sets
`0x2dfb` and reloads map 223 (`DNG_G_callfield(223, 0)`), so the paths are set whenever the player can move. The `o_j`
spots get no path. `post_fadein_init` also calls `FldPlayerSetIsForceDash` and `FldPlayerSetIsForceMove`, which by name
keep the player running `[NEEDS VERIFICATION]`.

**The spots** (`data/fields/maps/f_0156_013.json`'s `crossings`, areas by the world model):

| Spots | From area to area | What the landing is |
|---|---|---|
| `j1` to `j11` | 9→6, 6→3, 3→1 (`j3`, `j4`), 1→4, 4→5 (`j6`, `j7`), 5→17, 17→2, 2→7, 7→16 | 175 to 1,540 units higher, on the next ledge up; `j9` lands 5,820 lower |
| `j12` | 16→0 | 2,213 higher, past `e_2` |
| `o_j1` to `o_j14` | from the ledges of areas 1 to 10 (`o_j10` on none) | on no walkable area, 1,430 to 3,260 units lower |

The arrival (area 9) reaches `e_2` (area 16, to map 221) over `j1`, `j2`, `j3` or `j4`, `j5`, `j6` or `j7`, `j8`, `j9`,
`j10` and `j11`. The map's three `death` volumes (`d1` to `d3`, 29,997 across) lie under the climb. Their function,
`death`, on the branch that sets its flag, fades out, plays a line of Gallica's (`v_du_Dpv_PC_Gallica_death_03_c011`),
runs the game over screen's calls (`Gameover_*`) and puts the player somewhere with `FldPlayerSetPos`; the other branch
isn't read. That an `o_j` spot drops the player into one is a reading of the heights, not proven `[NEEDS VERIFICATION]`:
a route that walks through an `o_j` volume would set it off.

**Kind 3's name.** The script functions that named kind 3 the dash jump work here on kind 6 spots, and the act class
`fldCharaAct_DashJump` is kind 6's, so kind 3's name rests on those functions' names alone.

**What the tools take from it** (#2387): the mod's routes (`FieldLinks`, `CrossingKind.AutoJump`) and the world check
go over a kind 6 spot whose landing is on a walkable area, the `j` spots, and leave out the `o_j` spots; the walk
(`tools/Metaphor.FieldWalk`) jumps the player as soon as they are in any kind 6 box, `o_j` included, as the code above
reads; neither tests a kind 6 row's flag; `data/fields/mechanisms.json` names kind 6 `auto-jump`. The route reaches a
spot only inside its volume, so the mod's line there comes as the jump starts.

**Keeping out of the `o_j` volumes** (#2394): the mod's routes block every cell within the agent's radius (the file's walkable radius, from the
`.NAV` header) of an `o_j` box, on floors within the box's half height (size's third number, halved) of its height
(that the spot's height is the volume's middle is `[NEEDS VERIFICATION]`, as the walk tool assumes), on
every route, whatever the settings (`JumpOffGraphs`, `FieldLinks.JumpOffs`). The box's axes and turn are read as the walk
tool reads them (size's first two numbers across the ground, `turn` about the vertical). The walk tool's route search
keeps `BodyRadius + 25` off them, as off a trigger that leads away (`ScriptedRoutePlayer`). That an `o_j` drops the player
off the floor is still `[NEEDS VERIFICATION]` by ear.

**Not established:** whether anything outside these functions stops a kind 6 spot (a script, an event), and all of it
by ear.

## Steps

.NET SDK 9.0.319 and Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project of the build above,
Windows 11 x64, 2026-12-20. `METAPHOR_GAME_EXE` points at the game's exe.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- extract base.cpk
   COMMON/field/source/layout/action/f_0000_000.acttbl --out extracted/<dir>`, then count the rows by the kind at `+0x0`
   and the field numbers at `+0x8` and `+0xc`.
2. With `pwsh scripts/dev/ghidra.ps1`: `decompile 0x6a31f0` (case 6), `decompile 0x6a3860` (the kind 6 branch after
   the volume test), `disasm 0x645d60` (`MOV EDX,0x2a` after the object whose vtable is `0x1806000`), `rtti 0x1806000`,
   `global 0x1806000`, `decompile 0x6040d0` (the loop over the action hits and the calls to `0x6a3730` and
   `0x6a2e60`).
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --script-dump base.cpk init/fini_0156_013
   pre_fadein_init set_jump_path post_fadein_init` and `--script-dump base.cpk collision/f_0156_013 death`.
4. The spots and areas: `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- base.cpk --all`, then
   `data/fields/maps/f_0156_013.json`.
