# Each menu screen's class returns its guide set, so the guide tables say which buttons the screen takes

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`), output kept in
  git-ignored `extracted/`
- **Sources:** [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md),
  [`prompt-bar-sets-from-guide-tables.md`](prompt-bar-sets-from-guide-tables.md),
  [`shop-row-price-and-owned-static.md`](shop-row-price-and-owned-static.md)
- **Functions:**
  - unnamed, at 0xe95980 | 0xe95980 | .ecode | Menus | known only | Binds a screen's handler to the pads of one row of a guide set: (handlers, set, guide ID, handler). | finding
  - unnamed, at 0x7b10a0 | 0x7b10a0 | .ecode | Menus | known only | Gives the pad IDs of a guide set's row by its guide ID, from `InputGuide`'s tables. | finding
  - StatusCharaSelChoice::vf9 | 0xe295e0 | .ecode | Menus | known only | The second vtable's slot 9: returns Party's guide set, 12. | finding
  - ItemShopChoice::vf9 | 0xe7ba30 | .ecode | Menus | known only | The second vtable's slot 9: returns the shop list's guide set, 102 to sell, 103 to buy, 107 otherwise. | finding

For #1761: which menu screens use the pad's X, the repeat binding's default button. Every choice class has a second
vtable whose slot 9 (`+0x48`) returns the screen's guide set, and its handlers are bound to rows of that set. So a set no
longer has to be guessed from its prompts, as
[`prompt-bar-sets-from-guide-tables.md`](prompt-bar-sets-from-guide-tables.md) did.

## Evidence

**The getter.** `StatusCharaSelChoice::vf17` (`0xe29be0`) calls the second vtable's slot 9 and passes the result as the
second argument of `0xe95980`, with 6, 10, 9 and 0 as the third. `0xe95980` passes both to `0x7b10a0`, whose own error
text names them `guidesettype` and `guideid`. Party's getter returns 12, and set 12's rows 6, 10, 9 and 0 are Change
Party, Formation, Tactics and Details: the actions the Party screen has. Two sessions' logs (2026-11-29 and 2026-11-30b,
local) each hold one X press on `StatusCharaSelChoice` handed to the game, followed by the Tactics list's cursor.

**The sets.** X is pad mask `0x8000`, input actions 16, 17, 45, 56 and 78 (the pad-mask source).

| Screen (class) | Getter | Set | X row |
|---|---|---|---|
| Item, a target (`ItemCharaSelChoice`) | `0xe1bb50` | 7 | none |
| Item, an archetype (`ItemMenuClassSelectChoice`) | `0xde2ea0` | 33 | none |
| Equipment, members (`EquipCharaSelChoice`) | `0xe17fb0` | 8 | Change Party (action 16) |
| Equipment, slots (`EquipPartsChoice`) | `0xdcdec0` | 9 | Strongest (16) |
| Equipment, items (`EquipMenuItemList`) | `0xdcdeb0` | 10 | none |
| Equipment, archetypes (`EquipMenuClassChange`) | `0xdcde90` | 11 | none |
| Equipment, swap (`EquipSwapCharaSelChoice`) | `0xe17fc0` | 108 | none |
| Party (`StatusCharaSelChoice`) | `0xe295e0` | 12 | Tactics (17) |
| Status (`StatusMenuChoice`) | `0xdf9aa0` | 13 | Royal Virtues (56) |
| Tactics (`TacticalChangeChoice`) | `0xdf9ac0` | 32 | none |
| Calendar (`CalendarChoice`) | `0xda19f0` | 25 | none |
| Shop, top menu (`ItemShopMenuChoice`) | `0xe7ba70` | 101 | none |
| Shop, list (`ItemShopChoice`) | `0xe7ba30` | 102 selling; 103 or 107 otherwise | Select (16) in 102 only |
| Shop, quantity (`PurchaseNumSelectChoice`) | `0xe7ba80` | 106 | none |
| Shop, confirm (`ItemShopConfirmChoice`) | `0xe7ba50` | 119 | none |
| Shop, Appraise (`ItemShopAppraisalChoice`) | `0xe7ba20` | 105 | none |
| Shop, who wears it (`ShopCharaSelChoice`) | `0xe1edf0` | 108 | none |
| Skill, members and skills (`SkillCharaSelChoice`, `SkillSelectChoice`) | `0xe24720`, `0xdf3cd0` | 3, 4 | none |
| Main menu (`RootMenuChoice`) | `0xdf0c20` | 2 | none |
| Quest list and an opened quest (`CampQuestChoice`, `CampQuestDetailChoice`) | `0xdeb140`, `0xdeb160` | 1 or 18, 19 | none; Jump to Map (16) |

Every row of the sets with an X row, by its label and input action (two actions for a pair of buttons, as in
8 and 9):

| Set | Rows |
|---|---|
| 8 | Confirm (4), Back (5), no label (94), Archetype Details (11), Change Party (16), Formation (8, 9) |
| 9 | Confirm (4), Back (5), no label (94), no label (8, 9), Strongest (16), Archetype Details (11) |
| 12 | Details (11), Back (5), no label (94), Change Party (4), Formation (8, 9), Tactics (17) |
| 13 | Archetype Details (11), Back (5), Switch Character (8, 9), Allocate Stats (4), Royal Virtues (56) |
| 19 | Back (5), Jump to Map (16), To Prep Screen (4), To Strategy Room (4), Travellers' Voices (57) |
| 102 | Confirm (4), Back (5), Cancel (5), no label (94), Switch Tabs (8, 9), Select (16), Available Archetypes (40), Party Display (40) |

None holds 48 or 82, the two actions whose default key is R (the default-keys source). Action 94 is in neither
default-binding source, so its button is unknown.

The shop list's getter tests its `+0x64b8`, the buy-or-sell mode (1 is sell, from the second base:
[`money-follower-rank-and-shop-static.md`](money-follower-rank-and-shop-static.md)), and `ItemShopChoice::vf17`
(`0xe7e3f0`) binds guide ID 4, set 102's Select.

**Not settled.**

- `ItemMenuChoice`'s getter (`0xde2e80`) jumps into `.text1`, not followed. Set 6 fits the Item list by its prompts
  (Cycle Item Type, Available Archetypes, Party Display) and has no X row `[NEEDS VERIFICATION]`.
- The save and load lists' cursors come with no class
  ([`save-load-slot-screens.md`](save-load-slot-screens.md)), so their set is unknown. No X row's label in any set is
  about saves `[NEEDS VERIFICATION]` by ear.
- The travel map is no choice class. Set 96 fits it by its prompts (Zoom, Rapid Movement, Location) and has no X row
  `[NEEDS VERIFICATION]`.
- That a screen hears no button outside its set is `[NEEDS VERIFICATION]`: other code could read the pad itself.

On the keyboard the repeat's R is the default key of actions 48 (Lock On) and 82 (battle's Item) only (the default-keys
source), so it is in none of these sets.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` with
   `COMMON/init/data/guide_out.bin`, `guide_out_input_action.bin` and `EN/message/system/System_Message.msg`, `--out
   extracted/guide`; a Python 3 standard-library script (not committed) walked them as in the prompt-bar finding and
   printed each set with its guide IDs, labels and actions.
2. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`): `callers 0xe95980`; `decompile` of `0xe95980`, `0x7b10a0`,
   `0xe29be0`, `0xe18d50`, `0xdcf640`, `0xdfa1e0` and `0xe7e3f0`; `vtable` of each class above, then `disasm` of slot 9 of
   its second vtable.
3. Every local message log from 2026-11-29 to 2026-12-15: each `input pad0` record with X newly held and handed to the
   game, the last cursor's screen before it, and the cursor records in the next 500 ms. No X press followed a cursor of
   a screen marked "none" above, the main menu aside (its presses may have come after it closed), so those rows rest on
   the tables alone.
