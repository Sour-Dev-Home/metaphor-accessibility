# The likely prompt bar, `GuideLayout`, is filled in `.ecode` from 24-byte entries: two action IDs and a text pair

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`pad-icon-glyph-tables-static.md`](pad-icon-glyph-tables-static.md),
  [`field-interaction-prompt-static.md`](field-interaction-prompt-static.md),
  [`unseen-desire-0.1.8-2026-11-25.md`](../raw-sources/unseen-desire-0.1.8-2026-11-25.md)
- **Functions:**
  - GuideLayout vtable | 0x21bc230 | .udata | Menus | known only | The likely prompt bar's layout (RTTI `.?AVGuideLayout@ui@app@@`). | finding
  - unnamed, at 0xd15550 | 0xd15550 | .ecode | Menus | known only | Takes a list of 24-byte prompt entries, keeps a copy and fills each active slot from one. | finding
  - unnamed, at 0xd1bf20 | 0xd1bf20 | .ecode | Menus | known only | Fills one prompt slot: up to two glyphs from action IDs, a text from an ID pair; keeps all four at slot `+0x28`..`+0x34`. | finding
  - ActionButtonGlyph | 0xa7d710 | .ecode | Messages and Text | known only | Texture of the glyph for an input action. | docs/findings/pad-icon-glyph-tables-static.md
  - UUIC_Common_Guide vtable | 0x2253168 | .udata | Menus | known only | A UI component holding `GUIDE_ID` and `LayoutGuideData` arrays; most of its work is in `.text1`. | finding
  - InputGuide vtable | 0x181bef8 | .udata | Menus | known only | A singleton of two 163-entry tables of guide data and a 27-entry `Still2PadID` table. | finding

For #1029, the game-prompts half. The bar of button prompts is most likely `GuideLayout` (`0x21bc230`), by its name
and by what fills it; that it is the bar on screen is `[NEEDS VERIFICATION]`. Its slots are filled from a list of
24-byte entries by `0xd15550`, which calls `0xd1bf20` per slot. An entry carries two action IDs (`+0xc`, `+0x10`; 99 means none), turned into glyphs by `ActionButtonGlyph`
(`0xa7d710`), and a pair of ints (`+0x4`, `+0x8`) that name its text. Both functions are readable `.ecode`, so a read
hook on `0xd15550` would give the prompts in slot order, and the slots keep the four values after. Which screens use this
bar, and what the text pair means, is `[NEEDS VERIFICATION]`. Many screens draw their own glyphs outside the bar.

## Evidence

Names are RTTI names (vtables, member types) or `unnamed`. Array sizes are the demangled template arguments the Ghidra
project prints (`StaticArray<…, 9>`), or the RTTI encoding read the same way (`$08` is 9, `$0FE@` is 84).

### The slot setter, `0xd1bf20`

`0xd1bf20(slot, entry)`:

| Entry field | Use |
|---|---|
| `+0x4`, `+0x8` | two `int`s copied as a pair (`0xa679e0`) and turned into the slot's text through a `.text1` stub (`0xabd3380`); what they are (message file and entry?) is `[NEEDS VERIFICATION]` |
| `+0xc`, `+0x10` | action IDs; unless 99, each goes to `ActionButtonGlyph` and fills one of the slot's two `TEXTURE_PARTS_ID` glyphs; unused glyphs are hidden |
| `+0x15` | a byte passed to the slot's part at `+0x150` (slot 17, `+0x88`): likely shown or greyed `[NEEDS VERIFICATION]` |

It then stores `+0xc`, `+0x10`, `+0x4`, `+0x8` at slot `+0x28`, `+0x2c`, `+0x30`, `+0x34`. `ActionButtonGlyph`'s second
argument is whether slot `+0x768` is 0. How an action ID maps to the player's binding is in
[`pad-icon-glyph-tables-static.md`](pad-icon-glyph-tables-static.md) (`GetActionBinding`, `0x7ade80`).

### The list setter, `0xd15550`

`0xd15550(layout, list, flag)` stores `0x7adec0()`'s result at `+0x46b0`, copies the list (24-byte stride) into a
vector at `+0x4698`. When `flag` is non-zero it walks 9 fixed slots (stride `0x790`) and calls `0xd1aea0`, `0xd1bf20`
and a `.text1` stub (`0xdb964d0`) on each with its entry; when `flag` is 0 it walks the active count at `+0x45b0`
calling only `0xa6ffd0`. A read hook on the slot fill must therefore see `flag != 0`. The rest goes through a `.text1`
stub (`0xdb9cb70`).

