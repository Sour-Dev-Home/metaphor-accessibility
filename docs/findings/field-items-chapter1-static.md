# Chapter 1's pickups are gather points whose table row gives the item and the taken bit; its ten fields lay out no chest

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tools (`tools/Metaphor.CpkExtract`,
  `tools/Metaphor.FieldGeometry`), output kept in git-ignored `extracted/` and `out/`; the live check is our own
  Reloaded-II mod's message log
- **Sources:** none, see Steps; builds on [`field-geometry-chapter1-static.md`](field-geometry-chapter1-static.md),
  [`field-gather-points-and-taken-state-static.md`](field-gather-points-and-taken-state-static.md),
  [`field-chest-opened-bit-static.md`](field-chest-opened-bit-static.md),
  [`item-tag-numbers-are-item-ids.md`](item-tag-numbers-are-item-ids.md),
  [`field-examine-points-name-things-to-examine.md`](field-examine-points-name-things-to-examine.md) and
  [`field-prompt-volumes-are-kind-2-rows.md`](field-prompt-volumes-are-kind-2-rows.md)
- **Functions:** none

For #1619 item 2. A field's pickups are the records of `layout/pos/f_<a>_<b>.gps` (`GPS`, the shared 0xa0-byte layout
record), and each has a row in the one gather table, `layout/gather/f_0000_000.gpstbl`, that names its field and record
id. **The row's index is the taken bit the mod already logs, and the row holds the item id and count**, so a pickup's
item is known before it is taken. `tools/Metaphor.FieldGeometry --interactables` writes
[`data/fields/chapter1-interactables.json`](../../data/fields/chapter1-interactables.json): pickups, chests, objects,
gimmicks and labelled volumes for the ten fields of the geometry data, as ids, positions, kinds, flags and label hashes.

## Evidence

### 1. The gather table

`GPSTBL`, count at `+0x8` (1001), rows of 0x2c bytes from `+0x10`:

| Offset | What | Example (row 4) |
|---|---|---|
| `+0x1` | 0 in every chapter 1 pickup, 1 in every chapter 1 access point (a row with a prompt label); across the table 20 labelled rows hold 0 and 7 unlabelled ones 1, so its meaning is `[NEEDS VERIFICATION]` | 0 |
| `+0x4`, `+0x6` | the field's two numbers (`u16`) | 150, 2 (`f_0150_002`) |
| `+0x8` | the `.gps` record's id (`+0x0` of the record), not its order: `f_0001_002`'s only record has id 1 | 1 |
| `+0xa` | item id (`0xffff` none), as [`item-tag-numbers-are-item-ids.md`](item-tag-numbers-are-item-ids.md) reads it | `0x4001` |
| `+0x10` | count `[NEEDS VERIFICATION]` (the session's line doesn't say a number) | 3 |
| `+0x16`, `+0x18` | two flags, `0xffff` for none; what they gate is `[NEEDS VERIFICATION]` | none |
| `+0x1c` | MD5 of an `AccessPointName.msg` label, the empty string's when none | none |

Rows naming field `f_0000_000` are unused. `+0x0` is 1 and `+0xc` -1 in every row read; `+0x2` is `0xff` for chapter 1's pickups
and 3 for its access points, but other rows mix both with `+0x1` (`[NEEDS VERIFICATION]`).

### 2. What the ten fields hold

| Field | Map | Pickups | Access points | Chests | Objects | Gimmicks | Examine points |
|---|---|---|---|---|---|---|---|
| `f_0150_001` Sandstorm Barrens | 137 | 0 | 0 | 0 | 0 | 0 | 0 |
| `f_0150_004` Main Road | 151 | 2 | 0 | 0 | 0 | 1 | 0 |
| `f_0195_001` Tradia Desert Entrance | 389 | 0 | 0 | 0 | 0 | 0 | 0 |
| `f_0150_002` Royal Army Camp (the fort) | 138 | 8 | 0 | 0 | 144 | 1 | 6 |
| `f_0150_005` Watchtower Roof | 150 | 0 | 0 | 0 | 0 | 0 | 0 |
| `f_0001_001` Sunlumeo Street | 1 | 0 | 0 | 0 | 0 | 0 | 36 |
| `f_0001_002` Sunshade Row | 2 | 0 | 1 | 0 | 0 | 0 | 12 |
| `f_0001_003` Regalith Grand Cathedral | 3 | 0 | 1 | 0 | 0 | 0 | 10 |
| `f_0011_007` | 26 | 0 | 1 | 0 | 0 | 0 | 5 |
| `f_0016_001` Novelist's Study | 58 | 0 | 22 | 0 | 0 | 0 | 29 |

- **Pickups.** The fort's eight (bits 3 to 10) give Revival Medicine, Medicinal Herb (count field 3), Broken Igniter,
  Medicine, Magla Pill, Medicine, Old Coin and Medicine; the Main Road's two (bits 294, 295) a Medicinal Herb each. The
  names come from each id's record in `ItemConsumable.TBL`, whose label hash names an `Item_Message_1.msg` label
  (`ItemName_Consumable_01` "Medicinal Herb", `ItemName_CASH_02` "Old Coin"); the JSON keeps only the hash.
