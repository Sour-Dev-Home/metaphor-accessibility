# The field's scene names a battle, and one .ecode function's load locates it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-state-map-session6-2026-11-17.md`](../raw-sources/field-state-map-session6-2026-11-17.md),
  [`field-state-and-map-2026-11-16.md`](../raw-sources/field-state-and-map-2026-11-16.md)
- **Functions:**
  - FieldSceneRootRead | 0x522db0 | .ecode | Battle | read | Loads the `fldScene_Root` global; the load locates the battle's scene. | finding; src/Metaphor.Hooks/BattleSceneRead.cs
  - fldScene_Root | 0x2ee7348 | .debug | Field | read | The global holding the field's scene root, which names a battle. | finding; src/Metaphor.Hooks/BattleSceneRead.cs; docs/findings/battle-turn-icons-and-ui-components-static.md; docs/raw-sources/dialogue-window-flag-2026-11-16.md

A battle is on while the class of `[[[fldScene_Root]+0x10]+0x10]` is `fldScene_CmdBattle@fld@app`. `fldScene_Root` is
the global at `0x2ee7348`, loaded by the `mov rcx,[rip+disp32]` at `+0xd` of `0x522db0`, in `.ecode`. The status key
of #631 acts only then, so L3 reaches the world map again.

## Evidence

- **The scene.** In capture session 6 that class read `fldScene_CmdBattle` on 8 records, entering and inside a battle,
  and `fldScene_Idle`, `fldScene_Camp`, `fldScene_LargeMap`, `fldScene_LoadResource` or others everywhere else (session
  6 raw source). That it holds through the whole battle, the results screen included, and in every kind of battle
  (boss, scripted) is `[NEEDS VERIFICATION]`. A Debug build logs a `BattleScene` record with the class read on each
  status-key press, for that check.
- **A battle with no field scene (#1254).** In the 2026-12-01 by-ear Debug log (main `7b8e0dda`, this build), the
  battle against Trove Imitec, started by opening a chest, read `class=none` from 1,012,348 ms (the chest at
  1,009,834 ms) until the field's `fldScene_LoadResource` at 1,266,699 ms: a pointer on the path was null, so the field
  scene was gone. The battle package's update (`BtlPackageUpdate`) logged a new package at 1,012,374 ms and last at
  1,264,783 ms. In the normal battle of the same log the scene read `fldScene_CmdBattle` from 166,634 to 796,073 ms and
  the package logged from 165,589 to 794,719 ms. So the mod counts a missing field scene as a battle while that update
  has run in the last 500 ms; a read field scene still decides alone. Which pointer was null, and whether boss or
  other scripted battles also drop the field, and whether the update keeps running through an in-battle pause longer
  than 500 ms (the Debug log only records list changes), is `[NEEDS VERIFICATION]`; the Debug `BattleScene` line now logs
  `package=`. Steps: in that log, `grep "via=BattleScene"` and print each change of `class=` with its time, then
  `grep "BtlPackageUpdate package"`.
- **The global.** `fldScene_Root` is stored at `0x2ee7348` (field state raw source).
- **The load.** The bytes at `0x522db0` are `48 83 EC 28 80 3D <disp32> 00 75 1E 48 8B 0D 84 45 9C 02 ...`: the
  `48 8B 0D` at `+0xd` ends at `0x522dc4`, and `0x522dc4 + 0x29c4584 = 0x2ee7348`. The function is a real body, not a
  jump stub into `.text1`; the mod only reads its bytes to find the global, never hooks or calls it.
- **The signature.** `FieldSceneRootRead` in `src/Metaphor.Core/hook-signatures.json` matches once on disk
  (`scripts/check.sh signatures`).

## Steps

1. `dotnet run --project tools/Metaphor.SignatureCheck -- --bytes <exe> 0x522db0 41` (.NET SDK 9.0.319), 2026-11-21:
   the bytes above.
2. `bash scripts/check.sh signatures <exe>`: one match for `FieldSceneRootRead`.
3. Read the session 6 raw source's scene table for which classes appear where.

Nothing in `.text1`, `.xcode` or `.xtext` was read.
