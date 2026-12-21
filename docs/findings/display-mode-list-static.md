# The Display page's Resolution row picks from a list of "WxH" strings the game formats into a fixed global buffer

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`settings-values-session-2026-12-21.md`](../raw-sources/settings-values-session-2026-12-21.md)
- **Functions:**
  - unnamed, at 0x7eea20 | 0x7eea20 | .ecode | Settings | known only | Builds the display-mode list: formats each mode as width x height into the buffer at 0x2ee8f50 and returns a vector of pointers to the entries. | finding; src/Metaphor.Core/hook-signatures.json
  - unnamed, at 0x2ee8f50 | 0x2ee8f50 | .debug | Settings | read | The display-mode list's text buffer: 0x40 bytes an entry, up to 128 entries. | finding; src/Metaphor.Hooks/DisplayModeRead.cs

Case `0x2c` (setting 44, Resolution) of the settings value-widget switch (`0xc18a90`) gets its list of value texts
from `0x7eea20`, which writes entry n of that list as `"%dx%d"` (width, then height) into the global buffer at
`0x2ee8f50 + n * 0x40`, for at most 128 modes. Setting 44's value n then names the text at entry n, which is our reading:
`[NEEDS VERIFICATION]` in the running game, as the raw source also flags. The mod reads that entry and says it as
width by height (#2464).

## Evidence

- **The buffer and its layout.** In `0x7eea20`, `lea r15,[rip+disp32]` at `0x7eea84` loads `0x2ee8f50`. The loop then
  takes the entry's address as the index shifted left by 6 (`shl rbp,6`, so `0x40` bytes an entry) plus `r15`, and
  calls a bounded formatter with size `0x40` (`mov edx,0x40`) and the format string at `0x181e8f0`, `"%dx%d"`, with the
  mode's first two dwords. The loop stops after `0x80` (128) entries (`cmp esi,0x80`). Each entry's address is pushed
  onto the vector the function returns.
- **No other function addresses the buffer by its own address.** `global 0x2ee8f50` lists four instructions, all in
  `0x7eea20`. The control, the same query run the same day on the menus' handle global `0x2ee7338`, lists 25
  instructions, `CampStatusIsOpenBody`'s load at `0x51fad9` among them
  ([`global-query-finds-the-reader-loads.md`](global-query-finds-the-reader-loads.md)). Readers through the returned
  pointers aren't counted by this query.
- **Its callers.** `callers 0x7eea20`: `0xc192ff` in `0xc18a90` (the value-widget switch's case `0x2c`), two calls in
  `0xda55a0`, and a data reference at `0x14c50a80` in `.xcode` (protected, not followed). The read needs none of them:
  it locates the buffer from `0x7eea20`'s own `lea`.
- **Case `0x2c` hands the list to the text-list setter.** Case `0x2c` calls `0x7eea20` and passes the vector it returns
  to `0xc18790`, the setter that picks entry value modulo the list's length
  ([`graphics-value-names-static.md`](graphics-value-names-static.md)). In session 2026-12-21, moving Resolution
  changed setting 44 alone ([`settings-values-session-2026-12-21.md`](../raw-sources/settings-values-session-2026-12-21.md)).
- **What the mod can't tell.** The setter shows entry value modulo the list's length, and the buffer doesn't hold the
  length, so the mod reads entry value as it is. An index past the current list would read an entry left from an
  earlier, longer list; on this page the index comes from that list, so it should stay inside it, `[NEEDS
  VERIFICATION]`. When no mode was found, `0x7eea20` pushes a pointer to a fixed `"1920x1080"` string instead of a
  buffer entry, so entry 0 isn't written: the mod says whatever entry 0 holds, which may be an earlier mode, or the
  number when it isn't digits, `x`, digits and a NUL (`DisplayMode.Of`).

`[NEEDS VERIFICATION]` in the running game: that the buffer still holds the list the page shows while the page is open
(`0xda55a0` also rebuilds it, maybe for another monitor), and that the text matches what a sighted player reads.

## Steps

1. Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`), build above, 2026-12-21: `global 0x2ee8f50`,
   `global 0x2ee7338` (the control), `decompile 0x7eea20`, `disasm 0x7eea20`, `callers 0x7eea20`, `disasm 0xc18a90` (around `caseD_2c`, `0xc192e9`).
2. Section table: `Get-PeSections` from `scripts/dev/ProtectedCode.psm1` on the exe. `.ecode` is `0x1000`–`0x17c0000`
   and `.debug` is `0x2729000`–`0x34b0000`, so neither the function nor the buffer is in `.text1`, `.xcode` or `.xtext`.
   `0x7eea20` is a full function, not a stub that jumps into one.
3. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- <exe>`: `DisplayModeListBuild` matches once, at
   RVA `0x7eea20`; `--bytes <exe> 0x7eea20 0x98` shows the `lea` at `+0x64` (`4C 8D 3D`, `disp32` at `+3`).
