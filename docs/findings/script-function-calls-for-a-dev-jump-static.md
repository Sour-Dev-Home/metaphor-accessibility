# Every way to ask for a map or a battle runs protected code, and each logged map arrival autosaved

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`native-callers-and-autosave-on-arrival-2026-12-16.md`](../raw-sources/native-callers-and-autosave-on-arrival-2026-12-16.md)
- **Functions:**
  - SeqCallField_MapID | 0x910160 | .ecode | Field | known only | Jump stub to `0x522a10`, itself a jump stub into `.text1` (`0x5b74e50`): map id, position id. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x522510 | 0x522510 | .ecode | Field | known only | Files every readable map request: copies a 0x38-byte request and asks for sequence 3. Enters `.text1` twice. The dev-mode map jump calls it. | finding; src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0x5229b0 | 0x5229b0 | .ecode | Field | known only | A quest menu's request for map 114, position 1, with no flags. | finding
  - unnamed, at 0x522a90 | 0x522a90 | .ecode | Field | known only | Body of `SeqCallField_MapIDByNpcPos`: map id, NPC position id, float distance. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - unnamed, at 0x7bf890 | 0x7bf890 | .ecode | Field | known only | Jump stub into `.text1` (`0x8ba4070`): the sequence request, `(sequence, data, size, flags)`. | finding
  - fldDbgSceneJump::vf3 | 0x6a7230 | .ecode | Field | known only | The developers' own scene jump: files a map request through `0x522510`. | finding
  - unnamed, at 0xc9580 | 0xc9580 | .ecode | Battle | known only | Body of `SeqCallBattle` (encounter id): fills a 0x38-byte request and asks for sequence 5 through `0x7bf890`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - SafeRoomMenuUI_Open | 0x90ee60 | .ecode | Menus | known only | Finds the menu `SafeRoomMenuUI_Start` made and hands it to `0xfcbba0`, without checking that it exists. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldInitStopAutoSaveOnFadeIn | 0x8dfc10 | .ecode | Field | known only | Sets bit `0x10` of the int at fldWorld (`[0x2ee7510]`) `+8`. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

For #2055, a dev-mode jump to a screen. A map jump looks possible, but not inside the rule that the mod never calls
`.text1`: every readable map or battle request runs the sequence request, whose body is there. And a jump isn't harmless
to saves: in the dev logs all 145 map arrivals were followed by an autosave, usually within 5 seconds of free roam. The
maintainer allowed the one call to `0x522510`, in dev mode only, on 2026-12-16
([ADR 0036](../adr/0036-a-dev-jump-needs-one-call-that-runs-protected-code.md)). The map jump makes it
(`FldMapRequestFile` in `hook-signatures.json`); it has not run in the game.

## The three functions

| | `SeqCallField_MapID` | `SeqCallBattle` | `SafeRoomMenuUI_Open` |
|---|---|---|---|
| Body | `.text1`, through two jump stubs | `.ecode` (`0xc9580`) | `.ecode` (`0x90ee60`) |
| Enters `.text1` | at once | through the stub `0x7bf890` | through the stubs `0x9e6480` and `0x9e6420`, unless the main menu is open |
| Arguments | map id, position id | encounter id | two message labels, a number (the scripts pass 4), a mask of hidden rows |
| Returns | the field's id, which the script waits on | nothing | nothing |
| How scripts call it | `MAP_CHANGE`: area wipe out, wait, call, then wait while `SeqExistFieldByUid(id)` is true | `DNG_G_callbattle`: call, wait while `SeqExistBattle` is true, then act on `BtlGetResult`: result 2 can lead to `GAMEOVER_BTL` | `DNG_G_Saferoom`: `SafeRoomMenuUI_Start` with a message file, wait for `IsReady`, call, wait for `IsClosed`, act on the result |
| State it needs | a running field `[NEEDS VERIFICATION]` | the battle settings at `[0x2ca3270]` | the menu `Start` makes; without it, it writes through a null pointer |
| With a screen already up | can't be read | no check in the readable body | no check for a message window; with the main menu open it only marks itself as waiting |

- **Arguments.** `SeqCallField_MapID`'s come from its script wrapper `Func_CallField_MapID(_mapID, _posID)`, since its
  body can't be read. The other two are read from their bodies and scripts.
- **The null pointer.** `0x7d8080` returns 0 when the menu hasn't been made, and `0xfcbba0` first writes to that
  pointer `+0x38`. So calling `Open` alone would crash the game.
- **Nobody listens.** A battle or menu opened without its script has nothing to act on the result. Map 499's own
  `post_fadein_init` opens the rest menu, so a map jump there would cover that menu with its script running.

## The map request

- **One function files them.** `0x522510` has eleven readable callers: eight bodies behind the other `SeqCallField_*`
  functions, two quest menu requests, and the developers' jump. That the protected `SeqCallField_MapID` uses it too is
  `[NEEDS VERIFICATION]`.
- **The request.** `0x38` bytes; callers fill it differently. The plain map and position shape is the quest menu's
  `0x5229b0`: the map id at `+0`, kind 0 at `+4`, the position id at `+8`, 0.0 at `+0xc`, -1 from `+0x10` to `+0x2b`,
  flags 0 at `+0x2c`, and -1 from `+0x30`; `0x522510` puts the request's id at `+0x34`.
  `SeqCallField_MapID_DungeonEvent`'s body (`0x522740`) files the same with flags 8. A jump would fill in this shape
  itself; that it works for any map is `[NEEDS VERIFICATION]`.
