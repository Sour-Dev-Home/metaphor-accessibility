# Of 14 unnamed screen classes, chapter 1 reaches six, later chapters six, and two were never seen to open

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's data files from `base.cpk` offline
- **Sources:** [`field-inventory-2026-11-17.md`](../raw-sources/field-inventory-2026-11-17.md) (choosing a dish, then a
  quantity); [`metaphor-whole-game-map-2026-11-20.md`](../raw-sources/metaphor-whole-game-map-2026-11-20.md) (mask and
  vessel crafting from 08/29); builds on
  [the cooking note](cooking-list-and-confirm-rows-static.md),
  [the appraisal note](shop-appraisal-and-equip-pick-rows-static.md) and
  [the skill cost note](skill-cost-from-skill-tables.md)
- **Functions:**
  - CookingCountStep | 0xe667d0 | .ecode | Menus | hooked | The cooking quantity step's event function: steps the count at `+0x400` up to `+0x404` and copies it to the shown one at `+0x3e4`. | finding
  - unnamed, at 0xd5c6b0 | 0xd5c6b0 | .ecode | Menus | known only | The screen factory: makes a screen's choice from a screen number; the only code found that makes the 14. | finding
  - AcademiaCustomSkillCharaSel::vf14 | 0xe12c20 | .ecode | Menus | known only | Fills the member rows' character IDs. | finding
  - unnamed, at 0xe41850 | 0xe41850 | .ecode | Menus | known only | Fills `AcademiaSelectCustomSlot`'s rows: the archetype's own skills padded to 13, then its slots. | finding
  - unnamed, at 0x50e820 | 0x50e820 | .ecode | Menus | known only | Fills `AcademiaCustomSkillChoice`'s rows: whether the archetype has the skill, and the skill ID. | finding
  - unnamed, at 0xf2b0b0 | 0xf2b0b0 | .ecode | Menus | known only | A skill's inheritance cost, from a table of ID and cost pairs. | finding
  - unnamed, at 0x897cb0 | 0x897cb0 | .ecode | Menus | known only | Finds a skill's pair in the inheritance cost table, the first whose ID matches. | finding
  - unnamed, at 0x3d4600 | 0x3d4600 | .ecode | Menus | known only | Whether a skill is in the inheritance cost table; the skill pick's fill (`0xe849b0`) keeps only those. | finding
  - unnamed, at 0x3b0c10 | 0x3b0c10 | .ecode | Menus | known only | Returns the party's MAG, which the skill pick compares with the cost. | finding
  - unnamed, at 0xe75570 | 0xe75570 | .ecode | Menus | known only | Lists the Purify list's purify records (sets 0 to 0x5b), one row each. | finding
  - unnamed, at 0xe69960 | 0xe69960 | .ecode | Menus | known only | `CookingNumberSelectChoice`'s event lambda, the only caller of `0xe667d0`, passing the slot holding the choice. | finding
  - unnamed, at 0xe76870 | 0xe76870 | .ecode | Menus | known only | Fills `ItemShopDispelChoice`'s rows. | finding

For #2124. The [screen census](../contributors/reference/screen-census.md) listed 14 classes nothing in the mod named.
The exe makes all 14, each from one case of the factory `0xd5c6b0`, whose number comes from code that can't be read. So
that a class can be made doesn't show that the game opens it; the verdicts below rest on the game's scripts, flags and
labels. None of the 14 is in any session's message log up to 2026-12-16; the session recordings weren't searched.

Five of the six Special Experiments screens are voiced since; their rows, and why the other three say nothing, are
in [the Special Experiments note](special-experiments-rows-and-recipes-static.md).

## Verdicts

