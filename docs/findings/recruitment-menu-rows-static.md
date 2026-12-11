# The recruitment menu always has two rows, values 0 and 1, named by its layout

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** builds on [the prep screen note](prep-screen-rows-static.md), the same fixed-row shape
- **Functions:**
  - unnamed, at 0xe61370 | 0xe61370 | .ecode | Menus | known only | `RecruitmentPlaceChoice`'s constructor: two `StaticArray<RecruitmentMenuLayout::ListInfoItem,2>`, at `+0x3e0` (count `+0x3e8`) and `+0x400` (count `+0x408`). | finding
  - RecruitmentPlaceChoice::vf16 | 0xe624d0 | .ecode | Menus | known only | Gives the cursor 2 shown rows and 2 rows. | finding
  - RecruitmentPlaceChoice::vf14 | 0xe625b0 | .ecode | Menus | known only | Two item selectors, rows 0 and 1, each handed its number as `MenuID`; fetches no message. | finding
  - RecruitmentPlaceChoice::vf17 | 0xe62810 | .ecode | Menus | known only | Writes 0 and 1 to the `+0x3e0` array's rows and passes each to `0xe62d90` with `+0x400`. | finding

For #1917. `RecruitmentPlaceChoice` was unhandled in the [screen census](../contributors/reference/screen-census.md),
and no session has logged it. Its name and its vtable's place among the town facilities' choices (beside the bounty
counter's and cooking's) suggest a town facility; Chapter 1 sends the player to a recruitment office early
([new-player path](../contributors/explanation/new-player-path-chapter-1.md), beat 11), but that this menu is that
office's is `[NEEDS VERIFICATION]`: nothing static ties the two.

The menu always has two rows: `vf16` sets the cursor to 2 and 2, and `vf14` builds exactly two selectors, handing each
its row number as `MenuID` with no message fetched, so the rows' names come from the layout's data and are
`[NEEDS VERIFICATION]`. The mod says "Recruitment menu" and positions behind the testing setting `recruitmentMenu`, and
dev mode logs both arrays (`OwnerStates.Recruitment`). The hook layer is unchanged.

## Evidence

| Field | Where | Confidence |
|---|---|---|
| Two rows | `vf16` passes 2 and 2 to the cursor set-up; `vf14` loops its selectors twice | High |
| Row values | `vf14` sets each selector's `MenuID` (string at `0x1417f3d90`) to its row number; `vf17` writes 0 and 1 into the `+0x3e0` array | High |
| Names | No message call in `vf14`; the layout is `RecruitmentMenuLayout` | High that none is fetched there; the names are `[NEEDS VERIFICATION]` |
| Where it opens | Its constructor's only caller is a screen factory (`0xd544a0`) | `[NEEDS VERIFICATION]` |

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-10.

1. `vtable 0x21fdc98`; `global 0x21fdc98` for the constructor (`0xe61370`); `callers 0xe61370`.
2. `decompile` `0xe61370`, `0xe624d0`, `0xe625b0`, `0xe62810`.

**To check live** (dev mode, `recruitmentMenu` on): when a screen says "Recruitment menu", note where it opened, each
row's name on screen against its position, and the `owner-state` lines.
