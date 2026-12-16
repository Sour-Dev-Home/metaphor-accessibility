# The game loads every icon-point variant `exist_mipoint.dat` lists for a map, not one picked by story

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept
  in git-ignored `extracted/`
- **Sources:** none, see Steps; follows [`objective-map-icon-points-static.md`](objective-map-icon-points-static.md)
  and [`objective-guidance-gaps-chapter-1-static.md`](objective-guidance-gaps-chapter-1-static.md) (B1, "Variant files")
- **Functions:**
  - unnamed, at 0x873f000 | 0x873f000 | .text1 | Field | known only | Loads one map's icon-point file: takes the map id and a variant byte, formats `mip_%04d_%03d_%03d.dat` from the map's field numbers and the variant. | finding
  - unnamed, at 0x71dc50 | 0x71dc50 | .ecode | Field | known only | `jmp` stub to `0x873f000`. | finding
  - unnamed, at 0x87515dd | 0x87515dd | .text1 | Field | known only | Gets a map's list of variant bytes, then calls `0x71dc50` once per variant and keeps each result in a list. | finding
  - unnamed, at 0x5358f0 | 0x5358f0 | .ecode | Field | known only | Called by `0x87515dd` with the map id; returns the list it loops over. Its body jumps into protected code at once. | finding

For #652. A map's icon points are the points of **every** variant file listed for its field, not of one variant chosen
by story state: the loader loops over the map's variant list and loads each file. So the fort (`f_0150_002`) has dungeon
row 2's point from `_000` and rows 3 and 4's from `_002` at once, and each point shows by its own kind and index, as in
a single file. The number is the point's floor on the minimap
([note](map-icon-point-variant-is-the-minimap-floor-static.md), #2048). That each loaded point is drawn by its own index
alone is `[NEEDS VERIFICATION]`: the drawing side wasn't read.

## Evidence

**The loader.** The format string `COMMON/field/source/layout/map_icon_point/mip_%04d_%03d_%03d.dat` is at RVA
`0x180d390` (`.udata`). Its one RIP-relative `lea` is at `0x873f0af`, in the function at `0x873f000`
(`.text1`), whose bytes decode as plain x86-64:

- It takes `rdx` (kept in `r14`), a pointer to a `u16` map id, and `r8` (kept in `r15`), a pointer to a byte.
- It looks the map up in a table of `0x2c`-byte rows (`imul rdx, rdi, 0x2c` then `+0x10`, the shape of `MapData.bin`),
  takes the row's `u16` at `+0xe`, and reads a second table of `0x18`-byte rows at that index: the `u16`s at `+0x10`
  and `+0x12` become the name's first two numbers.
- The third number is `movzx eax, byte [r15]`: the variant byte the caller passed. It calls a formatter with a
  `0x200`-byte buffer, the format string, then those three numbers.

Its only caller is a `jmp` stub at `0x71dc50` (`.ecode`), called once, from `0x8751643` in the function at
`0x87515dd`. That function:

- passes the map id at `[rdx]` to `0x5358f0` and gets back a `begin, end` pair of byte pointers;
- loops `rdi` from `begin` to `end` one byte at a time (`movzx eax, byte [rdi]` at `0x8751630`, `inc rdi` at
  `0x87517ad`, `cmp rdi, [rbp-0x29]`, `jne` back to `0x8751630`), calling the loader with each byte as the variant;
- builds a path from each result and appends what it opens to a list it holds at `+0x8` (`[r15+0x10]` against
  `[r15+0x18]`, a vector's end and capacity).

What `0x5358f0` returns is `[NEEDS VERIFICATION]` beyond its shape: its body is a `jmp` into protected code. That it is
the map's variants from `exist_mipoint.dat` fits the data below.

**The data.** `exist_mipoint.dat` is a `0xc`-byte header (`u32` 1, `u32` count 133, `u32` `0xc`, the first entry's
offset) and 133 `u16` triples `a, b, c`, one per file: the archive holds exactly 133 `mip_*.dat` files, so no file
is left out of the list, and a reader that follows the list misses none. A field can have several: `f_0150_002` lists `(150, 2, 0)` and
`(150, 2, 2)`; `f_0153_004` lists `_002`, `_003` and `_004`, one dungeon point each (rows 11, 12, 13). Several fields
have no `_000` at all (`f_0153_003`, `_004`, `_009`, `_012`, `_014`), so a reader of `_000` alone sees no point there.
Each `mip` file's header repeats its map id at `+0x4` and its variant at `+0x8` (`mip_0150_002_002.dat`: map 138,
variant 2).

The variants' points don't read as alternatives of one another: across a field's variants, indices mostly don't repeat
(`f_0153_004`: 11, 12, 13; `f_0150_002`: 2, then 3 and 4), and `f_0177_002`'s `_007` and `_008` hold two different
quests' points. One case repeats an index: `f_0155_003` has dungeon row 37 in `_000` at `(1478, 297)` and in `_001` at
`(1395, 345)`. Loaded together, that row has two points.

## Steps

1. Game exe from the Steam install, build above. Python 3.12 scratch scripts outside the repository, reading the exe's
   bytes only: find the string's file offset and RVA from the section table; scan every executable section for
   `48|4C 8D /r` with RIP-relative `disp32` landing on `0x180d390` (one hit), then for `E8`/`E9` `rel32` landing on
   `0x873f000` (one: the stub) and on `0x71dc50` (one: the call at `0x8751643`).
2. Dumped the bytes from `0x873f000` to `0x873f110` and from `0x87515dd` to `0x87517f0` and decoded them by hand; the
   instructions quoted above are those. The shared Ghidra project (`scripts/dev/ghidra.ps1`) was locked by another
   query for the whole session, so `disasm` of both functions is the check still to run `[NEEDS VERIFICATION]`.
3. `exist_mipoint.dat` and the `mip` files from the main checkout's git-ignored `extracted/` (`tools/Metaphor.CpkExtract`),
   walked with the icon-points note's layout; `MapIconPoints.ParseExisting` (#652) reads the list the same way.
