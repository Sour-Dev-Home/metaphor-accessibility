# The Equipment swap's rows are character IDs in a 19-entry array on its choice

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`camp-skill-party-status-tactics-screens-static.md`](camp-skill-party-status-tactics-screens-static.md)
  and [`battle-party-swap-and-formation-static.md`](battle-party-swap-and-formation-static.md)
- **Functions:**
  - EquipSwapCharaSelChoice vtable | 0x21ec500 | .udata | Menus | known only | The swap's choice ("Change whose equipment?"); layout `CampEquipItemSwapCharacterSelectLayout`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xe14cd0 | 0xe14cd0 | .ecode | Menus | known only | The swap choice's constructor: stores `fw::StaticArray<datCharacterID,19>` at `+0x498`. | finding; [NEEDS VERIFICATION] section
  - EquipSwapCharaSelChoice::vf14 | 0xe188d0 | .ecode | Menus | known only | Fills the swap's rows from the array at `+0x498`. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xe847a0 | 0xe847a0 | .ecode | Menus | known only | Appends to an array each of the 19 character IDs that passes three checks. | finding; [NEEDS VERIFICATION] section

For #1105. The swap fetches no member name by serial (2026-11-22 and 2026-11-29 sessions), but its choice keeps the
rows as character IDs: a `fw::StaticArray<datCharacterID,19>` at `+0x498`, count at `+0x4a0`, IDs from `+0x4a8`
`[NEEDS VERIFICATION]` (the start), row `n` at `+0x4a8 + 4n`.

## Evidence

- **The array.** The constructor (`0xe14cd0`) stores the `fw::StaticArray<datCharacterID,19>` vtable at `+0x498` and
  19 at `+0x4a0`; the destructor (`EquipSwapCharaSelChoice::vf2`, `0xe15d40`) resets `+0x498` to
  `fw::ArrayBase<datCharacterID>`. The next field, a `StaticArray<CursorItemInfo,19>`, starts at `+0x4f8`.
- **Count and elements.** `0xe847a0` clears the array's `+0x8` to 0, then for each of the 19 character IDs that passes
  three checks increments `+0x8` and writes the 4-byte ID at the new last element, through the array's getter (vtable
  `+0x10`). `vf14` (`0xe188d0`) calls it on `+0x498` and walks `+0x4a0` elements of 4 bytes each, and binds the
  layout's `CharaID` parameter per row. The logged swap had `count=1` (2026-11-29, 6202689 ms), within 19.
- **Where the IDs start.** For the same template, `fw::StaticArray<wchar_t,10>`'s getter returns `this+0x10`
  ([name-entry note](name-entry-static.md)); `+0x498 + 0x10 = +0x4a8`, and 19 IDs end at `+0x4f4`, inside the
  `+0x4f8` bound. The `datCharacterID,19` getter wasn't listed by the `vtable` query, so the start is
  `[NEEDS VERIFICATION]`.
- **IDs to names.** Character IDs are 1 to 19 with the protagonist 1, the unit table's numbering
  ([menu-values note](menu-values-party-unit-static.md)); the mod already names a unit's character through
  `GameNames.Character` (`MemberRanks`). That the swap's IDs use the same numbering is `[NEEDS VERIFICATION]`.

A Debug build logs `+0x498` to `+0x4f8` on each swap input (`OwnerStates`), so the next session confirms the start and
the numbering: open the swap from a slot's item list, check the `owner-state` line's count and IDs against the member
said.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-29.

1. `vtable app::ui::ope::EquipSwapCharaSelChoice`.
2. `decompile` `0xe15d40`, `0xe188d0`, `0xe18380`, `0xe19090`, `0xe172d0`, `0xe167e0`, `0xe196f0`, `0xe184d0`,
   `0xe181f0`, `0xe169a0`.
3. `global 0x21ec500` (the constructor, `0xe14cd0`); `decompile 0xe847a0`.
4. `decompile 0xe14cd0`; `vtable fw::StaticArray<datCharacterID,19>` (vtable `0x17f3288`, two slots listed).
