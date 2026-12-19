# The exe's controller-output imports, and the Steam Input interface string (#2288)

- **Source:** our read-only tools on the shipped executable, run on 2026-12-19:
  `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --imports "$METAPHOR_GAME_EXE" <filter>` for the
  filters `xinput`, `dinput`, `hid`, `gameinput`, `wgi`, `windows.gaming` and `steam`; `grep -a -b -o` for the
  interface string; a read-only Python 3 walk of the PE section table (the header bytes only); the shared Ghidra 12.2
  project through `pwsh scripts/dev/ghidra.ps1 global 0x2129e70`. Nothing was patched, run or hooked.
- **Saved:** 2026-12-19.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), checked
  with PowerShell `Get-FileHash` before the runs.

## Imports

```text
XINPUT1_4.dll
  ordinal 2  slot 0x17c1348  2 references
    0x14b39d0  jmp [slot] (.ecode)
    0x10d0a21  call 0x14b39d0 (thunk) (.ecode)
  ordinal 3  slot 0x17c1350  2 references
    0x14b39d6  jmp [slot] (.ecode)
    0x11bc4c19  call 0x14b39d6 (thunk) (.text1)
```

Ordinal 3 is `XInputSetState` and ordinal 2 `XInputGetState`, as named in
[`input-route-2026-11-16.md`](input-route-2026-11-16.md). The other filters:

- `dinput`, `hid`, `gameinput`, `wgi`, `windows.gaming`: "no import matches".
- `steam`: `steam_api64.dll` with ten imports: `SteamAPI_UnregisterCallback`, `SteamAPI_RegisterCallback`,
  `SteamInternal_FindOrCreateUserInterface`, `SteamInternal_ContextInit`, `SteamAPI_GetHSteamUser`,
  `SteamAPI_UnregisterCallResult`, `SteamAPI_RunCallbacks`, `SteamAPI_Init`, `SteamAPI_RestartAppIfNecessary`,
  `SteamAPI_RegisterCallResult`. Steam's interfaces are fetched by version string through
  `SteamInternal_FindOrCreateUserInterface`, so the imports alone don't say which ones the game uses.

## The Steam Input string

`SteamInput006` occurs once in the file, at file offset 34769264 (`0x2128c70`). The section table puts that in
`.udata` (virtual address `0x17c0000`, raw offset `0x17bee00`), so its RVA is `0x2129e70`. `global 0x2129e70` answers
"none found" in all analysed code. Whether the game asks Steam for its input interface, and whether it rumbles through
it, is therefore unknown: a reference from `.text1` or through a table would not show here.

## Section table (excerpt)

| Section | Virtual address | Raw offset |
|---|---|---|
| `.ecode` | `0x1000` | `0x600` |
| `.udata` | `0x17c0000` | `0x17bee00` |
| `.text1` | `0x36c5000` | `0x2d72c00` |
