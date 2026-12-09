# The save and load lists' rows are built by `0x4c2590`, which copies the level from the header and writes the place's two names into each row

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own save files offline
- **Sources:** none, see Steps; builds on [`save-slot-header-in-save-files.md`](save-slot-header-in-save-files.md) and
  [`save-load-slot-screens.md`](save-load-slot-screens.md)
- **Functions:**
  - SaveSlotRowBuild | 0x4c2590 | .ecode | Menus | hooked | Fills one 0x1e8-byte slot row record from the slot's save header, place names included. | finding; src/Metaphor.Hooks/SaveSlotRowHook.cs; src/Metaphor.Core/hook-signatures.json
  - fclSaveLoadMenu vf2 | 0x4c78d0 | .ecode | Menus | known only | The save and load flow's update; builds every row, then hands the rows to the list layout. | finding
  - unnamed, at 0xcf5830 | 0xcf5830 | .ecode | Menus | known only | Copies a row array into a slot list layout's row layout at +0x15ef0 and sets the list's count. | finding
  - unnamed, at 0xcf24b0 | 0xcf24b0 | .ecode | Menus | known only | Copies one StaticArray of row records into another, 0x1e8 bytes a row. | finding
  - LoadSlotSelectLayout vtable | 0x21b7038 | .udata | Menus | known only | The load list's layout class; its vf41 (0xcf3960) returns this+0x22a0. | finding

For #622. Each row the save and load lists show is an `app::ui::layout::load::ListInfo` record of `0x1e8` bytes, built
by `0x4c2590` from the slot's save header. The level is the header's byte at `+0x58`; the place is two names the
builder writes into the row as UTF-32 text, looked up from the header's map id at `+0xE4`. The layout keeps its rows in
a `fw::StaticArray<ListInfo,18>`, not next to its cursor manager, which is why the 2026-12-04 inspector scan found
nothing.

## Evidence

### Where the rows live

- `SaveLoadLayoutBase`'s destructors (`0xcf3710`, `0xcf2470`) reset `this+0x40` to the vtable of
  `fw::ArrayBase<app::ui::layout::load::ListInfo>` (`0x17f4498`); `fw::StaticArray<ListInfo,18>`'s deleting destructor
  (`0x4c4f10`) frees `0x2260` bytes. `0x10 + 18 × 0x1e8 = 0x2260`, and `0x40 + 0x2260 = 0x22a0`, the base's size
  (its destructor frees `0x22a0`). So a row record is `0x1e8` bytes. The count is the `u32` at array `+0x8`.
- The only analysed code that steps through rows `0x1e8` at a time is `0xcf24b0`: it copies one row array into another,
  capped at the target's capacity. Its callers are `0xcf5110` and `0xcf5830`: both copy into the row layout's array at
  `+0x15ef0` (`0xcf5830` first takes the row layout from `vf41`, `this+0x22a0`), set the scroll list at `+0x6e10` to
  the row count with 5 rows shown, and refresh through a stub into `.text1`.
- `fclSaveLoadMenu::vf2` (`0x4c78d0`), state `0xe`, empties its own row arrays at `+0x48` and `+0x22a8`, calls
  `0x4c2590` for slot `0x11` first (the autosave row, when the flag at `+0x45fa` is set) and then for slots 1 up to the
  count at `+0x45fc`, appends each row, and hands the array at `+0x48` to the load list (`0xbbcc60`, through a lookup of
  UI 0x24) or the other list (`0xbbcc50`). Which list each branch is, by the mode at `+0x4508` (1, 3, 5), is
  `[NEEDS VERIFICATION]`. `0x4c6d90` calls the builder 12 more times, not read.

### What a row holds

`0x4c2590 (menu, ListInfo* out, u32 slot, u8 flag)` clears `out`'s fields (zeros, except `-1` at `+0x0C` and `+0x10` and 5 at `+0x14`), reads the header for `slot`
(`0x3b1170(slot)`) and returns `out`. A header with no playtime (`+0x54` = 0) makes an empty row: the byte at
`+0x1E1` is 1, `+0x00` is the slot argument and `+0x14` is 1. Otherwise, as `u32`s unless said:

