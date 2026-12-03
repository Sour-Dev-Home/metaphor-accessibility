# Steamworks ISteamUtils: the gamepad text input calls

- **Source:** Valve's Steamworks API reference for `ISteamUtils`, <https://partner.steamgames.com/doc/api/ISteamUtils>,
  read 2026-12-03 (short quotes below).
- **Saved:** 2026-12-03.
- **Game build:** none; the API the game's `ImeControl` calls on build 548ddc95… (Steam build 18330018), see
  [`name-entry-enter-is-a-window-character.md`](../findings/name-entry-enter-is-a-window-character.md).

## What was checked first (rule 3)

The repository had no saved source on Steam's text input; the game's import of `steam_api64.dll` and its RTTI name
`CCallback<app::system::pc::ImeControl, GamepadTextInputDismissed_t>` led here.

## Quotes

- `ShowGamepadTextInput`: "Activates the Big Picture text input dialog which only supports gamepad input." Parameters:
  input mode (Normal or Password), line mode, a description, "The maximum number of characters that the user can
  input", and "the preexisting text which the user can edit". Returns "true if the big picture overlay is running;
  otherwise, false."
- `GamepadTextInputDismissed_t`: "Called when the big picture gamepad text input has been closed."
  `m_bSubmitted`: "true if user entered & accepted text (Call GetEnteredGamepadTextInput to receive the text), false
  if input was canceled."
- `GetEnteredGamepadTextInput`: "Gets the gamepad text input from the Big Picture overlay." It "must be called within
  the GamepadTextInputDismissed_t callback", "only if GamepadTextInputDismissed_t.m_bSubmitted is true."
- `ShowFloatingGamepadTextInput`: "Opens a floating keyboard over the game content and sends OS keyboard keys directly
  to the game." Returns "true if the floating keyboard was shown, otherwise, false."
- `IsSteamInBigPictureMode`: "Checks if Steam & the Steam Overlay are running in Big Picture mode." Returns "true if
  the Big Picture overlay is available; otherwise, false."
