---
status: accepted
---

# A dev-mode map jump makes one call that runs protected code

Accepted by the maintainer on 2026-12-16
([#2055](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2055)): the one call to `0x522510` is allowed,
in dev mode only, and nothing else. How to use it: [test the map jump](../contributors/how-to/test-the-map-jump.md).
The evidence is in the [finding](../findings/script-function-calls-for-a-dev-jump-static.md), game build 548ddc95
(Steam 18330018).

**The question was:** may the mod, in dev mode only, call a game function that isn't protected itself but runs protected
code (`.text1`) on the way? The game makes the same call on its readable map changes. Nothing protected would be
patched, hooked, read or worked around. But the mod has turned down such a call before (`BitOn`,
[flag note](../findings/story-flag-write-static.md)), and no map, battle or rest menu request avoids it.

## The route

One call to `0x522510`, an ordinary function that makes two protected calls of its own, from the free-roam frame hook
(`FieldIdleFrameHook`), which runs on the game's thread
([pause note](../findings/field-pause-byte-setter-and-free-slot-static.md)). The mod fills in the request itself, in the
shape the game's quest menu uses; that it works for other maps is `[NEEDS VERIFICATION]`. The call comes through the
hook's `Calls`, so the loader checks the build and signature.

- **Maps and the rest menu.** Map 499's own script opens the rest menu, so the jump covers both.
- **No battles.** A battle started without its script has nothing to handle a loss or the return to the field, and
  Unseen Desire found only one per launch safe in Persona 5 Royal.
- **Guards.** Dev mode plus its own testing setting, off by default, with nothing installed or called otherwise. Targets
  only from a fixed list of map and position pairs. Refused, with the reason said, outside free roam, while the player's
  input is locked, or while a jump is pending. One request per press, never repeated. The first press only warns; a
  second, separate one confirms. A session that turns the testing settings on leaves this one off, and
  the function is looked for only when the setting is on as the game starts.
- **Log.** One line for each request and each outcome, with a request number, target, result and reason, so a later
  program can drive it.

## Risks

- **It overwrites the autosave.** All 145 logged map arrivals autosaved, usually within 5 seconds of free roam. A
  spoken warning can't stop that: the save folder must be copied by hand, with the game closed, before each test
  session. Manual saves stay as they are unless the tester saves over one.
- **The protection could react** to the call. One dev-only call into `.text1` (`sq_getstring`) ran without trouble
  ([run](../raw-sources/squirrel-registration-run-2026-11-16.md)), which proves nothing about this one. If it ever
  reacts, the jump is removed, not worked around ([ADR 0010](0010-text1-hooks-stay-opt-in.md)).
- **A crash or a stuck screen.** The game's scripts play an area wipe first; this wouldn't. A map reached with the wrong
  story flags can start a scene or have no way out.

## Considered options

- **Call `SeqCallField_MapID` itself,** directly or through MF.Toolkit (AGPL-3.0), which already offers it. It is a
  jump stub straight into `.text1`, so its arguments and checks can't be read at all, and MF.Toolkit's wrapper adds no
  checks.
- **Run a line of script** through `compilestring`. It ends in the same functions, needs the script VM, and takes
  arbitrary text.
- **Add a function to the game's script files,** as MF.Toolkit does, and let the game run it. The mod would call
  nothing, and the script could wipe, wait and handle a battle's result. But it replaces game files, and when such a
  function would run is `[NEEDS VERIFICATION]`. It was the one to study next had the answer been no.
- **No jump.** Screens keep waiting for a save that reaches them.

## Consequences

The jump is its own reviewed PR, and [ADR 0010](0010-text1-hooks-stay-opt-in.md) has a line allowing this one call. Any
other call that runs protected code needs its own decision.
