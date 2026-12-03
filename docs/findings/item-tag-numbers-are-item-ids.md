# An `<ITEM n form>` tag's number is an item ID, named through the item tables by its record's label hash

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline, as
  [`equipment-tables-names-and-stats.md`](equipment-tables-names-and-stats.md) did
- **Sources:** none, see Steps; builds on [`equipment-tables-names-and-stats.md`](equipment-tables-names-and-stats.md)
  and [`placeholder-tags-name-file-positions.md`](placeholder-tags-name-file-positions.md)
- **Functions:** none

For #83 and #108. An `<ITEM n form>` tag's `n` is an item ID: bits 12 to 15 pick the table, the low 12 bits the record.
Categories 0 to 3 are the equipment tables; 4 is `COMMON/battle/table/ItemConsumable.TBL` and 5 is
`COMMON/battle/table/ItemEvent.TBL`. Each record holds the MD5 of its `ItemName_` label in `Item_Message_1.msg`. Forms 0
and 2 show the name; form 1 is an icon with the name written after it.

## Evidence

- **The tables.** Each is a `u16` record count, then the records. `ItemConsumable.TBL` is 26,054 bytes, 501 records of
  `0x34`; `ItemEvent.TBL` is 17,538 bytes, 274 records of `0x40`. The MD5 of an `Item_Message_1.msg` label turns up at
  `+0x14` of consumable records 1 to 500 (500 labels, `ItemName_Consumable_01` in record 1) and at `+0x10` of event
  records 1 to 273 (`ItemName_Valuables_01` in record 1 through `ItemName_FOLLOWER_LastBattle_14` in record 273), and
  at no other offset. Record 0 matches no label in either table. `ItemCostume.TBL` (4,418 bytes, 92 records of 48)
  holds no `Item_Message_1.msg` label; which category it is, if any, is `[NEEDS VERIFICATION]`.
- **Category 4.** A session's `battle-items` capture lists ID `0x4003` as the row the game names `ItemName_Consumable_03`
  ([`equipment-tables-names-and-stats.md`](equipment-tables-names-and-stats.md)), which is consumable record 3.
- **Category 5, by the lines around the tags.** Read through `ItemEvent.TBL`, each name fits its sentence:
  "I handed the flask of `<ITEM 20636 2>` to Edeni." (`0x509C`, record 156: Parchwater); "a concoction known to the
  ancients as the `<ITEM 20637 2>`" (`0x509D`, record 157: Potion of Blight); "weren't you asked to buy a
  `<ITEM 20488 2>`?" for the requester worried about cavities (`0x5008`, record 8: Toothbrush of Hygienia). Read as
  positions in `Item_Message_1.msg`, the same numbers don't fit (the old lead in the placeholder finding).
- **The forms.** Across the 2,673 English message files, 795 `ITEM` tags: form 2 772 times, form 0 22 times, form 1
  once. By the text around it, form 0 also shows the name (`[NEEDS VERIFICATION]` on screen; "I used the `<ITEM 20482 0>`.", "here's one `<ITEM 16638 0>` for you"). The single
  form 1, `<ITEM 16497 1>` in `Skill_Message_1.msg`, is followed by the text "Bewitching Lip Rouge", while record
  `0x71` of the consumables is `ItemName_Consumable_113`, "Sirensong Gloss": that this is the same item, renamed in one
  place, is `[NEEDS VERIFICATION]`. The mod says nothing for form 1, as before.
- **Not items.** By category the tags are 0: 8, 1: 7, 2: 8, 3: 26, 4: 352, 5: 362, and 32 with the numbers 65534 and
  65535 (category 15), which no table holds; they look filled at run time, as the placeholder finding says. That
  categories 0 to 3 name equipment follows the equipment finding's ID layout; no such tag's sentence was checked, so it
  is `[NEEDS VERIFICATION]`.
- **Not heard.** That the game shows these names in play is `[NEEDS VERIFICATION]` by ear, so the mod says them only
  with "more term names" on.

## Steps

`tools/Metaphor.CpkExtract` (this repository's `main`, 2026-12-03) on the build above, as in
[read game data for findings](../contributors/how-to/read-game-data-for-findings.md):

1. `list base.cpk Item` lists the `COMMON/battle/table/Item*.TBL` files; `extract` them and
   `EN/message/system/Item_Message_1.msg`, then every `EN/` `.msg` file the `list` names, to `extracted/`.
2. In PowerShell 7.5: MD5 each `@label` of `Item_Message_1.msg` (UTF-8, as `MessageLibrary.LabelHash` does) and search
   every 16-byte window of each table for those hashes; group the hits by offset within the record (count from the
   table's `u16`, record size = (length − 2) / count).
3. Search every English `.msg` for `<ITEM (\d+) (\d+)>`, group by form and by `n >> 12`, and read each tag's name
   through the tables as in step 2 beside its sentence.
