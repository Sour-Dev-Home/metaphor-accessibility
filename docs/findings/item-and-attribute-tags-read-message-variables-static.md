# An `<ITEM>` or `<ATTRIBUTE>` tag numbered 65535 or 65534 shows message variable slot 0 or 1

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline; and opening the shipped executable in a
  disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-banner-name-variable-static.md`](battle-banner-name-variable-static.md),
  [`item-tag-numbers-are-item-ids.md`](item-tag-numbers-are-item-ids.md),
  [`enemy-tables-affinities-exp-drops.md`](enemy-tables-affinities-exp-drops.md) and
  [`class-name-and-battle-item-tab-serials.md`](class-name-and-battle-item-tab-serials.md)
- **Functions:**
  - app::fcl::fclCookingMenu::vf8 | 0x513ca0 | .ecode | Menus | known only | After cooking, puts an int in message variable slot 0. | finding
  - BattleMessageShow | 0xf187d0 | .ecode | Battle | hooked | For `System_ATTRIBUTE_01`, puts an int in slot 0 and a serial in slot 1. | docs/findings/battle-move-banner-text-reference-static.md; src/Metaphor.Hooks/BattleHooks.cs; finding

For #108. In the English message files the `ATTRIBUTE` tag only ever has the number 65534 or 65535, and 32 `ITEM` tags
have one of them. Each code path found that shows such a line first writes message variable slot 0 for 65535 and slot 1
for 65534, so the number names a slot, counted down from 65535. An int in the slot is an item ID for `ITEM`, and for
`ATTRIBUTE` is taken to be the attribute's position in `message/system/Attribute_Message.msg`
`[NEEDS VERIFICATION]`. The tag's reader itself wasn't found, so the slot rule is read off the writers.

## Evidence

- **The tags.** Across the 2,673 English `.msg` files: `<ATTRIBUTE 65534 2>` twice (`jyokyo_helpText_WEAK_ZOKUSEI`
  "Now weak to …!", `jyokyo_helpText_RESET_ZOKUSEI` "Resistance to … returned to normal!"), `<ATTRIBUTE 65535 1>` once
  (`System_ATTRIBUTE_01`, followed by `<ITEM 65534 0>`). `ITEM` 65535: 27 with form 2, 2 with form 0; 65534: 2 with form
  2, 1 with form 0. They are the battle banners `jyokyo_helpText_GET_ITEM` (65535) and `jyokyo_helpText_STEAL_ITEM`
  (65534), both "Obtained …!", the cooking lines `d08_016_*` ("It's …. That aroma really whets the appetite."), a
  follower line, a shop greeting and two Akademeia lines.
- **Cooking writes slot 0.** `fclCookingMenu::vf8` (`0x513ca0`) gets the array through the variable buffer's accessor
  `0x9e9740`, sets element 0's tag byte (`+0x20`) to 1 and its `+0` to an int from `0x38da50`, just before the lines
  say `<ITEM 65535 2>`. That the int is the dish's item ID is `[NEEDS VERIFICATION]`.
- **Battle banners.** The banner queue `0x326e70` puts the unit's name in slot 0, or with entry flag `2` the entry's int
  instead, and with flag `1` or `0x20` the entry's int as a tag-1 int in slot 1 (the name variable finding has the
  layout). So `GET_ITEM`'s 65535 fits a flag-2 int in slot 0, and `STEAL_ITEM`'s and
  `WEAK_ZOKUSEI`'s 65534 an int in slot 1. Which entries carry which flags wasn't traced `[NEEDS VERIFICATION]`.
- **`System_ATTRIBUTE_01`.** `BattleMessageShow` (`0xf187d0`), for a kind 0 id 0 banner with its flag byte set, finds
  the label `System_ATTRIBUTE_01`, puts an int from `0x3bcac0` in slot 0 (tag 1) and a serial from `0xa8cbd70` in slot 1
  (`0xa02550`, tag 2), matching `<ATTRIBUTE 65535 1><ITEM 65534 0>`. So an `ITEM` slot may also hold a serial; the mod
  reads only tag-1 ints. That form 1 of `ATTRIBUTE` is an icon follows the `SKILL` and `ITEM` form 1 (the placeholder
  finding) and its place before the item's name `[NEEDS VERIFICATION]`.
- **Attribute numbers.** `Attribute_Message.msg` holds 22 messages, `AttributeName_01` to `_22`: Slash, Pierce,
  Strike, Fire, Ice, Electric, Wind, Light, Dark, Almighty, then nine ailments from Poison, then Heal, Support,
  Special. The first 19 are the order of an `EnemyAffinity.TBL` row (the enemy-tables finding). The game compiled it
  with 22 messages in play (the serials finding's counts). That an attribute value is an index in that order is
  `[NEEDS VERIFICATION]`.
- **Not found.** The code that reads a tag's number and picks the slot wasn't found: no caller of `0x9e9740` reads a
  slot by `0xffff − n`, so it is likely in the protected text resolve, as the situation-banner note found for `<V n>`.
- **Timing.** Cooking and `BattleMessageShow` write the slot before the line is shown; the other banners' writes go
  through the queue just before `BattleMessageShow`. That the slot still holds the value when the mod cleans a dialogue
  line (`MsgWindowShowLine`), rather than an earlier line's, is `[NEEDS VERIFICATION]` by ear.

## Steps

1. `tools/Metaphor.CpkExtract` (this repository's `main` at `d0a5cea8`, 2026-12-09) on the build above, as in
   [read game data for findings](../contributors/how-to/read-game-data-for-findings.md): `list base.cpk EN/`, then
   `extract` every `.msg` path to `extracted/`.
2. `grep -o '<ATTRIBUTE[^>]*>'` and `'<ITEM 6553[45][^>]*>'` over them, counting and reading each label's line.
3. `scripts/dev/ghidra.ps1` (Ghidra 12.2) on the build's project: `callers 0x9e9740`, then `decompile` `0x513ca0`,
   `0x326e70` and `0xf187d0`, reading each slot write. The cooking function's section is the analysed code the project
   covers, which lies between the `.ecode` functions `0x50c6f0` and `0x51fab0` named in other findings.

## Later reading (2026-12-15)

The reader is found: `0xa00c70` turns 65535 and down into slots 0 and up, and empties the slot as it reads it
([`value-and-class-tags-read-message-variables.md`](value-and-class-tags-read-message-variables.md)).