| Class | What it is | Opens |
|---|---|---|
| `AcademiaCustomSkillCharaSel`, `AcademiaSelectCustomSlot`, `AcademiaCustomSkillChoice` | Skill inheritance: who, which slot, which skill | **Chapter 1**, from June 11 with More's first quest taken |
| `ItemShopDispelChoice` | The church shop's Purify list | **Chapter 1**, from June 12 with a Royal Virtue at rank 2 |
| `ShopItemShopResultAppr` | The items an appraisal gives | Not settled: chapter 1 at the earliest, if appraising opens it and anything appraisable is owned |
| `CookingNumberSelectChoice` | How many of a dish to cook | **Chapter 1**, from about June 24, at the runner's kitchen |
| `AcademiaShopTopChoice`, `AcademiaShopChoicePersona`, `AcademiaShopChoiceSummon`, `AcademiaShopConfirmChoicePersona`, `AcademiaShopConfirmChoiceSummon`, `AcademiaPurchaseNumSelectChoicePersona` | Special Experiments: making masks and vessels | Later chapters |
| `HumanParamChoice` | A Royal Virtues camp layout with no rows | Not seen to open |
| `TitleMenuChoice` | A title menu with empty row functions | Not seen to open; a likely leftover |

## Evidence

- **Skill inheritance.** The Akademeia menu (`0xe42aa0`) adds its row 1 when `0xf33560` passes: flag `0x1177` set and
  quest 123 past status 1. `schedule_01_06` sets `0x1177` on June 11, and quest 123's `QuestID.bin` record is follower
  15's rank 1 to 2. A follower tutorial announces the feature. That row 1 is this feature is by the gate, not seen.
- **Special Experiments.** Another row needs flags `0x3911` and `0x1113`; its shop's second row needs `0x3912` and
  `0x1114`. Scripts test `0x1113` and `0x1114` beside the masked dancer and summoner bookshelves (classes 47 and 51),
  no chapter 1 script sets them, and the whole-game map dates the crafting to 08/29.
- **Purify.** Scripts open shop 5 at the Grand Trad church (`npc_0011_008_CHURCH_01_01`) after flag `0x117e`, set on
  June 12, once `HumanParamGetLevel(1)` is 2. Which virtue 1 is (Wisdom, counting from 0) is `[NEEDS VERIFICATION]`.
- **Appraisal results.** By its name, its array of five `datItemContents_tag` and the "acquired items" label. That
  appraising opens it, whether purifying does too, and whether chapter 1 holds anything to appraise are
  `[NEEDS VERIFICATION]`.
