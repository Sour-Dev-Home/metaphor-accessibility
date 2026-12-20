# Typed text reaches the game as window messages, past the keyboard read

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`pad-and-keyboard-state-2026-11-16.md`](../raw-sources/pad-and-keyboard-state-2026-11-16.md)
  and [`name-entry-static.md`](name-entry-static.md)
- **Functions:**
  - GameMessageLoop | 0x1040a70 | .ecode | Menus | known only | Peeks each message, then translates and dispatches it. | finding
  - GameWindowProc | 0x10c2880 | .ecode | Menus | hooked | The game window's procedure: offers each message to a handler list, then handles the window's own. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/InputHooks.cs
  - unnamed, at 0x10c3c80 | 0x10c3c80 | .ecode | Menus | known only | Calls each handler in the list at global 0x2f130a8 until one takes the message. | finding

For #1086. The keyboard read (`KeyboardRead`) takes `GetKeyboardState`, so the settings menu's block, which empties
that read, can't keep typed text from the game: the main loop translates each key press into character messages
(`WM_CHAR`), which go to the window procedure. The mod keeps those at the procedure while the menu is open.

## Evidence

**The loop.** `TranslateMessage` has three callers. `0x1040a70` runs `PeekMessageW` with `PM_REMOVE`,
`TranslateAcceleratorW` on the window handle at global `0x2f13dc0`, then `TranslateMessage` and `DispatchMessageW`;
`0x10f8ed0` is the same loop in its `A` form. The third, `0x7dfe90`, is an error dialog's own loop (it formats a
system error into an edit box). So each key press the game's window gets is translated, and Windows posts its
character as `WM_CHAR` (Win32 `TranslateMessage` documentation).

**The procedure.** `0x10c2880` takes `(hwnd, message, wParam, lParam)`: its prologue keeps `rcx`, `edx` (32 bits),
`r8` and `r9`, and it calls `DefWindowProcW`. It first hands every message to `0x10c3c80`, which calls each function
in a list (begin at global `0x2f130a8`, end at `0x2f130b0`) until one reports the message taken, and returns that
one's result. Then it handles the window's own messages itself: `WM_SIZE`, `WM_ACTIVATE`, `WM_PAINT`, the mouse
messages `0x200` to `0x20c`, `WM_DEVICECHANGE`, `WM_EXITSIZEMOVE`, `WM_IME_SETCONTEXT`, and `WM_KEYDOWN`,
`WM_SYSKEYDOWN` and `WM_SYSKEYUP` for Alt and F10. It handles no character message itself, so a character reaches the game through a
handler in the list or not at all.

**F10 and Alt never reach `DefWindowProcW`.** For `WM_KEYDOWN` (`0x100`), `WM_SYSKEYDOWN` (`0x104`) and `WM_SYSKEYUP`
(`0x105`), the procedure compares `wParam` with `VK_MENU` (`0x12`, at `0x10c2929`) and `VK_F10` (`0x79`, at `0x10c292f`)
and returns 0 at once for either; every other key goes on to `DefWindowProcW` (or the procedure in global `0x2f13de0`
when one is set). Windows opens the window menu from `DefWindowProc`'s handling of those messages (it sends
`WM_SYSCOMMAND` with `SC_KEYMENU`; Win32 `WM_SYSKEYDOWN` and `WM_SYSCOMMAND` documentation), so the game's own procedure
keeps F10 from opening it: no fix is needed for #2171's F10. Two things run first and could still take it: the handler
list (`0x10c3c80`, contents not read) and the mod's hook, which passes every message but a character one to the game's
procedure. F10 makes no character. The key still shows as held to the keyboard read, whose `GetKeyboardState` reads the
thread's key state: its loop over keys 8 to `0xEF` skips only codes in two tables for keys below 32 and from `0xA6`
([pad and keyboard state](../raw-sources/pad-and-keyboard-state-2026-11-16.md)), so F10 (`0x79`) is listed. That it is
heard in the game is #2171's by-ear check.

**Not readable.** Which code registers the window class with this procedure: its only reference is a table entry
in `.xcode` (`0x14cbe7d8`). Which handler in the list takes the name entry's characters, and that the name entry's
keyboard (`NameEntryKeyboard_System`, whose character code jumps into `.text1`) takes them from `WM_CHAR` at all:
`[NEEDS VERIFICATION]`. The 2026-11-29 session on #1086 heard letters reach the name with the keyboard read emptied,
which fits; a run of this hook settles it.

## Steps

Ghidra 12.2 headless through `scripts/dev/ghidra.ps1` (the shared project,
[how-to](../contributors/how-to/query-the-ghidra-project.md)): `callers TranslateMessage`, `callers DefWindowProcW`,
`callers RegisterClassExW`, `callers 0x10c2880`, then `decompile` of `0x1040a70`, `0x10f8ed0`, `0x7dfe90`, `0x10c2880`
and `0x10c3c80`; on 2026-12-20, `disasm 0x10c2880` for the key compares. Sections and bytes with
`tools/Metaphor.SignatureCheck --bytes` at `0x10c2880`, `0x10c3c80`, `0x1040a70` and `0x14cbe7d0`. The signature
`GameWindowProc` matches once on disk (`--probes` with `tools/Metaphor.SignatureCheck/window-proc-probes.json`).

In the game, with a Debug build: open F2 on a name entry screen and type; the name should not change, and closed, it
should.
