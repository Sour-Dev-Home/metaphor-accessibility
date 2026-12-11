# The Royal Virtues screen (`HumanParamChoice`) and a follower's detail (`CooperationDetailChoice`) give their cursor no rows; the virtues' points and rank thresholds are game data

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`screen-class-session-2026-11-17.md`](../raw-sources/screen-class-session-2026-11-17.md); builds on
  [the party unit note](menu-values-party-unit-static.md) (`HumanParamGetLevel`, the pointer `G` at `0x272e310`) and
  [the follower abilities note](follower-abilities-akademeia-party-synthesis-rows-static.md)
- **Functions:**
  - unnamed, at 0xdf6020 | 0xdf6020 | .ecode | Menus | known only | `HumanParamChoice`'s constructor: sets its vtable (`0x21e53b0`) and nothing else of its own. | finding
  - unnamed, at 0x3b3610 | 0x3b3610 | .ecode | Menus | known only | A Royal Virtue's rank, 1 to 5: its points, a `short` at `G+0x24668 + id × 2`, against four thresholds from `0x8990e0`'s table. | finding
  - unnamed, at 0x8990e0 | 0x8990e0 | .ecode | Menus | known only | Returns the table at `[0x2eebc68] + 0x40`, or 0 when the global is 0. | finding
  - unnamed, at 0xdb19d0 | 0xdb19d0 | .ecode | Menus | known only | `CooperationDetailChoice`'s constructor: `0xffff` at `+0x3e0`, `+0x3e4`, `+0x3e8` and `+0x3f0`. | finding

For #1917. Neither screen has rows for the mod's generic row read. `HumanParamChoice`, whose layout is
`CampHumanParamLayout`, leaves empty the three functions other choices use to build their rows and give the cursor its
count, so the virtues it shows are drawn by the layout alone. `CooperationDetailChoice` sets its cursor's count to 0. The mod now names the
follower detail screen by the follower on the list's focused row (testing setting `followerDetail`). The virtue
screen opened from the field is now known by the field's scene instead
([scene 4 note](royal-virtues-screen-is-field-scene-4-static.md), testing setting `royalVirtues`).

## Evidence

- **`HumanParamChoice`.** The screen factory `0xd5c6b0` makes it in case `0x40` (through `0xd53ae0`); it is the only
  caller of the constructor. Its vtable overrides slots 14, 16 and 17 with functions that return at once (`0xdfa1d0`,
  `0xdf9d90`, `0xdfa550`), and its layout bases are `SingleChoiceBase_WithLayout<app::ui::CampHumanParamLayout>` and
  `..._WithNoNextLayout<...>`. That it is the Royal Virtues screen is read from the layout's name, `[NEEDS
  VERIFICATION]` by a session that opens it. The camp Status page, whose choice also fills no rows, logged no cursor
  record ([status page note](camp-status-page-opens-without-a-cursor-logged.md)); whether this one does is
  `[NEEDS VERIFICATION]`.
- **Virtue points and rank.** `0x3b3610` reads virtue `id`'s points as a `short` at `G+0x24668 + id × 2`, five of them
  before the follower ranks at `G+0x24674`. It takes the table `0x8990e0` returns; virtue `id`'s four thresholds are the
  `short`s at table `+0x1e`, `+0x20`, `+0x22` and `+0x24`, plus `id × 0x16`. The rank is 1 plus the highest of the four
  (counted from 1) whose threshold the points reach, so 1 when none is reached. "Points to the next rank" would be the
  next threshold less the points. The table is `PCParamTable.bin`'s ([scene 4 note](royal-virtues-screen-is-field-scene-4-static.md)); its
  values aren't read here.
  The virtue names are `PcParam_01` to `PcParam_05` (`src/Metaphor.Features.Dialogue/VirtueRise.cs`).
- **`CooperationDetailChoice`.** `vf16` (`0xdb6e80`) gets its cursor and hands `0xe9acb0` a 0, read as its count
  as the [follower abilities note](follower-abilities-akademeia-party-synthesis-rows-static.md) reads it; `vf14`
  (`0xdb72e0`) is empty. The 2026-11-17 session logged one
  cursor input on it, after the Followers list. That it shows the follower focused on the list, and that the input
  settled, are `[NEEDS VERIFICATION]`; the feature is tested.

## What the next session must check

1. Followers list: focus a follower, open its detail with `followerDetail` on; note the line and the `cursor` record's
   `screen=` and `cmd`.
2. Open the Royal Virtues screen from the field (the field bar's key) and from the camp menu if it has a row; `grep` the
   message log for `HumanParamChoice` and note the `resolve` records as it opens (the virtue names' flags).

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21e53b0`, `vtable 0x21d70e0`; `global 0x21e53b0` (the constructor `0xdf6020`); `callers 0xdf6020`.
2. `decompile` `0xdf6020`, `0xdf9d90`, `0xdfa1d0`, `0xdfa550`, `0xdf9360`, `0xd5c6b0` (case `0x40`).
3. `decompile` `0x90aca0`, `0x3b3610`, `0x8990e0`; `global 0x2eebc68`.
4. `decompile` `0xdb19d0`, `0xdb6e80`, `0xdb72e0`, `0xdb7750`.
