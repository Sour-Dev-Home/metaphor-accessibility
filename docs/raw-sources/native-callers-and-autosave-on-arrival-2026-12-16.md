# Community tools that call the game's script functions, and how often a map arrival autosaves (#2055)

- **Source:** `RyoTune/MF.Toolkit` at `b1f876da5b4c1f42b5eef07fc6c2174030beb77b` (AGPL-3.0) and the GitHub code and
  repository search, read through `gh api` and `gh search`; Unseen Desire, `github.com/AquaRose7/unseen-desire` at
  `a849efc9baa7fd12f665f66d782ebe139b64c199` (GPL-3.0), read from a local clone, nothing run; and the maintainer's local
  play-session logs (24 `message-log.txt` files from 2026-11-29 to 2026-12-15, dev mode), read with a short script. The
  logs hold game text, so they stay local; only counts and times are kept here.
- **Saved:** 2026-12-16.
- **Game build:** the logs are on `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build
  18330018). MF.Toolkit names no build.

## MF.Toolkit already hands out callers

- `MF.Toolkit.Interfaces/Library/IMetaphorLibrary.cs` offers each script function as a .NET delegate, among them
  `SeqCallField_MapID`, `SeqCallField_MapIDByNpcPos`, `SeqCallBattle` and `SafeRoomMenuUI_Open`
  (`MetaphorDefinitions.cs` lines 420, 421, 445 and 706). `MF.Toolkit.Reloaded/Mod.cs` line 82 shares it with other
  Reloaded-II mods.
- The addresses come from the registration hook (`SquirrelService.cs`, `NewClosure`), so a call goes to the registered
  function itself, not through the script VM.
- No thread, state or screen check was seen in the files read: the wrapper is a bare delegate.
- Its signatures are generated and don't all match the exe: it gives `SeqCallField_MapIDByNpcPos` two arguments, where
  this build's function reads three
  ([finding](../findings/script-function-calls-for-a-dev-jump-static.md)).
- `ScriptsRegistry.cs` is another route: it merges a mod's own compiled script functions into the game's `.cnut` files,
  which the game then loads and runs itself.

A GitHub code search for `SeqCallField_MapID` found only MF.Toolkit. `NM-20/squirrel3` (MIT) and `NM-20/Sqrat` are
forks of the script language and its binding library for this game; no caller for the game's functions was seen there
(only the repository pages and Sqrat's readme were read).

## Unseen Desire's approach, in our words

`p5r.accessibility/Components/BattleTest.cs` lines 9-121 and `Native/Flow.cs` lines 8-21: a hidden test key runs a list
of steps through Persona 5 Royal's own script functions, on the game's main loop, for a game that is never saved, and
logs the state in one machine-readable line. No code is copied.

Its `RE_FINDINGS.md` records what they met, on Persona 5 Royal: calls that read the calling script crashed outside it
(line 9489); a waiting call returns 0 each frame until done (5666-5669); one bit says whether the player has control,
cleared in menus, talks, scenes and battles (4529-4565); after a test battle the field never loaded back, and the second
or third battle crashed, so they allow one per launch (6206-6210).

## Every logged map arrival autosaved

For each change of `map=` in the `capture locks` records, the first `freeRoam=1` record on that map and the first
`ui-anim class=AutoSavingLayout` record before the next change (the autosave notice,
[finding](../findings/autosave-notice-is-a-layout-animation.md)). Loading a save counts as an arrival.

| | |
|---|---|
| Arrivals that reached free roam | 145 |
| Followed by an autosave notice on that map | 145 |
| Free roam to notice | shortest 2.7 s, median 3.5 s, longest 179 s |
| Within 5 s | 99 |

The long ones had a scene, dialogue or menu first. A notice a script or a pickup caused would count too; these logs
don't tell them apart.