`callers 0xd1bf20` lists `0xd15550`, `0xd15720` (twice), `0xd15a90`, `0xd15c60`, `0xd15e30`, `0xd186b0`, `0xd18760`,
`0xd1a610` and `GuideLayout::vf1` (`0xd1c9e0`). Which of them run on which screen, and whether `layout` is the
`GuideLayout` itself, is `[NEEDS VERIFICATION]`.

### The other guide classes

- **`UUIC_Common_Guide`** (`0x2253168`): the function that writes its vtable (`0xf61690`) resets an
  `ArrayBase<LayoutGuideData>` at `+0x28` and one at `+0x270`, and an `ArrayBase<GUIDE_ID>` at `+0x110`. RTTI has
  `StaticArray<LayoutGuideData,9>` and `StaticArray<GUIDE_ID,84>`; nine matches RTTI's
  `StaticLayoutArray<guide::Single,9>`, which `GuideLayout` likely holds `[NEEDS VERIFICATION]`. Its set-up
  (`vf5`, `0xf628c0`) and update (`vf13`, `0xf64ca0`) mostly call `.text1` stubs. That it feeds `GuideLayout` is
  `[NEEDS VERIFICATION]`.
- **`InputGuide`** (`0x181bef8`): `0x7b0150` resets 163 `DynamicArray<InputActionGuidData>` at `+0x8`, 163
  `DynamicArray<GuideData>` at `+0x1ea8` and a 27-entry `Still2PadID` table at `+0x3d48`. What indexes the 163 tables
  is `[NEEDS VERIFICATION]`.
- **Field action prompts** use `UUIC_Field_ActionGuide` (`0x2258aa0`) and `ActionGuideLayout` (`0x21bc3d0`), covered in
  [`field-interaction-prompt-static.md`](field-interaction-prompt-static.md). `ActionGuideLayout::vf1` (`0xd1c980`)
  passes its action at `+0xb80` to `ActionButtonGlyph`.
- **Glyphs outside the bar.** `ActionButtonGlyph` has 66 call sites (`callers 0xa7d710`), among them the battle
  command panel's commands, the tab buttons (`L1Button2`, `R1Button2`, `L2Button`, `R2Button`, `LTabButton`,
  `RTabButton`), `camp::menu::Main`, `CampStatusLayout::vf1`, `MoviePauseLayout::vf1` and the key configuration tabs.
  Those screens' prompts aren't in the bar's list, so the key for #1029 needs a per-screen read for them, or says only
  the bar's.

## In-game checks

1. A read hook on `0xd15550` (log each entry's five fields and the `layout` pointer's vtable) while opening the main
   menu, Skill, Item, Party, Calendar and a battle: which screens fill this bar, in what order, with which action IDs?
2. Compare the logged `+0x4`/`+0x8` pairs with the prompt text on screen to pin how they name a message.
3. Change a binding and repeat 1: the action IDs should stay, the glyphs change.

## Steps

1. Game exe SHA-256 checked against the build above (PowerShell `Get-FileHash`); the shared Ghidra project used is
   the only one in `out/ghidra/`, the folder named after that hash.
2. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`, JDK 25.0.5): `vtable` of `0x181bef8`, `0x2253168`,
   `0x21bc230`, `0x21bbec0`, `0x2192220`, `0x2258aa0`, `0x21bc3d0`, `0x2254b18`, `0x2251170`, `0x1800dd0`; `global`
   of `0x181bef8` and `0x2253168`; `decompile` of `0x7b0150`, `0xf61690`, `0xf628c0`, `0xf64ca0`, `0xd184c0`,
   `0xd1c9e0`, `0xd1c980`, `0xd1bf20`, `0xd15550`, `0xa679e0`; `callers` of `0xd1bf20`, `0xa7d710` and `0xa7cd40`.
3. The RTTI names of the arrays (`StaticArray<GUIDE_ID,84>`, `StaticArray<LayoutGuideData,9>`) listed with a Python 3
   standard-library script over the exe file's `.?AV` type descriptors.