- **Access points.** Three `gather_GoldBug_*` rows (bits 306, 307, 329) give item `0x50af` (`ItemName_Insects_01`,
  "Gold Beetle") under the label `AccessPointName_Access_GoldBug_00`. `f_0016_001`'s 22 (bits 346 to 367, the run
  the [gather note](field-gather-points-and-taken-state-static.md) saw on "one map") give no item; their labels are
  `AccessPointName_Access_Akademeia_Bookshelf_*` books, with flags such as `0x1cba` and `0x1ca5`.
- **Chests.** None. The fort, the Main Road and the desert have no `tbox/*.tbx`; the royal capital's three are 16-byte
  headers with no record (`TBX`); and neither the chest table (`tbox/f_0000_000.tbxtbl`) nor the gimmick table
  (`gimmick/f_0000_000.gmctbl`) holds the two numbers of any of the ten fields as a `u16` pair anywhere. So #1602's chest
  probe has nothing to join in these fields; the chest note's `chest-28` is a later map.
- **Objects.** The fort's `obj/f_0150_002.obj` has 144 `obj_*` records, each with `u32 +0x78` = 14. The object table
  (`obj/f_0000_000.objtbl`, rows naming items to drop) has no row for any of the ten fields, so they give nothing
  `[NEEDS VERIFICATION]`; what they are (crates, barrels) is `[NEEDS VERIFICATION]`. The mod's `object-N` is the record's
  index plus 204 for all 39 it sounded in the fort; why 204 is `[NEEDS VERIFICATION]`.
- **Gimmicks.** One record each: `snd` in the fort and `COL` on the Main Road, with no gimmick-table row; they look like
  a sound source and a collider, not things to use `[NEEDS VERIFICATION]`.
- **Examine points** are the `.hittbl` rows of kind 2 whose label is an `AccessPointName.msg` one, as the
  [prompt-volumes note](field-prompt-volumes-are-kind-2-rows.md) reads them; the JSON lists every labelled volume with
  `point` (an `AccessPointName` label) and `kind`, 122 in all.

### 3. Against the 2026-12-04c run2 trail

`--trail` on that session's message log (not committed): **11 of 11 pickups the mod read are in the data at the same
bit and place** (the fort's 8, the Main Road's 2, the Gold Beetle in `f_0011_007`), and **58 of 58 sonar and mark
sightings stand within 5 units of an entry** (39 objects, 14 examine points, 5 pickups; a sonar line and a mark within 5 units count once). The 4 pickups taken (bits 294,
4, 10, 9) each come within 0.2 s of a "Got" line naming the item the data gives (Medicinal Herb, Medicinal Herb,
Medicine, Old Coin). The session never entered `f_0001_002` or `f_0016_001`.

What the mod misses is identity, not place:

- Every pickup is said and sounded as "Item" (`FieldKind.Pickup` to `NearbyKind.Item`; sonar `id=?`). The data names
  the 10 pickups' items (and a count field, unverified), and the 25 access points, which the mod also says as "Item", are Gold Beetles and
  bookshelves.
- The fort's 144 objects are "Something to examine" (`FieldKind.Examinable`) with no kind or name, though no table
  gives them an item.
- Pickups beyond the Nearby list's radius are not read (`FieldReads` skips them), so nothing says the field still has
  one; the data has every pickup and its bit at load.

## How the item ping (#1584) and Nearby could use it

1. Load the gather table once and each field's `.gps` on entry, as `ExaminePointSource` loads `.hittbl`.
2. Key a pickup unit by the bit it already logs: its row gives the item id, `ItemTables.LabelHashOf` its name, and
   the count field, so Nearby and the "in reach" callout can say "Medicinal Herb" instead of "Item"; an access point says
   its label's words ("Gold Beetle", a book's title).
3. Let the pickup ping and a "pickups left" count cover the whole field: every `.gps` record whose bit reads clear,
   not only units within the list's radius.

The next step is that runtime source in `Metaphor.Features.Field`, with the item name, then a by-ear check in the fort.

## Steps

.NET SDK 9.0.319, Python 3.12.10, 2026-12-05. `METAPHOR_GAME_EXE` points at the game's exe, its SHA-256 matching the
header.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk f_0150_002` (and the other nine),
   then `extract` the `tbox`, `gimmick`, `obj`, `pos` (`.gps`, `.pos`), `collision` and `npc` layouts, the four
   `f_0000_000` tables, `EN/message/AccessPointName.msg`, `EN/message/system/Item_Message_1.msg`,
   `ItemConsumable.TBL` and `ItemEvent.TBL` into `extracted/items`.
2. Throwaway Python in the git-ignored `out/` dumped the gather table's rows, searched the chest, gimmick and object
   tables for each field's `u16` pair, and resolved label hashes against the two message files (MD5 of the label).
3. `dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk f_0150_001 f_0150_004 f_0195_001
   f_0150_002 f_0150_005 f_0001_001 f_0001_002 f_0001_003 f_0011_007 f_0016_001 --out out/items/geo.json
   --interactables data/fields/chapter1-interactables.json --trail <MetaphorSessions>/2026-12-04c/run2/message-log.txt`;
   the geometry it writes is byte-identical to `data/fields/chapter1-geometry.json`.
4. The "Got" lines' times are from that session's `transcript.txt`, matched to the first `taken=1` line of each bit.
