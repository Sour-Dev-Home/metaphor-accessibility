# Name entry ends typing on the character message Enter (`WM_CHAR` 0x0D) at the game window, not on the keyboard read

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's own data archives (CPK) offline with our read-only tool, output kept in git-ignored `extracted/`
- **Sources:** [`steamworks-gamepad-text-input-2026-12-03.md`](../raw-sources/steamworks-gamepad-text-input-2026-12-03.md);
  builds on [`name-entry-static.md`](name-entry-static.md), [`window-proc-typed-text.md`](window-proc-typed-text.md),
  [`name-entry-enter-held-over-reads.md`](name-entry-enter-held-over-reads.md) and
  [`live-action-bindings-static.md`](live-action-bindings-static.md)
- **Functions:**
  - ImeControlWindowMessage | 0x7e1f90 | .ecode | Menus | known only | The text input's handler in the window procedure's list: takes `WM_CHAR` (Enter commits the text, Backspace deletes, printable characters append) and `WM_IME_COMPOSITION`. | finding
  - unnamed, at 0x7e1f50 | 0x7e1f50 | .ecode | Menus | known only | Adds the handler at `0x7e1f90` to the window procedure's list, or removes it. | finding
  - ImeControlBeginInput | 0x7e1d00 | .ecode | Menus | known only | Starts text input: asks Steam for its gamepad keyboard, and opens the IME when Steam says no. | finding
  - unnamed, at 0x7e2500 | 0x7e2500 | .ecode | Menus | known only | The same as `0x7e1d00`, starting from given text. | finding
  - ImeControlTextDismissed | 0x7e28b0 | .ecode | Menus | known only | Steam's `GamepadTextInputDismissed_t` callback: commits the submitted text, or an empty one when cancelled. | finding
  - unnamed, at 0x7e1ae0 | 0x7e1ae0 | .ecode | Menus | known only | `app::system::pc::ImeControl`'s constructor: registers the two Steam callbacks. | finding
  - ImeControl instance | 0x27a97d0 | .debug | Menus | known only | The text input object: window handle at `+0`, update listener at `+0x40`, commit listener at `+0x80`, text at `+0x110`. | finding
  - unnamed, at 0x7b2550 | 0x7b2550 | .ecode | Menus | known only | Whether a key code is in the keyboard read's key list; name entry's confirm step asks it for Enter. | finding

