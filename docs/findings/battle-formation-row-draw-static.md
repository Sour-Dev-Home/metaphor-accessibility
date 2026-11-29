# A set Formation bit is the back row: the Party screen plays `back_*` animations for it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-party-swap-and-formation-static.md`](battle-party-swap-and-formation-static.md) and
  [`battle-formation-bit-skill-row-rule-static.md`](battle-formation-bit-skill-row-rule-static.md)
- **Functions:**
  - unnamed, at 0xd9e210 | 0xd9e210 | .ecode | Battle | known only | Fills the Party screen's row array at `+0x3e8` with each of the 19 characters' ID and Formation bit. | finding
  - unnamed, at 0xb15b40 | 0xb15b40 | .ecode | Battle | known only | Draws up to six Party screen rows, passing each row's Formation bit to `0xb1bfd0`. | finding
  - unnamed, at 0xb1bfd0 | 0xb1bfd0 | .ecode | Battle | known only | Plays a row's `parts_order_reserve` animation: `back_*` for a set Formation bit, `front_*` for a clear one. | finding
  - app::ui::SpriteStudioManager::vf1 | 0xec3a30 | .ecode | Menus | known only | Fills the table of UI animation names that the animation numbers index. | finding
  - SetBattlePartyFormation | 0x9103a0 | .ecode | Battle | known only | Script function: sets the Formation bit when its second argument is 0. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

For #922. **Settled: unit `+0x0` bit 22 (`0x400000`) set is the back row, clear is the front row.** The Order > Party
row draw `0xb1bfd0` plays animation `0x251` or `0x252` for a set bit and `0x254` or `0x255` for a clear one. The
exe's own name table gives those numbers as `parts_order_reserve/back_focus`, `back_loop`, `front_focus` and
`front_loop`, and the change animations agree: `front_to_back` into set, `back_to_front` into clear. The camp party
list (`0xba9450`) agrees through `parts_party_list_party`. So `PartyScreenFocus`'s guess (set is "back row") and
`BattleHits.BackRowBit`'s name are right; the earlier notes' `[NEEDS VERIFICATION]` on the side can be dropped.

## Evidence

- **The press.** The formation lambda `0xd8c8b0` passes the focused character to `FormationGet` (`0xf32ed0`), writes
  the opposite with `FormationSet` (`0xf03f20`), then calls `0xd85230` and `0xb15b40(screen+0x3d8, screen+0x3e8)`.
- **The rows.** `0xd85230` first calls `0xd9e210(screen+0x3e8)`, which walks a `StaticArray<datCharacterID,19>` and
  stores each character's ID with the byte `FormationGet` returns. `0xb15b40` loops over six row widgets (`0x1380`
  bytes each, from `+0x9260` of layout `0xde`) and calls `0xb1bfd0(row, bit, index == [layout+0x46de0])`.
- **The draw.** `0xb1bfd0` keeps the last bit at row `+0x1370`. Not focused: `0x252` (set) or `0x255` (clear).
  Focused and unchanged: `0x251` (set) or `0x254` (clear). Focused and changed: `0x256` then `0x251` into set, `0x253`
  then `0x254` into clear (`0xa702d0` plays two in turn, `0xa6fe00` one).
- **The names.** `SpriteStudioManager::vf1` (`0xec3a30`) builds a stack array of name pointers from `RSP+0x20`, with
  `RBP = RSP+0x100`, so the store to `[RBP+k]` is entry `(k + 0xe0) / 8`. Entries 747 and 748 are `autosave/loop` and
  `autosave/out`, which fits the `AutoSavingLayout` animation 748 in the
  [autosave note](autosave-notice-is-a-layout-animation.md) and checks the formula. Entries `0x250` to `0x256` are
  `parts_order_reserve/` `Setup`, `back_focus`, `back_loop`, `back_to_front`, `front_focus`, `front_loop`,
  `front_to_back`. Entries `0x27a`, `0x27c`, `0x27d`, `0x27f` and `0x280` are `parts_party_list_party/` `back_focus`,
  `back_to_front`, `front_focus`, `front_to_back` and `navi`. `0xba9450` plays `0x27d` for a clear bit and `0x27a` for
  a set one.
- **Fits the leads.** Battle placement (`0x1fd020`) takes slots 4 to 7 instead of 0 to 3 for a set bit, and a script's
  0 sets it (`SetBattlePartyFormation`, `0x9103a0`, calls `0x3e8a50(unit, arg == 0)`). So the script's argument means
  "front" when non-zero, a reading from the bit's meaning, not from a script.
- **The command wheel.** `BTL_CommandSelectChoice::vf27` toggles on action `0x5a` when the bit is clear and `0x59`
  when it is set ([skill row note](battle-formation-bit-skill-row-rule-static.md)). So action 90 moves a member back
  and 89 moves one front; which buttons those are is still `[NEEDS VERIFICATION]`.

Live confirmation if wanted: on Order > Party, a member whose icon reads Back logs `FormationWatch` bit 22 set.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-29.

1. `decompile 0xd8c8b0`, `0xd85230`, `0x9103a0`, `0x3e8a50`; `callers 0xd85230`.
2. `decompile 0xd9e210`, `0xb15b40`, `0xb1bfd0`, `0xd923e0`.
3. `callers 0xf32ed0`; `callers 0x3e8230`; `decompile 0xe16a50`, `0xba7a40`, `0xba6fe0`, `0xba9450`, `0x1fd020`
   (search it for `0x3e8230`).
4. Name strings: `grep -a -b -o -E "parts_list_icon_formation[a-z_0-9/]*" <exe>`; in `.udata` the RVA is the file
   offset plus `0x1200`. `global 0x2219760` (that group's `Setup`) names `SpriteStudioManager::vf1` (`0xec3a30`).
5. `disasm 0xec3a30` (its first 2,000 instructions hold entries up to about 990). For an animation number `n`, find
   `MOV qword ptr [RBP + k],RAX` with `k = n × 8 − 0xe0`, take the `LEA RAX,[addr]` before it, and read the string at
   file offset `addr − 0x140000000 − 0x1200`.

Nothing in `.text1` was decompiled. No game text is quoted; the names are short layout identifiers.
