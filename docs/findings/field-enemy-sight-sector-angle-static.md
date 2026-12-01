# A field enemy's sight angle is a half-angle in radians, and π means all round

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
  (the Debug build's `capture zone` log lines)
- **Sources:** [`field-enemy-sight-zones-static.md`](field-enemy-sight-zones-static.md)
- **Functions:**
  - SectorContains | 0x1413eb400 | .ecode | Field | read | Whether a point lies in a sector: within a radius of an axis and an angle of a forward direction. | finding

For #693. In zone 1 of an enemy's sight (`C+0x1c0`, `C = [enemy+0x3110]`), the float at `+0x34` is a **half-angle in
radians**: the sector test passes when the point's direction is at most that angle either side of the forward. The
float at `+0x30` is the radius, measured across the ground (perpendicular to the axis, which every logged zone holds as
up). An angle of π (as logged) therefore sees all round; the test skips the angle only at 2π or more.

## Evidence

| What | Shows | Settled? |
|---|---|---|
| `0x13eb400`'s disassembly | The point's distance from the axis line is tested against `[zone+0x30]` first. Then, only when `[zone+0x34]` is below the float at `0x1417dc9ec`, the dot of the normalised offset and normalised forward, clamped to [-1, 1], must be at least `cosf([zone+0x34])` (`MOVSS XMM8,[RDX+0x34]` at `0x13eb590`, `MOVAPS XMM0,XMM8` then the call at `0x13eb650`, `COMISS XMM6,XMM0` and `SETNC`). An angle tested by its cosine against the offset's is the angle either side of the forward | Yes, in code |
| The constants, read from the exe's bytes at their file offsets | `0x1417dc9ec` is 6.2831855 (2π); the clamp's bounds `0x1417c6244` and `0x1417c3210` are -1 and 1 | Yes |
| 2,102 `capture zone` lines in the `message-log.txt` of the sessions of 2026-11-30 and 2026-12-01 (Debug build, the maintainer's play) | Every angle is a multiple of π: 0.5236 (π/6) with radius 1500 or 2000 on the stronger enemies (HP 1200 to 6000), 1.1781 (3π/8) with radius 1700 on the 130-HP ones, and 3.1416 (π) with radius 800, 2000 or 2500 on the 432- and 888-HP ones. The axis is `0,1,0` in every non-empty zone; forward has y 0, length 1, and turns as the enemy moves. Twelve lines read an all-zero zone (enemies with HP 4500 and 10000) | Units and sizes yes; that the forward matches the facing a player sees, not checked |
| Radians, not degrees | π/6, 3π/8 and π; read as degrees, the 130-HP enemies would see about 1° either side | Yes |

Still `[NEEDS VERIFICATION]`:

- That crossing the edge is noticed at once: the perception test (`0x650070`) adds the line of sight and zone 2 and 3,
  and how long the player must stay inside before the state changes isn't read.
- Which AI states mean "noticed" (#649): the warning treats 30 and 31 as noticed, from `field-enemy-sight-zones-static.md`.
- Whether zone 2 (`C+0x200`, chosen when the height difference is larger) is wider or narrower than zone 1.

## Steps

1. Ghidra 12.2 with JDK 25.0.5.8, the shared project of the build above
   (`docs/contributors/how-to/query-the-ghidra-project.md`), 2026-12-01: `pwsh scripts/dev/ghidra.ps1 disasm 0x13eb400`
   and the earlier `decompile 0x13eb400`; read the instructions above.
2. The constants: the exe's PE section table maps RVA `0x17dc9ec`, `0x17c6244` and `0x17c3210` to file offsets; read
   four bytes at each as a little-endian float (PowerShell `[BitConverter]::ToSingle`).
3. The logs: in each session folder under `%USERPROFILE%\Documents\MetaphorSessions\`, `grep -o "capture zone.*"`
   over the logs, then count the distinct `radius`, `angle`, `axis` and `forward` values per enemy.