| Row offset | From the header | What |
|---|---|---|
| `+0x00` | `+0x04` | the slot (file) number |
| `+0x04`, `+0x08` | `+0x08` through two calendar calls | month and day `[NEEDS VERIFICATION]` which is which |
| `+0x0C`, `+0x10` | `+0x0C`, `+0x10` | weekday, time of day |
| `+0x14` | byte `+0x59` | unknown; 2 in every save read, 1 when empty |
| `+0x18`, `+0x1C` | `+0x54` | playtime hours and minutes (`/ 3600`, `% 3600 / 60`), capped at 999:59 |
| `+0x20` | byte `+0x58` | **the level** |
| `+0x24`–`+0x67` | `+0x5C`–`+0x9F`, or a default name | the leader's name, when the header's `+0x1F0` matches the current game; else a default |
| `+0x68`, 47 `u32`s | map id `+0xE4` | **first place name** |
| `+0x124`, 47 `u32`s | map id `+0xE4` | **second place name** |
| byte `+0x1E0` | byte `+0xE0` | unknown flag |
| byte `+0x1E1` | | empty slot |
| byte `+0x1E2` | | set for slot `0x11`, the autosave |

The place: when the header's `+0x1E8` is below 1 and `+0xE4` isn't `0xFFFF`, the two names come from two `.text1`
lookups of the map id (`0x14a8f6770`, through the `0xa022d0` stub, and `0x14a8e74c0`), the same pair the field map's
name strip uses ([`field-map-region-area-name-static.md`](field-map-region-area-name-static.md)); when `+0x1E8` is 1
or more, `0x725ab0` fills both. Each is copied in as up to 47 `u32` characters. That they are UTF-32 code points, as the
header's name is, and that the first is the region the screen shows before its colon ("Grand Trad: Sunlumeo Street"),
are `[NEEDS VERIFICATION by ear]`.

### The level matches the screen

The header's `+0x58`, read as an `int32` in the header finding (513, 567, 572), is two bytes: the level, then 2. Against
what the load list showed:

| Save | Playtime (`+0x54`) | Byte `+0x58` | Shown |
|---|---|---|---|
| `save0001.sav` | 475 s, 000:07 | 1 | slot 1, level 1, 000:07 (by ear, 2026-12-03) |
| `save0009.sav` | 184398 s, 51:13 | 60 | level 60, 051:13 (by ear 2026-12-03, on the autosave row then) |
| autosave of 2026-11-24 | 170330 s, 47:18 | 55 (`567`) | level 55, 47:18 (header finding) |

The autosave file was overwritten after the 2026-12-03 session; `save0009.sav` holds the same playtime and level.
The map ids now: `save0001.sav` 1 (shown "Grand Trad: Sunlumeo Street"), `save0009.sav` 371 (the by-ear "Principality
of Oceana: Forsaken Tower" if it is that save, `[NEEDS VERIFICATION]`), and 65535 with `+0x1E8` = 1 in the two
early saves at 653 and 643 s.

### What the mod reads

The level from the save file (`SaveSlotHeader.Level`), and the place from the finished row: a hook observes `0x4c2590`
after it returns and reads `0x1e8` bytes at `out` (`SaveSlotRowHook`). The builder is a whole `.ecode` function with its
own prologue (not a stub into `.text1`); its first 87 bytes match once on disk. Checked in memory: not yet. The hook was development-only (a Debug build)
until #1788 shipped it in Release, as Debug runs had it. That the rows are built before the list's first focus is spoken is `[NEEDS VERIFICATION]`; state
`0xe` builds them before it hands them to the layout.

## Steps

1. Ghidra 12.2 project of this build: `pwsh scripts/dev/ghidra.ps1 vtable app::ui::LoadSlotSelectLayout`, then
   `decompile` its `vf0`, `vf41`, `0xcf3710` and `0x4c4f10` for the sizes.
2. A read-only headless script over the project listing every instruction outside `.text1` with the scalar `0x1e8`,
   `0x2260` or `0x22a0` (not committed): the `IMUL ..., 0x1e8` pair is in `0xcf24b0`.
3. `callers` up from `0xcf24b0` to `fclSaveLoadMenu::vf2`, then `decompile 0x4c2590` and `disasm 0x4c2590`.
4. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes <exe> tools/Metaphor.SignatureCheck/save-slot-probes.json`:
   one match at rva `0x4c2590`, `.ecode`.
5. The save files: `od -A n -t u1 -j 0x58 -N2` and `-t u4 -j 0x54 -N4` and `-j 0xe4` over `save0000.sav` to
   `save0016.sav`, compared with the by-ear values in #622's comments.