- **It enters `.text1` twice:** for the id (`0x521d70`, a stub to `0x5b71e10`) and for the sequence request
  (`0x7bf890`).
- **No refusal.** It checks nothing about the screen and has no way to say no: it replaces the pending request
  (`[0x2ee7358]`), sets the bytes at `0x2ee79f0` and `0x2ee7354`, and, when a request was already filed, copies the new one
  into the field's object (`[0x2ee7368]` `+0x80`). It doesn't survive a failed allocation. What the sequence request does
  then can't be relied on: its code decodes only with junk in it.
- **Thread.** `fldScene_Camp::vf3` (`0x5f1220`) calls `SeqCallField_MapID`'s stub from C++, with no script. It is the
  same slot as `fldScene_Idle::vf3` (`0x5f0310`), the free-roam frame the mod already hooks on the game's thread
  ([pause note](field-pause-byte-setter-and-free-slot-static.md)). So a request from that frame is the game's own
  pattern, though the camp scene checks its own state first and
  prepares the return to the field (`0x5b31e0`). Which thread runs the scripts wasn't read.
- **The wipe.** No area wipe is visible in the readable parts of `fldScene_Camp::vf3` or the developers' jump.
  Whether an arrival without one fades in properly is `[NEEDS VERIFICATION]`.

## The calls the mod makes today

None of them does this. `callees` on the eight `.ecode` functions that hooks call through `Calls` (`0x5e6a50`,
`0xccdcc0`, `0xf2d4a0`, `0xab4000`, `0xa6b9f0`, `0xaa64b0`, `0x148d2d0`, `0x148c630`) lists no `.text1` stub among the
direct calls it can name; calls through a pointer, and deeper ones, weren't followed. The story jump turned down `BitOn`
for the same reason, an `.ecode` wrapper around a `.text1` body ([flag note](story-flag-write-static.md)). The one
exception is the registration listener, which calls `sq_getstring` in `.text1` directly
([run](../raw-sources/squirrel-registration-run-2026-11-16.md)).

## Four lessons from Persona 5 Royal, checked here

From Unseen Desire's notes ([source](../raw-sources/native-callers-and-autosave-on-arrival-2026-12-16.md)):

| Their lesson | On this build |
|---|---|
| Some script calls read the calling script and crash outside it | Applies to some. `BitOn` takes the script VM, and `SafeRoomMenuUI_Open` needs `Start` first. The map and battle bodies take plain numbers and read globals, and the main menu's scene files a map request with no script |
| A waiting call returns 0 each frame until done, so a caller must repeat it | Not for these three: each is called once. The scripts wait by asking a second function (`SeqExistFieldByUid`, `SeqExistBattle`, `SafeRoomMenuUI_IsClosed`) and suspending. Repeating `SeqCallField_MapID` would file a second request |
| Call only while the player has control | Applies: the request checks nothing. Free roam is no menu, no message window and the field's idle scene; whether that scene ends while a script walks the player is `[NEEDS VERIFICATION]` (`FreeRoamGate`), so a jump must check the player's input lock too |
| Only one test battle per launch was safe, as the field never loaded back | Can't be ruled out: how the field comes back with no script waiting isn't readable. A reason to leave battles out |

## Autosave

- **Every logged arrival.** 145 of 145 arrivals that reached free roam were followed by the autosave notice on that map,
  the soonest after 2.7 s ([counts](../raw-sources/native-callers-and-autosave-on-arrival-2026-12-16.md)). A jump would
  very likely do the same, and put the test state in the autosave slot (`0x11`,
  [slot note](save-slot-row-level-and-place-static.md)).
- **Some maps save from a script too:** map 146's `post_fadein_init` calls `Savedata_ScriptSaveExecute`. The rest menu's
  first row opens a manual save.
- **Turning it off.** `FldInitStopAutoSaveOnFadeIn` sets one bit, but no readable function that loads the fldWorld global
  tests it, and none of the seven scripts opened for this note calls it. Whether it would stop the save, and when it must be set, is
  `[NEEDS VERIFICATION]`.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, .NET SDK 9.0, 2026-12-16.

1. `disasm` `0x910160`, `0x522a10`, `0x910070`, `0x7bf890`, `0x521d70`, `0x522510`, `0x5229b0`; `decompile` `0xc9580`,
   `0x90ee60`, `0x7d8080`, `0xfcbba0`, `0x522a90`, `0x6a7230`, `0x5f1220`, `0x5f0310`, `0x8dfc10`; `callers 0x522510`;
   `callees` on `0x522510`, `0xc9580`, `0xfcbba0` and the eight calls above; `disasm` `0x9e6480`, `0x9e6420`. `.text1` is `0x36c5000` to `0x14bdc9c0`
   ([flag note](story-flag-write-static.md)).
2. `global 0x2ee7510`, then `decompile` each function listed and search for the bit `0x10` of `+8`.
3. `tools/Metaphor.CpkExtract -- extract base.cpk` of `fini_0011_002`, `fini_0151_001`, `_006`, `_008` and
   `fini_3020_001` (`COMMON/field/source/script/init/`), `f_0151_006` (`collision/`) and `door_0151_006` (`door/`),
   read as data with Squirrel 3's opcodes: `MAP_CHANGE`, `MAP_WIPEOUT`, `Func_CallField_MapID`, `DNG_G_callbattle`,
   `DNG_G_Saferoom`, `post_fadein_init`.