- **Cooking quantity.** The 2026-11-17 capture recorded a quantity being picked after a dish at the travelling base; the
  class was not logged then. Scripts offer cooking on map 30 (the runner: `f_0030_001`'s cooking object) and at the Grand
  Trad inn (`fini_0011_001`). Map 30's script gates on story flags up to `0x1193`, within chapter 1's `0x1166` to
  `0x1193`; that it opens about June 24 is read from the schedule scripts, `[NEEDS VERIFICATION]` in play.
- **`HumanParamChoice`.** Its `vf14`, `vf16` and `vf17` are empty, so it has no rows to say. The Royal Virtues screen a
  player opens is [field scene 4](royal-virtues-screen-is-field-scene-4-static.md), voiced by `royalVirtues`. That this
  class is what draws it is `[NEEDS VERIFICATION]`.
- **`TitleMenuChoice`.** Every logged title menu is `TitleChoice`, which the mod voices.

## Where the rows are

Offsets are from the choice. All are static only: `[NEEDS VERIFICATION]` live. An element base is taken as the array
plus `0x10`, as on the Equipment swap.

| Class | Rows | Fields |
|---|---|---|
| `AcademiaCustomSkillCharaSel` | IDs `+0x450`, count `+0x448`, at most 19 | character ID (`int`) |
| `AcademiaSelectCustomSlot` | `+0x520`, count `+0x518`, 16 bytes, at most 17 | `+0x0` skill ID, `0xffff` for none; rows 0 to 12 are the archetype's own, 13 on are the slots, where `0xe44580` opens the cursor |
| `AcademiaCustomSkillChoice` | `+0x61d8`, count `+0x61d0`, 8 bytes | `+0x0` 1 when the archetype has the skill, `+0x4` skill ID |
| `ItemShopDispelChoice` | `+0x4c8`, count `+0x4c0`, `0x68` bytes | `+0x0` item, `+0x8` fee, `+0x1c` state (1 when money or items are short), `+0x20` the item it becomes |
| `ShopItemShopResultAppr` | `+0x3f0`, count `+0x3e8`, 8 bytes, at most 5 | `+0x0` item ID |
| `CookingNumberSelectChoice` | none | `+0x3e0` dish, `+0x3e4` shown count, `+0x400` working count, `+0x404` most |

## The tables behind them

| File in `base.cpk` | Layout | Check |
|---|---|---|
| `COMMON/init/data/KEISYO.bin` (2,240 bytes) | 8-byte name, `u32` count (278), then from `+0x10` 8-byte records: skill ID, MAG cost | 278 × 8 + 16 is the file's size. `0xf2b0b0` returns the second `int` of the pair whose first is the skill, and the pick refuses when the party's MAG (`0x3b0c10`) is below it. That this file is that table is `[NEEDS VERIFICATION]` |
| `COMMON/shop/Dispel_Data.bin` (4,972 bytes) | `u16` *n* (1,658), a map to `+2n`, then *n* − 2 bytes of 18-byte records of `u16`s: item, fee, three pairs of needed item and count, the item it becomes | 92 whole records, 81 used, for 57 items; 50 become the next item ID. 16 items have more than one record, each its own row (`0xe75570` lists records, not items), so the mod matches the row's fee (`+0x8`) to pick one, and says the item's name alone when that leaves more than one |
| `COMMON/game/cooking/Cooking.bin` (738 bytes) | 8-byte name, count (21) at `+0x10`, then from `+0x18` 34-byte records: the recipe's item (`u16`), 16 bytes, a `u16`, the dish's item (`u16`), three pairs of ingredient and count | 21 × 34 + 24 is the file's size. Whether `+0x3e0` holds the dish or its recipe is `[NEEDS VERIFICATION]`; the mod takes either |

The mod says a skill, purify or dish row's details only when the ID read is in its table, so a wrong offset leaves the
position line.

## The cooking count

Its cursor manager is `CursorManager_StateChgOnly`, as the shop quantity box's is, whose presses reach the mod through
its step function and not the cursor hook. So `CookingQuantityListener` hooks `0xe667d0`, the same shape as
`PurchaseCountStep` (`0xe70900`): `rcx` points at the slot holding the choice, `rdx` is the event. It is a whole
`.ecode` function, not a stub into `.text1`.

## Steps

1. Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, 2026-12-16: `decompile`
   `0xd5c6b0`, `0xe42aa0`, `0xf33560`, `0xe12c20`, `0xe41850`, `0xe44580`, `0x50e820`, `0xf2b0b0`, `0xe40b40`,
   `0xe76870`, `0xe75570`, `0xe84210`, `0xe841d0`, `0xf2b5d0`, `0xe84480`, `0x897cb0`, `0x3d4600`, `0x3b0c10`,
   `0xe849b0`, `0xe667d0`, `0xe69960`, `0xe68250`, `0xe6afd0`; `disasm 0xe667d0`; `callers 0xd5c6b0`, `callers 0xe667d0`.
2. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <exe> 0xe667d0 0x70`: the signature's bytes.
3. `tools/Metaphor.CpkExtract` (`extract base.cpk <path>`): the three tables above, `COMMON/init/data/QuestID.bin`, the
   `.cnut` scripts named above and the English message files, whose labels name the features.
4. Search each session folder's message logs for the 14 class names.

**To check live** (dev mode, the settings `skillInheritance`, `shopPurify`, `shopResults` and `cookingQuantity` on): open
each screen, move over every row, and match what is on screen with the words said and the `owner-state` line.
