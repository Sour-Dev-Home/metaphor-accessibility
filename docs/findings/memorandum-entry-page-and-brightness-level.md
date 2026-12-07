# A Memorandum entry keeps its shown page at +0x3f8; the Brightness screen's live level is +0x3e0

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  a by-ear session's Debug log for the Brightness level
- **Sources:** [`brightness-level-and-memorandum-pages-session-2026-12-07.md`](../raw-sources/brightness-level-and-memorandum-pages-session-2026-12-07.md)
- **Functions:**
  - GlossaryChoice::vf14 | 0x140dd89b0 | .ecode | Menus | known only | Sets the entry's shown page to 1. | finding; [NEEDS VERIFICATION] section
  - GlossaryChoice::vf17 | 0x140dd8fb0 | .ecode | Menus | known only | Registers the entry's handlers for the next-page, page-step and other UI events. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x140dd71b0 | 0x140dd71b0 | .ecode | Menus | known only | Steps the entry's shown page by one, within 1 and its page count, then draws it. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0x140dd4b20 | 0x140dd4b20 | .ecode | Menus | known only | The entry's direction handler: right turns on or closes after the last page, left turns back. | finding; [NEEDS VERIFICATION] section

For #1087. Opening a two-page entry in by-ear run 6 said the whole entry as one line, which the next press cut; the
cursor log showed no change on a page turn. The entry's choice (`GlossaryChoice@ope@ui@app`, vtable `0x21de878`) keeps
the page it shows as an `int` at `+0x3f8`, 1 the first; its page count is at `+0x10` of the book record its `+0x3e8`
points to. The Brightness screen's level at `+0x3e0`, read only statically in
[`settings-brightness-level-static.md`](settings-brightness-level-static.md), stepped with each slider press in the
same session.

## Evidence

- `vf14` (`0xdd89b0`) stores 1 at `this+0x3f8`; `vf56` (`0xdd8990`) copies the book record's (`*(this+0x3e8)`) `+8`
  to `this+0x3e0`.
- `vf17` (`0xdd8fb0`) registers three handlers. The first (lambda `_Do_call` at `0xdd8140`) takes `this+0x3f8 + 1`:
  past the book record's `+0x10` it closes the entry, else it calls `0xdd71b0` with "forward" set.
- `0xdd71b0` reads `this+0x3f8`; backward it stops below 2, forward it stops at the record's `+0x10`; else it stores
  the stepped page back to `+0x3f8` and passes it to the layout at `this+0x3d8`.
- The second handler (`0xdd7f30`) calls `0xdd4b20`, which tests the event for 0x16 and 0x17 (the right and left
  commands the Brightness screen's cursor logs) and calls `0xdd71b0` with the forward flag from 0x16, or closes on 0x16
  past the last page.
- The Brightness screen's choice, by the session log: `+0x3e0` read 13 on opening, then rose one per `0x16` command
  and fell one per `0x17`, 11 to 19; `+0x3e4` stayed 13, the level on opening (raw source).
- That the cursor hook's owner is the choice's start, so its `+0x3f8` is the page: the Brightness screen's owner's
  `+0x3e0` matched the static `this+0x3e0` above. For `GlossaryChoice` it is `[NEEDS VERIFICATION]`, as is the
  page count matching the number of `Memorandum_Message_Page_k_nn` labels for the entry.

## Steps

1. Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1`), 2026-12-07: `vtable app::ui::ope::GlossaryChoice`
   lists the class's own slots 0, 2, 14, 16, 17, 56 and 63.
2. `batch` with `decompile` of `0xdd8fb0`, `0xdd89b0`, `0xdd8990`; `disasm 0xdd8fb0` for the handlers' vtables
   (`0x21deb80`, `0x21debb8`, `0x21debf0`); `vtable` of each for slot 2; `decompile` of `0xdd8140`, `0xdd7f30`,
   `0xdd71b0` and `0xdd4b20`: the reads above.
3. Live check (Debug build with #1087's change, `OwnerStates.MemorandumEntry`): open a two-page entry, turn the page
   with the confirm button and back with left. The log's `owner-state` lines for `GlossaryChoice@ope@ui@app` at
   `+0x3d8` should show the dword at offset 0x20 (`+0x3f8`) going 1, 2, 1.
