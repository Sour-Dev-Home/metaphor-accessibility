# A Story entry's pop-up is its own window, `UUIC_Common_Story`, whose `.ecode` update holds the entry and page

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  the live check is our own Reloaded-II mod's message log
- **Sources:** none, see Steps; follows [`story-list-titles-static.md`](story-list-titles-static.md) and
  [`tutorial-popup-window-static.md`](tutorial-popup-window-static.md)
- **Functions:**
  - StoryWindowUpdate | 0xf968d0 | .ecode | Menus | hooked | Slot `vf13` of the Story pop-up: turns its page on input and closes it. | finding; src/Metaphor.Hooks/StoryWindowHook.cs
  - UUIC_Common_Story vtable | 0x22560d0 | .udata | Menus | known only | The Story entry pop-up window. | finding
  - fclSystemStoryMenu vf2 | 0x4c9b90 | .ecode | Menus | known only | The System > Story menu's state machine: list, chosen id, pop-up. | finding

For #1454: the pop-up a Story entry opens looks like a tutorial pop-up (by-ear, 2026-12-04) but isn't
`UUIC_Common_TutorialWindow`: it is `UUIC_Common_Story@ui@app`. Its per-frame update, in `.ecode`,
keeps the page shown at `+0x1c` and the entry's id at `+0x24`, and its text is drawn from `.text1`. The titles and
pages are the story table's labels (the [list finding](story-list-titles-static.md)), in files the game compiled as the
list opened, so the mod speaks them by label, as it does a tutorial's. Whether the id is the entry's position in the
table or its first field is `[NEEDS VERIFICATION]`; the mod accepts either, as they don't overlap.

## Evidence

1. **No route the mod listened to.** The by-ear run of 2026-12-04 (Debug at `7260c6f0`; log local, never committed)
   opened entry 42 at 1085016 ms: one `resolve` of `System_Guide_13` ("Skip", serial 1154, also fetched before each
   tutorial pop-up), cue 29 at 1085027 ms (the tutorial window's open sound), no `compile` (both story files compiled
   at the list's open, 1083087 ms) and no `tutorial open` record, though the DevOnly listener on the tutorial window's
   open `0xfadf00` was installed. So the pop-up didn't take the tutorial window's open.
2. **The window.** RTTI names `UUIC_Common_Story@ui@app`, vtable `0x22560d0`, a `UUIC_Parts_Base` like the tutorial
   window. `vf9` (`0xf96830`) is "ended", `+0x18 == 2`; `vf1` (`0xf96840`) is "ready", the object at `+0x28` non-null
   with bit 2 of its byte `+0x8` set. The menu allocates `0x30` bytes, builds them in `.text1` and registers them under
   `UUIC_Common_Story`'s type, so the window is probably `0x30` bytes, `+0x28` its last field.
3. **The update**, `vf13` (`0xf968d0`): returns unless ready and `+0x18 == 0`; reads two input checks, steps `+0x1c`
   up or down, and while it stays within `0` to `+0x20` (exclusive) calls `0x92e3e0` (a sound) and two `.text1` thunks,
   one with `this`, `+0x24` and the page, one with the `+0x28` object and the page. Out of range, it plays another sound
   and sets `+0x18` to 2. So `+0x1c` is the page, `+0x20` the page count and `+0x24` the entry's id.
4. **The menu**, `fclSystemStoryMenu::vf2` (`0x4c9b90`), a state machine on `+0x20`: state 1 reads the list's result
   by the key `"ID"` into its `+0x24`, then builds the window; state 2 waits for it and hands it `&+0x24` through a
   `.text1` thunk (the open); state 3 waits for it to end. Which number the list's `"ID"` is happens in `.text1`.
5. **The table's first field** is not a position: on this build the 46 entries' fields run from `0x1165` to `0x3c4d`
   (event flags, probably), so a position (below 46) and a field never collide.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above, Windows
11 x64, 2026-12-04; Python 3.12.10. Nothing in `.text1` was decompiled.

1. Searched the exe's bytes for RTTI names containing `Story`: `UUIC_Common_Story`, `CampStoryLayout`,
   `CampSystemStorySelectLayout`, `SystemStoryChoice`, `fclSystemStoryMenu` and others.
2. `ghidra.ps1 batch` with `vtable app::ui::UUIC_Common_Story`, `vtable app::fcl::fclSystemStoryMenu`, then
   `decompile 0xf968d0`, `0xf96830`, `0xf96840`, `0x4c9b90`, `global 0x22560d0` (only the destructor `0xf96210` writes
   it).
3. `Metaphor.SignatureCheck --bytes <exe> 0xf968d0 0x40`; the `StoryWindowUpdate` signature matches once.
4. The run's `message-log.txt` from 1083000 to 1090000 ms, records other than input and requests (step 1's records).
5. `Metaphor.CpkExtract extract base.cpk COMMON/ui/story/StoryID.bin` to the git-ignored `extracted/`; read each
   entry's first 32-bit field.

No game text is quoted beyond the menu's "Skip".

## By-ear check

With `storyList` on and the message log on, open System > Story, open an entry, turn its pages, close it, open another.
Each change logs `tutorial story window=… state=… ready=… page=… count=… id=…`. Check that the spoken title is the
entry's, that `id` is the row's position (or the entry's field) and that `count` is the spoken page count.
