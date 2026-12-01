# PAD_ICON 9 and 10 are RB and Y; the command wheel's Item and Pass are Menu and RB by default (#109, #1094)

- **Source:** the maintainer's by-ear session of 2026-11-30 evening (Debug build of main `53c3c73b`, Xbox pad, default
  bindings), written up by the maintainer's account on issue #109 (comment of 2026-11-30T21:04Z) and issue #1094
  (comment of 2026-11-30T21:29Z), with the buttons named by the maintainer. The log lines quoted on #109 hold game
  text, so only the tags, the buttons and the times are kept here.
- **Saved:** 2026-11-30.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

The first town's tutorial tells the player to open the local map with `<PAD_ICON 9>` and to ask Gallica for help with
`<PAD_ICON 10>`; the mod logged both as missing (`placeholder missing tag=PAD_ICON args="9"` at 2382341 ms and
`args="10"` at 2382343 ms) and said "button" twice. With default bindings on an Xbox pad:

| Tag | What the line says it does | Default button |
|---|---|---|
| `<PAD_ICON 9>` | open the local map | RB |
| `<PAD_ICON 10>` | Gallica's help | Y |

In battle, the command wheel's Item and Pass have no button on screen in the mod's earlier inventory
([`battle-inventory-2026-11-17.md`](battle-inventory-2026-11-17.md)); by default they are:

| Wheel command | Default button |
|---|---|
| Item | Menu |
| Pass | RB |

The maintainer notes that players can remap these in the game's settings, so the bound button, not the default, is
what the game shows; how a remap changes the glyph is `[NEEDS VERIFICATION]`. Other numbers logged as missing that session
(15 in the Main Menu, 2 on saving) were not matched to buttons.

## Method

1. Controller in hand, Button Display on Auto, default bindings; walk into the first town until its tutorial shows.
2. Match the spoken "button" to the `placeholder missing` lines in the mod's log by time.
3. The maintainer names each default button from knowledge of the game's default controls and the action the line
   names; no glyph was read off the screen for these, unlike the 2026-11-22 note.
