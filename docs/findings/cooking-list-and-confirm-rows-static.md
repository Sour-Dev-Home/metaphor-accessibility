# The cooking list keeps its dishes as item contents, and its confirm has two flag rows

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-inventory-2026-11-17.md`](../raw-sources/field-inventory-2026-11-17.md) (cooking at the base:
  `CookingChoice`, `CookingComfirmChoice`); builds on
  [the battle item list note](battle-item-list-rows-hold-item-ids-static.md) (the `datItemContents_tag` array layout)
- **Functions:**
  - unnamed, at 0xe64900 | 0xe64900 | .ecode | Menus | known only | `CookingChoice`'s constructor: its `StaticArray<datItemContents_tag,85>` at `+0xe98`, count `+0xea0`, filled from a list of dishes, each kept when its ID isn't `0xffff` and a check (`0x436a290`) passes. | finding
  - CookingChoice::vf16 | 0xe69ee0 | .ecode | Menus | known only | Gives the cursor up to 8 shown rows and `+0xea0` rows. | finding
  - CookingChoice::vf14 | 0xe6a3f0 | .ecode | Menus | known only | Returns early on a story-flag pair (`0x3999` set, `0x399a` clear); otherwise builds the rows. | finding
  - CookingComfirmChoice::vf14 | 0xe6a5d0 | .ecode | Menus | known only | Two item selectors, each handed its row number (0, 1) as `CookingFlag`; fetches no message. | finding
  - CookingComfirmChoice::vf16 | 0xe6a070 | .ecode | Menus | known only | Sets the cursor up as 2 by 1 (`0xe9cfa0`). | finding

For #1917. Three cooking classes were unhandled in the [screen census](../contributors/reference/screen-census.md);
no session folder names them, but the 2026-11-17 capture logged the list and its confirm at the party's travelling base
(choose a dish, pick a quantity, confirm). This note covers the list and the confirm; the quantity step,
`CookingNumberSelectChoice`, is in [the unnamed screens note](fourteen-unnamed-screens-static.md).

The mod says each screen's name and positions, behind the testing settings `cookingList` and `cookingConfirm`, and dev
mode logs the list's rows (`OwnerStates.Cooking`). The hook layer is unchanged.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Dishes, `+0xe98`, count `+0xea0` | `0xe64900` stores `fw::StaticArray<datItemContents_tag,85>` at `+0xe98` (85 at `+0xea0`, then 0), and appends 8-byte entries, raising `+0xea0`; `vf16` gives the cursor `+0xea0` | High |
| Row layout | The next array, `StaticArray<datItemContents_tag,512>`, is at `+0x1150` = `+0xea8` + 85 × 8, so rows start at `+0xea8`, as in the battle item list | High for 8-byte rows from `+0xea8`; item ID as the first `int` is `[NEEDS VERIFICATION]` here |
| Dish names | Each row also builds a `StaticArray<cook::MaterialInfoItem,3>` of ingredients; no message call was traced | Whether names are fetched by serial, and in what order with the ingredients', is `[NEEDS VERIFICATION]`, so the mod says positions only |
| Confirm rows | `vf14` loops twice, setting `CookingFlag` to the row number; `vf16` sets up 2 by 1 | High for two rows; which is yes, their names, and whether its cursor reports positions as a list does are `[NEEDS VERIFICATION]` |

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21fe768`, `vtable 0x21ff908`, `vtable 0x21ff038`; `global 0x21fe768`, `global 0x21ff908`.
2. `decompile` `0xe64900`, `0xe69ee0`, `0xe6a3f0`.
3. `decompile` `0xe6a070`, `0xe6a5d0`.

**To check live** (dev mode, both settings on): at the base's kitchen, move over each dish and note its name on screen
against the position said and the `owner-state` line; pick one, and at the confirm note which position is yes.
