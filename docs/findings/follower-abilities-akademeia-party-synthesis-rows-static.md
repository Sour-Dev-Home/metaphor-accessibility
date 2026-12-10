# A follower's ability list, the Akademeia menu and battle's Party Synthesis view keep their rows as arrays of IDs

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`screen-class-session-2026-11-17.md`](../raw-sources/screen-class-session-2026-11-17.md),
  [`shop-follower-inventory-2026-11-17.md`](../raw-sources/shop-follower-inventory-2026-11-17.md),
  [`battle-inventory-2026-11-17.md`](../raw-sources/battle-inventory-2026-11-17.md); builds on
  [the rank-up splash note](follower-rank-up-splash-fetches-logged.md) (the ability labels) and
  [the Synthesis list note](battle-synthesis-list-static.md)
- **Functions:**
  - unnamed, at 0xdb1c40 | 0xdb1c40 | .ecode | Menus | known only | `CooperationSkillMenuChoice`'s constructor: its row records at `+0x3f0` and ability-ID array at `+0x458`, follower `+0x4c0` = `0xffff`. | finding
  - CooperationSkillMenuChoice::vf17 | 0xdb7cd0 | .ecode | Menus | known only | Copies the follower to `+0x3e0`, then appends each non-empty ability ID, rank 1 to 8, slot 0 to 2. | finding
  - unnamed, at 0xf28a50 | 0xf28a50 | .ecode | Menus | known only | A follower's ability ID for a rank and slot (0 to 2): a `u16` at `+0xa + slot × 2` of a record, `0xffff` for none. | finding
  - unnamed, at 0xe38340 | 0xe38340 | .ecode | Menus | known only | `AcademiaTopChoice`'s constructor: cursor items at `+0x3e0`, its `StaticArray<academia::TOP_MENU,7>` at `+0x460`. | finding
  - unnamed, at 0xe42aa0 | 0xe42aa0 | .ecode | Menus | known only | Fills the Akademeia menu's values: 0 to 5, 1 to 3 each behind a check, or 0 alone. | finding
  - unnamed, at 0xe42280 | 0xe42280 | .ecode | Menus | known only | Makes one row per value, handing it to the layout as `AcademiaMenuID`. | finding
  - unnamed, at 0xd75590 | 0xd75590 | .ecode | Battle | known only | `BTL_OrderPartyChgSynthesis`'s constructor: its `StaticArray<datSynthesisID,196>` at `+0xa28`, member `+0xd48` = `0xffff`. | finding

For #1917. Three screen classes the [screen census](../contributors/reference/screen-census.md) listed as unhandled,
picked as the three a Chapter 1 player is most likely to open: each was seen in a logged session (the only unhandled
classes besides those already taken), and each sits on a Chapter 1 path. `CooperationSkillMenuChoice`, a follower's
ability list, opens with Y from the Followers list (31 cursor inputs on 2026-11-17), and the chapter gives the first
bonds ([new-player path](../contributors/explanation/new-player-path-chapter-1.md), beats 14 and 20).
`AcademiaTopChoice`, the Akademeia's menu (10 inputs on 2026-11-17, `[NEEDS VERIFICATION]` there as "likely"), leads
to the Archetype Tree, first visited in the chapter (beat 21). `BTL_OrderPartyChgSynthesis`, battle's Order, Party, X
view (5 records on 2026-11-17), lists a member's Synthesis skills, which the chapter's battles with an ally offer (beats
12 and 19). The census's Sessions column counts only the session folders' logs, where none of the three appears.

