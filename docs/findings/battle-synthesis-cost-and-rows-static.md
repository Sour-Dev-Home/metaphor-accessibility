# A Synthesis row is a skill and a set of partners, its HP cost is the list owner's max HP times the percent, and no turn count is stored

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`battle-synthesis-list-static.md`](battle-synthesis-list-static.md) and
  [`menu-values-party-unit-static.md`](menu-values-party-unit-static.md#3-skill-cost-kind-and-usability)
- **Functions:**
  - unnamed, at 0xd85580 | 0xd85580 | .ecode | Battle | known only | Builds `BTL_SyentesisSkillList`'s `ListInfoItem` rows at `+0x27f8`: synthesis ID, three partners, cost, cost type, state, flags. | finding
  - unnamed, at 0xe87690 | 0xe87690 | .ecode | Battle | known only | Lists a character's `datSynthesisCombination` rows (16 bytes: synthesis ID and three partner character IDs). | finding
  - unnamed, at 0x3e71d0 | 0x3e71d0 | .ecode | Battle | known only | Enumerates a unit's Synthesis combinations with the other battle-party members. | finding
  - unnamed, at 0xf2afd0 | 0xf2afd0 | .ecode | Battle | known only | A Synthesis row's cost: the character's unit and the synthesis ID through `0x383a20`. | finding
  - unnamed, at 0x383a20 | 0x383a20 | .ecode | Battle | known only | Maps a synthesis ID to its skill and computes that skill's cost, with two MP-only modifiers. | finding
  - unnamed, at 0x3837d0 | 0x3837d0 | .ecode | Battle | known only | A skill's HP, MP or money cost for a unit. | finding; docs/findings/menu-values-party-unit-static.md
  - unnamed, at 0x3e1510 | 0x3e1510 | .ecode | Battle | known only | Returns the `0x60`-byte record of a synthesis ID from `base+0x2ec19d0`; its first `u16` is the skill. | finding

For #924. **Row 2's name is the same skill's name.** Each row is a synthesis ID plus up to three partner character IDs,
and two rows can share a synthesis with different partners, which fits the 2026-11-24 log re-fetching only
`SkillName_ATK_KAI_KIKOUHA_02` on row 2. What tells the rows apart is the partners. **HP cost:** `floor(max HP × percent
/ 100) + flat`, at least 1, where the unit is the character whose ID the list holds at `+0x3e4`. Max HP comes from a
`.text1` function, so no field is pinned for it. **Turn cost:** a row stores no turn count, and the exe has no × 2 for
it, so "table × 2" is unsupported. Partners + 1 is just as consistent with the one sample. Both stay
`[NEEDS VERIFICATION]` until a live check.

## Evidence

- **Rows.** `0xd84380` fills the list's 16-byte rows at `+0x13e8` from `0xe87690(out, &list[+0x3e4], 1)`, which takes
  `0x3e71d0(out, unit, flags)` and sorts the rows by a key. `0x3e71d0` collects the other battle-party members (party
  slots 0 to 3 through `0x3b0e30`, skipping the unit itself, KO'd members by unit `+0x1c`, and two more checks). It
  tries their subsets from the table at `0x17e8860` against the unit's requirement records (a map at `0x2ed2030`,
  0x18-byte records: ID, two flags, partner count, a mask). It keeps a row when the partners' bits popcount to the
  required count, and skips only a row whose ID *and* partners repeat. A row is `{synthesis ID, partner 1, partner 2,
  partner 3}`, partners as character IDs (unit `+0x8`). ID `0xbe` with three partners is a special case.
- **Shown rows.** `0xd85580` turns each into a `ListInfoItem` (RTTI
  `app::ui::layout::command::synthese::ListInfoItem`, array set up in the constructor `0xd75ad0`) at `+0x27f8`, 0x20
  bytes: the four ints above, the cost (`0xf2afd0(id, list[+0x3e4])`), the cost type (`0xf31e00` → `0x387c30`: skill
  table byte `+0x5`), a `SELECT_STATE` from `+0x23e8`, a byte from `0xf346b0`, and whether the ID is in a
  `StaticArray<datSynthesisID,196>` from `0xdc730()+0x4c0`. There's no turn-count field.
- **The skill.** `0x3d4c20(id)` returns the first `u16` of `0x3e1510(id)` = `base+0x2ec19d0 + (id − 1) × 0x60`. Its
  result goes to `0x387c30` and `0x3e13f0`, the skill table getter, so that `u16` is the skill ID. The row's name is
  that skill's `SkillName_*`.
- **HP cost.** `0xf2afd0(id, chara)` returns 0 when `0x3d4400(skill)` (a stub into `.text1`, `0x4453ea0`) is 1. Otherwise it gets `unit = 0x3b0eb0(chara)`
  and tail-jumps to `0x387ca0` → `0x383a20(unit, 0, id)` → `0x3837d0(unit, 0, skill)` (disasm of `0xf2afd0` shows the
  arguments). For cost type 1, `0x3837d0` takes `maxHP = 0x46555e0(unit)` (a `.text1` thunk), then
  `(maxHP & 0xffff) × u16[+0x6] / 100 + u16[+0x8]`, with integer division. The passive `0x496` takes 10 off the percent.
  In mode 0, unit bit 26 halves it and bit 25 quarters it; the result is at least 1, and unit bit 24 or `0x3e7ea0`
  makes it 0. `0x383a20` changes only MP costs (× 3 under passive `0x4a3`, halved under `0x4d7`).
- **Whose HP.** `list[+0x3e4]` is a character ID (the constructor sets it to `0xffff`; `0xd85580` passes it to
  `0x3b0eb0`); `0x3e71d0` excludes that character from the partners. So the cost uses the list owner's max HP, the
  member who opened Synthesis, `[NEEDS VERIFICATION]` that it is the acting member. Max HP itself has no static field
  ([party unit note](menu-values-party-unit-static.md), "computed in `.text1`").
- **Turn cost.** Nothing on the row path reads `SkillNormal`'s `+0xA`, and no × 2 appears. The skill table's other
  readers in the UI range (`0xf353e0`, bit 1 of byte `+0x0`; `0xddf6a0`, bytes `+0x1e` and `+0x20`) aren't it. The
  layout (`SynthesisListLayout`, vtable `0x2168568`) draws through `.text1` thunks (`vf16`, `0xb02eb0`).

Live checks: **turns**, a Synthesis whose `SkillNormal +0xA` isn't 1, or one with two partners: if the screen shows
table × 2 the constant stands; if it shows partners + 1, the factor is wrong. **HP**, the 2026-11-24 row at 25%: the
screen's number against `floor(owner's max HP / 4)`; the owner's max HP from `BattlePartyMemory` or the Party screen.
**Row 2**, one screenshot: two rows with the same name and different partner faces confirms the rows; the mod can then
say "with Strohl" from the `ListInfoItem`'s partner IDs.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-11-29.

1. `decompile 0x3837d0`; `callers 0x3837d0`; `decompile 0xd84380`, `0xd85580`.
2. `decompile 0x3d4c20`, `0xf2afd0`, `0xf31e00`, `0xf36770`, `0xf346b0`, `0xe87690`, `0xe85df0`, `0xe88360`, `0xf2a720`.
3. `decompile 0x3e71d0`, `0x3e1510`, `0x387ca0`, `0x387c30`, `0xf29cb0`, `0xf32e90`.
4. `callers 0x3e13f0`; `vtable app::ui::SynthesisListLayout`; `disasm 0xf2afd0`; `decompile 0x383a20`.
5. `decompile 0xf353e0`, `0xddf6a0`, `0xb0ccc0`, `0xb02eb0`, `0xaf3ec0`; `offset 0x27f8`; `offset 0x2800`;
   `decompile 0xd75ad0`.

Nothing in `.text1` was decompiled: `0x46555e0` (max HP), `0x3b1cc50` and the layout's thunks were noted and not
followed. No game text is quoted.
