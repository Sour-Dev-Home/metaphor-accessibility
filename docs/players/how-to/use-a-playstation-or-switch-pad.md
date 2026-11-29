# Use a PlayStation or Switch pad

The game reads pads only through XInput, the Xbox pad interface, and the mod has no pad reader of its own. A PlayStation
or Switch Pro pad therefore works only when Steam Input presents it to the game as an Xbox-style pad. This page is the
steps for that. Evidence and the options that were not chosen:
[the research note](../../findings/pad-support-playstation-switch-options.md). Game build the research was checked
against: Steam build 18330018. `[NEEDS VERIFICATION]` that the steps below work with the mod and a screen reader; no
one has tried them yet.

Everything about Steam's menus below comes from Steam's own player documentation, saved in
[`pad-libraries-and-steam-input-2026-11-29.md`](../../raw-sources/pad-libraries-and-steam-input-2026-11-29.md). It
covers the PlayStation 4 pad only. PlayStation 5 and Switch Pro steps are `[NEEDS VERIFICATION]`, and so is whether
Steam's controller settings work with a screen reader; the documentation is silent on both.

## Steps

1. Connect the pad to the computer. Steam shows the controller configuration only with a pad connected.
2. In Steam, open Settings, then Controller.
3. Find the box for PlayStation 4 configuration support and tick it. The documentation names this box for the
   PlayStation 4 pad only. For a PlayStation 5 or Switch Pro pad, look for the matching box.
   `[NEEDS VERIFICATION]`
4. Open the game's controller configuration. On the desktop, right-click the game in your library and choose Edit
   Steam Controller Configuration. In Big Picture, choose Manage Game, then Controller Configuration.
5. Leave the layout as Steam offers it, so the pad's buttons reach the game as the matching Xbox buttons.
   `[NEEDS VERIFICATION]` which layout Steam picks by default.
6. Start the game and check that the pad moves the menu cursor.

## If it does not work

- Programs such as DS4Windows or InputMapper make Steam see an Xbox 360 pad. Steam warns about this and the game
  then loses PlayStation glyph detection, per the research note, so its button names are likely Xbox
  `[NEEDS VERIFICATION]`. Turn them off and use Steam Input instead.
- If the pad still does nothing, say in your report which pad you used. How to report:
  [Report a problem](install-the-mod.md#report-a-problem).
- The mod has no pad reader of its own, so a PlayStation or Switch pad without Steam Input is not expected to work.
  `[NEEDS VERIFICATION]` that the game takes pad input only through XInput.