For #1106 and #930. A real Enter ends typing through the window procedure: `TranslateMessage` turns the key press into
`WM_CHAR` 0x0D, and the handler `ImeControl` keeps in the procedure's handler list commits the typed text on it. The
mod's injected Enter went into the keyboard read (`KeyboardRead`, caller `0x7e530d`), which the typing step never asks
about, so the game ignored it. The keyboard read does matter one step later: on the "confirm" step that follows typing
(the screen's state 3), the game accepts input action 6, or Enter in the keyboard read's key list.

## Evidence

**The handler.** `0x7e1f90` takes `(result, hwnd, message, wParam, lParam)`, the shape `0x10c3c80` calls each handler
in the window procedure's list with ([window-proc-typed-text](window-proc-typed-text.md)). For message `0x102`
(`WM_CHAR`): code 8 removes the text's last character; 9 (Tab) is ignored; **0x0D calls the commit listener at
`0x27a9850` with the text at `0x27a98e0` and clears the "Steam keyboard open" flag `0x2ee8b68`**; Esc, other control
codes and 0x7F are ignored; any other character is appended and the update listener at `0x27a9810` is told. For
`0x10f` (`WM_IME_COMPOSITION`) it reads the result string when lParam has `0x800`, and when lParam has `0x8` it reads
the composition string over the same buffer and hands it, joined with the current text, to the update listener. For `0x281` (`WM_IME_SETCONTEXT`) it answers with `DefWindowProcA` and reports the message taken; every other path
reports it not taken, so the procedure goes on to its own handling. `0x7e1f50` adds `0x7e1f90` to the list (through
`0x10c25a0`, which pushes onto the list at `0x2f130a8`; `0x10c25f0` removes it). The only other code that reads
`0x27a9850` is `0x1775120`, which clears it.

**Whose handler.** The run-time type information names `CCallback<app::system::pc::ImeControl,
GamepadTextInputDismissed_t, 0>` (vtable `0x181dda8`) and `ImeControl::CCallbackInternal_OnGameOverlayActivated`
(vtable `0x181ddd0`). `0x7e1ae0` builds both inside the object and registers them with `SteamAPI_RegisterCallback`,
ids `0x2ca` and `0x14b`. The globals line up as one object at `0x27a97d0`: `0x7e2740` stores the window handle at
`0x27a97d0`, and the callbacks reach the commit listener at their object's `+0x80`, which is `0x27a9850`.

**Name entry uses it.** `0x7e1d00`, `0x7e2500` and `0x7e1f50` are reached only through a table in `.xcode`
(`0x14c4ff64`, `0x14c4ffac`, `0x14c4ff88`), so their caller isn't readable. What ties them to name entry: the screen's
English keyboard is `NameEntryKeyboard_System` ([name-entry-static](name-entry-static.md); `NameEntryKeyboard_GameUI` is
taken only when `0x7bbc30` returns 1, and `0x7e1d00` opens the IME on that same value, which fits Japanese);
`NameEntryKeyboard_System::vf13` (`0xe8f080`, readable, not in `.text1`) copies its text device's status bits into the
`+0xa0` event bits that the typing step `0x4fef10` reads; and the 2026-11-29 session on #1086 heard letters reach the
name while the keyboard read was emptied. That the commit listener is the text device `vf13` reads is
`[NEEDS VERIFICATION]`: the listener is set in protected code. The probe below settles it.

**What the typing step does with the event.** `0x4fef10` moves the screen (`+0x18`) from typing (2) to 3 on event bit 0
or 1, or straight to 6 (the confirm question) when `+0x30` is set. State 3, in `fclNameEntry::vf2` (`0x4ff900`):
input action 11 sends it back to typing; input action 6, or `0x7b2550(0x0D, 0, 10000)`, or a mouse press on the
confirm button (`0x7b3390`), sends it on to 6 and 7, the confirm question. `0x7b2550` looks for the code in the
keyboard read's key list at `0x2f13d84` and refuses Enter while the fixed-key mask at `0x2f13d80` has `0x4` set
([pad-and-keyboard-state](../raw-sources/pad-and-keyboard-state-2026-11-16.md) layout). So the mod's existing Enter
injection, which writes code 0x0D into that list, fits state 3, though it can't end typing. Which binding input action 6
is (the mod's hint said Tab or the pad's Menu button, heard 2026-11-21; since #1566 it names action 6's and 11's
bound keys, `NameEntrySpeech.KeyboardConfirmHint`) is `[NEEDS VERIFICATION]` against the live map.

**What a sighted pad player gets.** On every start of text input, `0x7e1d00` calls `ISteamUtils::ShowGamepadTextInput`
(vtable `+0xa0`: normal mode, single line, an empty description, at most 64 characters). If Steam says yes, it sets
`0x2ee8b68` and waits; `0x7e28b0`, the dismissed callback, reads the text with `GetEnteredGamepadTextLength` and
`GetEnteredGamepadTextInput` (`+0xa8`, `+0xb0`) and commits it, or commits an empty text when cancelled. Steam says yes
only "if the big picture overlay is running" (raw source). In Big Picture, `0x7e1d00` first calls `+0xe0` on a
second Steam interface (context `0x27a97a0`), whose name is `[NEEDS VERIFICATION]`. If Steam says no, it opens the IME and typing comes from the
keyboard as `WM_CHAR`. The game never calls `ShowFloatingGamepadTextInput` (`+0x118`) in these functions. The overlay
callback `0x7e2b40`, in Big Picture (`IsSteamInBigPictureMode`, `+0xd0`, through `0x1044e80`), commits an empty text
when the overlay closes. So, read statically, **outside Big Picture a pad alone can't type and can't end typing**; in Big Picture, and likely
on a Steam Deck, Steam's keyboard opens by itself. Both are inferred from the code and Valve's text, not seen in the
game: `[NEEDS VERIFICATION]`. Whether NVDA reads Steam's keyboard is `[NEEDS VERIFICATION]` too.

**An empty box.** In the 2026-12-01c session the player's name screen opened with `name-entry player=1 chars=0`, so a
pad-only player has no text to confirm. What the game does with an empty commit (refuse with `System_NameEntry_Error`,
"That name cannot be used.", or fill a default) is `[NEEDS VERIFICATION]`; `System_NameEntry_09` says a default name
exists for one console case.

**Messages.** `System_Message.msg` (EN) holds the name entry's texts: the two titles, the confirm question, the refusal,
and the GameUI keyboard's labels ("Confirm", "Options", "あ", "A", "a"). `System_Guide_82` is "System keyboard". No PC
message tells the player how to open a keyboard.

## Candidate approaches

| Approach | Evidence | ADR 0028 | `.text1` | Security weight |
| --- | --- | --- | --- | --- |
| A on the typing step posts one `WM_CHAR` 0x0D to the game window | The handler above; the window handle is the one `GameWindowProcHook` already sees | Yes: the player's A becomes Enter, on the path a real Enter takes | No: a Win32 call; nothing in `.text1` is hooked or called | Medium: a new `PostMessageW`, limited to the game's own window, one per press, only on the typing step |
| Post `WM_KEYDOWN` `VK_RETURN` and let `TranslateMessage` make the character | Same handler, one step earlier | Yes | No | Medium, and it relies on `TranslateMessage` keeping no key state for a posted key |
| Call the commit listener (`0x27a9850`) directly | Same | Yes in intent | Its target is set in protected code and may be in `.text1` | High: calls game code from the mod, off the game's thread |
| Steam Big Picture's gamepad keyboard | `0x7e1d00`, raw source | No mod change | No | None, but it's a player setting (no switches for players) and NVDA support is unknown |
| Keep the keyboard read injection | Ignored by the typing step (2026-12-01c) | Yes | No | Already reviewed; it fits state 3 only |

**Recommended:** post one `WM_CHAR` 0x0D on A while the typing step is up, and keep the existing keyboard read Enter
for state 3. It's the message a real Enter becomes, and it goes through the same game code. It still needs text in the
box: for a player with no keyboard at all the name stays empty, which needs #870 or Big Picture's keyboard.

Two things to settle when building it. ADR 0028's one row names the `KeyboardRead` path, so this is a new row (a table
edit and a security review), not the existing one. And the mod's own `InputFrame.PassesWindowMessage` drops character
messages while the settings menu blocks keys (#754); the post must go out only when that block is off, or it is eaten
before the game sees it. The probe logs before that filter, so a `name-entry-wm` line shows what reached the hook, not
what reached the game.

## Steps

Ghidra 12.2 headless (`analyzeHeadless` with `tools/ghidra/MetaphorQuery.java`, the shared read-only project, answers in
the worktree): `decompile` of `0x7bbc30`, `0x4fef10`, `0x4ff900`, `0x7b2550`, `0xe8f080`, `0xe8d1f0`, `0x7e1ae0`,
`0x7e1d00`, `0x7e1e20`, `0x7e1f50`, `0x7e1f90`, `0x7e2500`, `0x7e2740`, `0x7e27f0`, `0x7e28b0`, `0x7e2b40`,
`0x1044e80`, `0x7ef0e0`; `vtable` of `app::fcl::NameEntryKeyboard_System`, `_GameUI`, `NameEntryKeyboardBase`,
`0x181dda8`, `0x181ddd0`; `global` of `0x2f130a8`, `0x2f130b0`, `0x2ee8b68`, `0x27a9850`, `0x27a9810`, `0x181dda8`,
`0x181ddd0`; `callers` of `0x10c25a0`, `0x10c3c80`, `0x7e1ae0`, `0x7e1d00`, `0x7e1f50`, `0x7e2500`, `GetKeyState`,
`ImmGetCompositionStringW`. The RTTI names and their vtables were found in the exe's bytes with Python 3.12. The
ISteamUtils vtable offsets come from `steam_api64.dll`'s flat exports in the game folder: each
`SteamAPI_ISteamUtils_<name>` is `mov rax,[rcx]` then a jump through `[rax+<offset>]` (`ShowGamepadTextInput` `0xa0`,
`GetEnteredGamepadTextLength` `0xa8`, `GetEnteredGamepadTextInput` `0xb0`, `IsSteamInBigPictureMode` `0xd0`,
`ShowFloatingGamepadTextInput` `0x118`). Messages: `tools/Metaphor.CpkExtract` `extract base.cpk
EN/message/system/System_Message.msg`.

In the game, with a Debug build (the `name-entry-wm` and `name-entry-state` capture lines): on a name entry screen, type
a name and press a real Enter. Expected: `name-entry-wm msg=keydown code=0d`, then `msg=char code=0d`, then
`name-entry-state state=3` (or 6). Then, on a fresh name entry, press Enter on the empty box and note the state line and
what the game says.