Each keeps its rows as a `fw::StaticArray` of 32-bit IDs in its own object, so the mod reads the focused row's ID with
`CursorScreens`' generic row read (`ChoiceIdRows`, `src/Metaphor.Core/Menus/`), as the Equipment swap's character IDs
are read; the hook layer is unchanged. Each is spoken behind a testing setting: `followerAbilities`, `akademeiaMenu`
and `battlePartySynthesis`.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Ability IDs, `+0x458`, count `+0x460` | `0xdb1c40` stores `fw::StaticArray<datAbilityID,21>` at `+0x458` (21 at `+0x460`); `vf16` (`0xdb7100`) gives the cursor `+0x460` as its row count | High for the array; the element base inline at `+0x468` is read as on the swap `[NEEDS VERIFICATION]` |
| Row order | `vf17` (`0xdb7cd0`) clears `+0x460`, then for rank 1 to 8 and slot 0 to 2 appends `0xf28a50(follower, rank, slot)` when it isn't `0xffff`, and pushes the same ID to the row records at `+0x3f0` | High that row *n* is the *n*-th filled slot in rank then slot order; that the rank reaches `0xf28a50` in a register the decompiler drops is `[NEEDS VERIFICATION]` |
| Follower, `+0x3e0` | `vf17` copies `+0x4c0` (the constructor's `0xffff`) to `+0x3e0` before the fill, and passes it to `0xf28a50` as a `datFollowerID` | High that it is the follower; that it is numbered as the ability labels' `<follower>` is `[NEEDS VERIFICATION]` |
| Ability names | The labels are `Abilityname_<follower>_<rank>_<n>` (rank-up splash note); the mod names row *k* by the follower's *k*-th label in rank and number order | That the labels are exactly the filled slots is `[NEEDS VERIFICATION]`; no session has fetched a name on this list |
| "Locked" | The follower's rank from the rank array (`IFollowerRanks`); a row whose label rank is above it says "locked" | That the screen's locked icon follows the rank alone is `[NEEDS VERIFICATION]` |
| Akademeia values, `+0x460`, count `+0x468` | `0xe38340` stores `fw::StaticArray<academia::TOP_MENU,7>` at `+0x460`; `0xe42aa0` clears `+0x468` and pushes values 0 to 5 (6 never), 1, 2 and 3 each only when a check passes (`0xf33560`; flags `0x3911` and `0x1113`; `0xf35cc0`), or 0 alone when `0xf32a20` holds; `vf16` (`0xe49320`) gives the cursor `+0x3e8`, the cursor items' count | High for the values; element base `+0x470` `[NEEDS VERIFICATION]` |
| Akademeia names | `0xe42280` hands each value to its row's item selector as `AcademiaMenuID` and fetches no message; the confirm (`0xe3c3e0`) posts the row to the UI flow as `COMMON_VAL` | Which value is which row, and its name, are `[NEEDS VERIFICATION]`: the menu says "Akademeia" and positions, and dev mode logs the values |
| Synthesis IDs, `+0xa28`, count `+0xa30` | `0xd75590` stores `fw::StaticArray<datSynthesisID,196>` at `+0xa28`; `vf16` (`0xd8fd60`) gives the cursor `+0xa30` as its row count; `vf14` (`0xd92390`) builds the rows from the member at `+0xd48` | High for the array and member; element base `+0xa38` `[NEEDS VERIFICATION]` |
| Synthesis names | Its layout is `CommandBattlePartySynthesisiLayout`, not the Synthesis list's; that it fetches each row's skill name with flags 9 as the list does is `[NEEDS VERIFICATION]` | The mod names its rows as `BattleListFocus` names the Synthesis list's |

`CooperationDetailChoice`, the follower card's event check, was looked at and set aside: its `vf16` (`0xdb6e80`) gives
the cursor no rows, and the 2026-11-17 session logged no cursor input on it.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21d7cf0`, `vtable 0x21d70e0`, `vtable 0x21f2e18`, `vtable 0x21d0a70`; `global` on each for the
   constructors (`0xdb1c40`, `0xdb19d0`, `0xe38340`, `0xd75590`).
2. `decompile` `0xdb1c40`, `0xdb3ae0`, `0xdb7100`, `0xdb7cd0`, `0xf28a50`.
3. `decompile` `0xdb19d0`, `0xdb6e80`, `0xdb7750`.
4. `decompile` `0xe38340`, `0xe391e0`, `0xe4a590`, `0xe42aa0`, `0xe42280`, `0xe49320`, `0xe4b970`; `disasm 0xe4d690`
   (the confirm lambda's vtable, `0x21f7490`); `vtable 0x21f7490`; `decompile` `0xe474f0`, `0xe3c3e0`.
5. `decompile` `0xd75590`, `0xd92390`, `0xd8fd60`.

**To check live** (dev mode, the three settings on): open the Followers list, press Y on a follower with abilities,
move over each row and note the name, rank and lock said against the screen; at the Akademeia, move over each row and
note each `owner-state` line's values against the row shown; in a battle with an ally, Order, Party, X on a member with
Synthesis skills, and note each name said against the screen.
