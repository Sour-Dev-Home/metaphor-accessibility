# The Status menu's point screen holds the level-up screen's fields but writes only the points

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`level-up-point-distribution-choice-static.md`](level-up-point-distribution-choice-static.md)
- **Functions:**
  - StatusDistributionPointChoice::vf73 | 0x140dbf660 | .ecode | Menus | known only | Refresh: copies the rows' points into the shared struct and sets the points left. | finding
  - StatusDistributionPointChoice::vf0 | 0x140dbff40 | .ecode | Menus | known only | Set-up: the member, a level and the mode byte from its argument. | finding
  - unnamed, at 0x140dba120 | 0x140dba120 | .ecode | Menus | known only | The Status base's constructor: the rows' array of 5 and the member at `0xffff`. | finding
  - unnamed, at 0x140dba4a0 | 0x140dba4a0 | .ecode | Menus | known only | StatusDistributionPointChoice's constructor: the base, then the shared struct at `+0x428`. | finding
  - unnamed, at 0x140b9ee90 | 0x140b9ee90 | .ecode | Menus | known only | Builds the struct at `+0x428`: two `StaticArray<u32,5>`, one `StaticArray<char,5>` and the points. | finding

For #1917's census. `StatusDistributionPointChoice@ope@ui@app` (vtable `0x21d8c20`) and the level-up screen's
`ResultDistributionPointChoice` are both `DistributionPointChoiceBase<…>`, and both hold the same fields at the same
offsets from `+0x3e0` to `+0x494`, so the cursor hook's level-up read serves both. The Status screen's refresh writes
only the points put in (`+0x438`) and the points left (`+0x490`); its shown values (`+0x460`) stay the constructor's 0,
so the mod takes the value now from the member's base stat. All static, `[NEEDS VERIFICATION]` live.

## Evidence

| Field | Where | Evidence | Confidence |
|---|---|---|---|
| Layout | `+0x3d8` | `vf74` and `vf75` pass it to `0xba2bc0` and `0xba2460`, the Status layout's refreshes | High |
| Member (chara ID) | `+0x3e0`, `u32` | the base's `vf0` copies it from its argument's `+0x8`; the constructor sets `0xffff`; `vf73` passes it with each stat index to `0xf2a000` (party unit by ID, then a `.text1` call) | High that it is a character ID; which member opens it `[NEEDS VERIFICATION]` |
| Rows' points | list at `+0x3e8`, count `+0x3f0` | the base constructor makes a `StaticArray<int,5>` there; `vf73` reads row `i` | High |
| Mode byte | `+0x425` | written by the base's `vf0`; Status `vf73` never reads it | High that this screen ignores it |
| Points put in | `+0x438` (array at `+0x428`, count `+0x430`) | `vf73` copies each row into it | High |
| Shown values | `+0x460` (array at `+0x450`, count `+0x458`) | `0xb9ee90` sets the count to 5 and zeroes the data; nothing in Status's own code writes it (`offset 0x460` lists no Status function) | Medium: the layout's own code may, through the array's accessor |
| Points left | `+0x490`, `int` | `vf73`: `0x3c81b0()` (which calls `0x3b07e0(0x99)`) minus the rows' sum, on every refresh | High |

`vf72` is empty for the Status base (`0xdbfe40` returns), so `vf73` is reached another way than the level-up screen's
`vf72`; that it runs before each input's cursor read is `[NEEDS VERIFICATION]`. `vf76` returns 1. The counter
`0x3b07e0(0x99)` is the one the level-up screen hands out, so this is likely where points left unspent there are spent
later `[NEEDS VERIFICATION]`.

What the mod says as "now" is the unit's base stat (`PartyMember.Stats`, unit `+0x2a + i`), the number the level-up
screen starts from (`UnitStat`). The Status layout's stat panel draws both the stat with equipment and the base
([`status-page-stats-with-equipment-static.md`](status-page-stats-with-equipment-static.md)); which this screen shows
for the value after the points is `[NEEDS VERIFICATION]`.

## Live check

With dev mode, the level-up rule's owner-state span (`+0x3e0`, `0xb8` bytes) now logs on this screen too: open it, put
a point in, take it out, and check `+0x438`, `+0x460` and `+0x490`.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-10.

1. `vtable 0x21d8c20`; `vtable 0x21d9540` to compare.
2. `decompile` `0xdbf660`, `0xdbfe40`, `0xdbf260`, `0xdbddf0`, `0xdbddb0`, `0xdbf170`, `0xf2a000`.
3. `offset 0x460`; `offset 0x425`.
4. `decompile` `0xdbff40`, `0xba2bc0`, `0xdbefb0`, `0xdbda00`; `global 0x21d8c20`.
5. `decompile` `0xdba4a0`, `0x3c81b0`, `0xdba120`, `0xdba3c0`, `0xb9ee90`, `0xba2460`; `callers 0xdba4a0`
   (`0xd54ce0`, `0xd5c6b0`, not followed).

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
