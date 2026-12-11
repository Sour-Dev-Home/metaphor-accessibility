# The prep screen before setting out always has three rows, SORTIE_MENU 0 to 2, named by its layout

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-inventory-2026-11-17.md`](../raw-sources/field-inventory-2026-11-17.md) (the prep screen as
  `SortieMenuChoice`, reached with To Prep Screen from a quest's details); builds on
  [the field notices and travel map note](field-notices-and-map-travel-static.md)
- **Functions:**
  - unnamed, at 0xe305e0 | 0xe305e0 | .ecode | Menus | known only | `SortieMenuChoice`'s constructor: its `StaticArray<SORTIE_MENU,3>` at `+0x3e0`, count `+0x3e8` set to 3, then cleared. | finding
  - SortieMenuChoice::vf14 | 0xe31a70 | .ecode | Menus | known only | Fills the rows (`0xe30f30`), then builds their parts (`0xe31040`). | finding
  - unnamed, at 0xe30f30 | 0xe30f30 | .ecode | Menus | known only | Clears the array and appends 0, 1 and 2, with no check. | finding
  - unnamed, at 0xe31040 | 0xe31040 | .ecode | Menus | known only | One item selector per row, handed the value as `SortieID`; fetches no message. | finding
  - SortieMenuChoice::vf16 | 0xe31990 | .ecode | Menus | known only | Gives the cursor `+0x3e8` as both its shown rows and its row count. | finding

For #1917. `SortieMenuChoice` was unhandled in the [screen census](../contributors/reference/screen-census.md). The
2026-11-17 capture logged it once, opened with To Prep Screen from a quest's details (`CampQuestDetailChoice`, voiced,
4 sessions), so a player taking a quest meets it before setting out.

Its rows never change: the fill appends `SORTIE_MENU` 0, 1 and 2 unconditionally, so the row's position says as much
as its value. The values reach the layout as `SortieID` and no message is fetched, so the names come from the layout's
own data: the rows' names, and what each does, are `[NEEDS VERIFICATION]`. The raw source's "entries for quests and
tactics" was not framed, so it is no evidence either. The mod says "Prep screen" and positions, behind the testing
setting `prepScreen`; dev mode logs the array (`OwnerStates.Prep`). The hook layer is unchanged.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Array `+0x3e0`, count `+0x3e8` | `0xe305e0` stores `fw::StaticArray<app::ui::SORTIE_MENU,3>::vftable` at `+0x3e0` and 3 at `+0x3e8`, then 0 after the array's reset | High |
| Values | `0xe30f30` appends 0, 1, 2 in turn, each while the count is under the capacity | High |
| Row count | `vf16` passes `+0x3e8` twice to the cursor set-up | High |
| Names | `0xe31040` sets each selector's `SortieID` (`0x4449656974726f53`, "SortieID") from the value, typed `SORTIE_MENU`; no message call | High that no message is fetched there; the names are `[NEEDS VERIFICATION]` |

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21f2250`; `global 0x21f2250` for the constructor (`0xe305e0`); `callers 0xe305e0`.
2. `decompile` `0xe305e0`, `0xe31a70`, `0xe30f30`, `0xe31040`, `0xe31990`, `0xe31a90`.

**To check live** (dev mode, `prepScreen` on): from a quest's details pick To Prep Screen, move over each row and note
its name on screen against the position said, and the `owner-state` line's values.
