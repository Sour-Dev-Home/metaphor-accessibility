# After keyboard typing at name entry, the mod, not the game, kept the pad's on-screen keyboard shut

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`name-entry-static.md`](name-entry-static.md) and
  [`name-entry-enter-keyboard-read-logged.md`](name-entry-enter-keyboard-read-logged.md)
- **Functions:** none

For #1542. The on-screen keyboard the pad lost after typing is the mod's own (#870, `NameEntryKeyboard`), not the
game's. It opened only on a visit where no keyboard key had gone down (`NameEntrySpeech.KeyboardUsed`), so once the
player typed, every later pad press went to the game, and A became Enter through #1106. No game input-mode switch is
involved, so the fix drops that rule in the mod and writes nothing to the game.

## Evidence

The maintainer's by-ear run of 2026-12-04 (Debug build at main `7260c6f0`, this game build), the mod's
`message-log.txt`, from about 482600 ms: the typing state starts (`name-entry-state state=2`), keyboard records
(`input keyboard ... held=1keys`) change the name's length, Backspace arrives as `name-entry-wm ... code=08`, and no
pad press comes before them. At 485035 ms the pad's A (`buttons=0x4000`) is translated to Enter (`translated=enter`,
`kbd-read inject`), the #1106 path, and X, Y and B (`0x8000`, `0x1000`, `0x2000`) between 485455 and 485935 ms are
handed to the game whole (`handed` equal to `buttons`). Testing settings were on, as the #1106 translation, itself
a testing setting like `nameEntryKeyboard`, acted. Had the mod's keyboard opened, the first press would have been
kept from the game (`handed=0x0000`) and the opening line spoken.

The code at main `257ed9a1`: `NameEntryKeyboard.Pad` opened only when `!screen.KeyboardUsed()`, and
`NameEntrySpeech.Keys` set that flag on any typing key going down while the screen was up.

**Not settled.** Whether the game itself switches its name entry between a pad and a keyboard mode is
`[NEEDS VERIFICATION]`. [`name-entry-static.md`](name-entry-static.md) shows only a choice made once, at
construction: `+0x20` holds `NameEntryKeyboard_System` or, when `0x7bbc30` returns 1 and the player flag is clear,
`NameEntryKeyboard_GameUI`. Nothing in this run needed more.

## Steps

`grep -n "name-entry\|input pad0\|input keyboard\|kbd-read inject"` in the session's `message-log.txt`, between
480000 and 487000 ms; leave out every `[private` line, which holds the typed name. `grep -n KeyboardUsed` in
`src/Metaphor.Features.Menus/` at `257ed9a1`. To check the fix by ear, with `nameEntry` and `nameEntryKeyboard` on:
at "Who are you...", type a letter on the keyboard, then press a pad button; the opening line should be heard.
