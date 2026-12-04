# MapVirtualKeyW gives the navigation keys no extended prefix (#1538)

- **Source:** Microsoft Learn, read on the date below, and a probe of `user32.dll` on Windows 11 Pro 10.0.26200.
  - [MapVirtualKeyW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-mapvirtualkeyw)
    (`ms.date` 2018-12-05, updated 2025-07-01, sdk-api-build commit `fa53641576e3603fa7b66d3a4ad969d3ce49d6f3`).
  - [Keyboard Input Overview](https://learn.microsoft.com/en-us/windows/win32/inputdev/about-keyboard-input)
    (`ms.date` 2025-07-14, updated 2026-07-08, win32-pr commit `b584d62f251cdc042d3f1593417c724877cf69d5`).
- **Saved:** 2026-12-04.
- **Game build:** none; this is about Windows, not the game.

## What Microsoft documents

MapVirtualKeyW, `MAPVK_VK_TO_VSC_EX` (4): "The uCode parameter is a virtual-key code and is translated into a scan
code. [...] If the scan code is an extended scan code, the high byte of the returned value will contain either 0xe0 or
0xe1 to specify the extended scan code. If there is no translation, the function returns 0."

Keyboard Input Overview, "Extended-Key Flag": "The extended keys consist of the Alt and Ctrl keys on the right-hand side
of the keyboard; the Insert, Delete, Home, End, Page Up, Page Down, and Arrow keys in the clusters to the left of the
numeric keypad; the Break (Ctrl+Pause) key; the Print Screen key; the Divide (/) and Enter keys on the numeric keypad;
and the Windows and Application keys. Note that the Num Lock key has a separate scan code from the Pause key (which uses
the same scan code without the extended-key flag), and is not considered an extended key despite appearing in the
extended key name table."

The same page's scan code table gives Up Arrow as `0xE048` and "Keypad 8 and Up Arrow" as `0x0048`.

## The probe

PowerShell 7, `Add-Type` declaring `MapVirtualKeyW(uint, uint)` and `GetKeyNameTextW(int, StringBuilder, int)` from
`user32.dll`; for each code, `MapVirtualKeyW(vk, 4)`, then `GetKeyNameTextW` with the scan code's low byte in bits 16-23
and bit 24 set only when the high byte is `0xE0` (what `WindowsKeyNames` did), and again with bit 24 always set. US
English layout.

| VK | Key | `MapVirtualKeyW(vk, 4)` | Name as before | Name with bit 24 |
|---|---|---|---|---|
| `0x26` | Up | `0x0048` | Num 8 | Up |
| `0x28` | Down | `0x0050` | Num 2 | Down |
| `0x25` | Left | `0x004B` | Num 4 | Left |
| `0x27` | Right | `0x004D` | Num 6 | Right |
| `0x24` | Home | `0x0047` | Num 7 | Home |
| `0x23` | End | `0x004F` | Num 1 | End |
| `0x21` | Page Up | `0x0049` | Num 9 | Page Up |
| `0x22` | Page Down | `0x0051` | Num 3 | Page Down |
| `0x2D` | Insert | `0x0052` | Num 0 | Insert |
| `0x2E` | Delete | `0x0053` | Num Del | Delete |
| `0x68` | Numpad 8 | `0x0048` | Num 8 | Up |
| `0x6F` | Numpad / | `0xE035` | Num / | Num / |
| `0x90` | Num Lock | `0x0045` | Pause | Num Lock |
| `0xA3` | Right Ctrl | `0xE01D` | Right Ctrl | Right Ctrl |
| `0x5B` | Left Windows | `0xE05B` | Left Windows | Left Windows |
| `0x2C` | Print Screen | `0x0054` | Sys Req | (none) |
| `0x13` | Pause | `0xE11D` | Ctrl | Right Ctrl |

So the high byte is missing for the navigation keys, though Microsoft lists them as extended, and Up and Numpad 8 map
to the same scan code: only the virtual-key code tells them apart.
