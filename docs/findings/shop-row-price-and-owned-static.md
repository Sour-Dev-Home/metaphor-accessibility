# A shop row's record holds its item, a count and its price, at fixed offsets in the shop choice

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps
- **Functions:**
  - unnamed, at 0xe77370 | 0xe77370 | .ecode | Menus | known only | The shop's buy list builder: one row record per stocked item. | finding
  - unnamed, at 0xe77110 | 0xe77110 | .ecode | Menus | known only | The shop's sell row builder: one row record per owned item, after a "Sell All" row. | finding
  - unnamed, at 0xe6def0 | 0xe6def0 | .ecode | Menus | known only | Pushes one `0x68`-byte row record onto the shop choice's row array. | finding

For #197. `ItemShopChoice` keeps its rows' records in a `StaticArray` at `+0x64d0`: count `+0x64d8`, records from
`+0x64e0`, `0x68` bytes each, in cursor order. Each record's `+0x0` is the item ID, `+0x4` a count and `+0x8` the
row's price. The mod reads them as `ShopRows` (`src/Metaphor.Core/Menus/ShopRows.cs`), behind the testing setting
`shopValues`. It builds on [the shop rows note](shop-rows-quantity-and-rank-up-notice-static.md) and
[the stock note](follower-availability-and-shop-stock-static.md).

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Row array | `0xe6def0` takes the array (`rcx` = choice `+0x64d0`) and a record; it grows the count at array `+0x8` and copies the record to element `count − 1` at `0x1a` `int`s (`0x68` bytes) each, from the array's element base | High |
| Element base | inline at array `+0x10` (choice `+0x64e0`), as the stock note's other `StaticArray`s; capacity 1536, which ends the rows at `+0x2d4e0`, the address the list builder `0xe76430` loads next (`lea r15, [rdi + 0x2d4e0]`) | High for the layout, medium for reading inline |
| Row order | the buy builder clears the array (`+0x64d8` = 0), then loops over the item rows at `+0x2d560` in order and pushes one record each, so record *n* is cursor row *n*. The list builder `0xe76430` also clears it before calling `0xe77110` per row, but that each Sell tab's records match its cursor rows, after "Sell All" and after a tab switch, is unchecked | High on Buy; Sell `[NEEDS VERIFICATION]` |
| Item ID, `+0x0` | buy: `[rsp+0x20]` ← the row's item ID (`[rdi]`); sell: the same | High |
| Count, `+0x4` | buy: `0xf2d350(item, 0)`, the byte result zero-extended (`movzx eax, al`); sell: `0xf2d350(item, 1)`. `0xf2d350` is a jump stub into `.text1`, not followed. That it is the owned count the "Have" column shows is the earlier note's lead | Stored value high; meaning `[NEEDS VERIFICATION]` |
| Price, `+0x8` | buy: `0xf31100(item, choice + 0x64c4)`, the shop's price helper; sell: `0xf31740(item)`, the helper the quantity step's sell mode prices with | High on Buy; that `0xf31740` is the sell price, medium |
| Stock, `+0x10` | buy: `0xf323c0`'s count, with a flag byte at `+0x14` set to 1 unless the count is 99 (unlimited) | Medium; not spoken |
| "Sell All" | the sell row builder first pushes a record with item `0xffff` and a price from `0xe85ff0`, which fills a `StaticArray<datItemContents_tag,1536>` for category 6, sums each entry's count (byte at `+0x4`) × `0xf31740(entry)` where `0xf342d0(entry)` is true, and returns it clamped to 0 to 9999999. The mod says it as the row's total (#2133) | High in code; that it is the total the screen draws `[NEEDS VERIFICATION]` |

The shop layout's total multiplies the count by a row record's `+0xc` (the earlier note); in these records `+0xc` is
never written by the buy builder, so the layout's row record is either another copy or the earlier reading is off by
one field `[NEEDS VERIFICATION]`. The quantity step's own unit price (`PurchaseNumSelectChoice +0x424`) is what the
mod multiplies, not this field.

Nothing was read live: no logged session has a shop row record or a `quantity this=` line (the 2026-11-22 and
2026-11-23 sessions passed the shop before the probe; 2026-12-01c installed it but bought nothing).

## Steps

Ghidra 12.2, the project `scripts/dev/ghidra.ps1 build` makes for this build, on 2026-12-01:

1. `ghidra.ps1 decompile 0xe77370` and `disasm 0xe77370`: the stores to `[rsp+0x20]` to `[rsp+0x40]` around the calls
   at `0xe77499` (`0xf31100`), `0xe774b1` (`0xf2d1d0`), `0xe774bf` (`0xf2d350`) and `0xe774d5` (`0xf323c0`), copied
   to the record at `[rbp−0x49]`, which `0xe77566` passes to `0xe6def0` with `rcx` = `r15 + 0x64d0`.
2. `ghidra.ps1 decompile 0xe6def0`: the element stride (`puVar10 + (n − 1) * 0x1a`).
3. `ghidra.ps1 disasm 0xe76430`: the per-row call to `0xe77110` when the mode at `+0x64c0` isn't 0, and to
   `0xe77370` when it is.
4. `ghidra.ps1 disasm 0xe77110`: the `0xffff` record, then each row's `0xf2d350(item, 1)` at `0xe772a0` and
   `0xf31740(item)` at `0xe772d1`, copied to `[rbp−0x70]` and pushed at `0xe77344`.
5. `ghidra.ps1 decompile 0xe85ff0` (2026-12-17, #2133): the category-6 array, the loop summing count × `0xf31740`
   over entries `0xf342d0` accepts, and the clamp to 9999999.

**To check live** (Debug build, `shopMenu` and `shopValues` on): at a shop, Buy, move over three rows and note each
spoken price and owned count against the screen's price and "Have"; Sell, the Exchange and Use tabs, the same,
including the first row after each tab switch; then pick an item,
press up three times and down once, and check each spoken count and total; confirm and buy.
