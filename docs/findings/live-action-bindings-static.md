# The live button bindings are a map from input-action ID at 0x2ee85d0, which Key Configuration's OK rewrites from the settings object

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`pad-icon-glyph-tables-static.md`](pad-icon-glyph-tables-static.md) and
  [`key-config-bindings-and-capture-static.md`](key-config-bindings-and-capture-static.md)
- **Functions:**
  - GetActionBinding | 0x1407ade80 | .ecode | Settings | read | Copies an input action's pad mask, mouse button and key out of the live map; the mod finds the map through its `lea`. | finding; src/Metaphor.Core/hook-signatures.json
  - ActionBindingMap | 0x142ee85d0 | .data | Settings | read | The live map: input-action ID to pad mask `+0x14`, mouse `+0x18`, key `+0x1c`. | finding; src/Metaphor.Hooks/ActionBindingsRead.cs; [NEEDS VERIFICATION] section
  - unnamed, at 0x7aded0 | 0x1407aded0 | .ecode | Settings | known only | Fills the live map with every action's default when it is empty. | finding
  - unnamed, at 0x7adb40 | 0x1407adb40 | .ecode | Settings | known only | Builds the defaults map (`0x142ee8690`) from Key Configuration's rows and six fixed entries. | finding
  - unnamed, at 0x7e6470 | 0x1407e6470 | .ecode | Settings | known only | Seeds the live map with defaults, then copies the settings object's saved bindings over them. | finding
  - unnamed, at 0x7e8c10 | 0x1407e8c10 | .ecode | Settings | known only | Commits Key Configuration's staged changes to the settings object, saves it, and refreshes the live map. | finding
  - unnamed, at 0x7fa750 | 0x1407fa750 | .ecode | Settings | known only | Builds Key Configuration's rows from the row list, the saved bindings and the staged changes. | finding

For #1229. The bindings the game's input code and button glyphs use live in one global map, outside Key Configuration:
an MSVC `unordered_map` at `base+0x2ee85d0` from an **input-action ID** to its pad mask, mouse button and key code.
It is filled with defaults, then overlaid with the bindings saved in the settings object (`0x142ee8b80`, its own map
at `0x142ee8bc0`). Key Configuration loads its rows from that saved map and, on OK, writes its staged changes back to
it, saves, and refreshes the live map. Item is input action 82 and Pass 81; the field attack's ID and what a
`<PAD_ICON n>` looks up are `[NEEDS VERIFICATION]` (a Debug probe settles both, below).

## Evidence

Addresses are RVAs with the image base `0x140000000` left on, as Ghidra prints them.

- **The live map.** `GetActionBinding(out, action)` (`0x7ade80`) looks `action` up in `0x142ee85d0` (`0x7a9f00`) and
  copies the node's 8 bytes at `+0x14` and 4 at `+0x1c`. Its `lea rcx,[rip+0x273a738]` at `0x7ade91` (bytes
  `48 8D 0D 38 A7 73 02`) names the map. The input readers (`0x7abf30`, `0x7ac4c0`, `0x7ac8a0`, `0x7acc80`,
  `0x7ad220`, `0x7ad750`) and the action-state tests (`0x7ae000`, `0x7ae290`, `0x7ae520`, `0x7ae890`, `0x7ae970`) look
  actions up in the same map; `0x7abf30` reads actions 0 to 3 (the four Move Character rows) and tests their keys
  against 10000. The guide bar (`GuideLayout::vf1`) and `ActionButtonGlyph` (`0xa7d710`) read it through
  `GetActionBinding`.
- **Its layout.** `0x7aded0` tests `qword [0x142ee85e0]` (map `+0x10`) for 0 before filling it, so `+0x10` is the
  element count; the node list's head pointer is at `+0x8`, as in every `unordered_map` walk here (`0x7e6470` reads the
  settings map's head the same way at `0x142ee8bc8`). A node holds the next node at `+0x0`, the key at `+0x10` and the
  value at `+0x14`. The value's three fields are the Key Configuration cell's three bindings in the same order: the
  rows' builder (`0x7fa750`) copies `+0x14`/`+0x18` into the cell's `+0x4`/`+0x8` and `+0x1c` into `+0xc`, and the
  Restore Defaults press (`ConfigMenuChoiceKeyConfig::vf65`, `0x7feca0`) writes keyboard to `+0x1c`, mouse to `+0x18`,
  controller to `+0x14` by the device tab. So `+0x14` is the 16-bit pad mask (or a stick sentinel such as -3), `+0x18`
  the mouse button and `+0x1c` the key's virtual-key code.
- **Input actions are not Key Configuration's action IDs.** The row list (`0x142eeaf50`, returned by `0x80b8c0`,
  filled by the static initialiser `0x25290`) holds one node per row: the row's ID at `+0x10` (the IDs 0 to `0x41`
  that the 2026-11-30 session logged in the cells) and a `StaticArray<INPUT_ACTION_KEY,5>` of the input actions it
  sets, ended by 99. Most rows list one input action from a constant table at `0x141823c00`; read from the file, that
  table holds 0 to 5, 21 with 88, 25, 27, 29, 30, 33, 45, 47 to 51, 53 to 58, 60 to 65, 67, 68, 70 to 86, 91 and 92.
  Which row lists which entry is `[NEEDS VERIFICATION]`: the initialiser interleaves the rows, and some rows build their
  arrays from immediates instead.
- **Defaults.** `0x7adb40` builds `0x142ee8690` once: for each row, each listed input action gets the row's default pad
  mask, key and mouse button; six more fixed entries come from `0x14181bb60`–`0x14181bbbf`; two input-type branches
  (`0x7bbc60` returning 3 or 5) then swap some keys from tables at `0x142ee8618`/`0x142ee8658`. `0x7aded0` copies it
  into the live map when the live map is empty.
- **Saved bindings.** `0x7e6470` calls `0x7aded0`, makes sure the settings object `0x142ee8b80` is loaded
  (`0x7e7130` when its count at `0x142ee8bd0` is 0), then copies every node of the settings object's map at
  `0x142ee8bc0` (head at `0x142ee8bc8`) into the live map, pad and mouse as 8 bytes at `+0x14` and key at `+0x1c`.
  That the settings object is what the game writes to and reads from the system save on disk is
  `[NEEDS VERIFICATION]` (`0x7e7130` is a 400-line loader that wasn't read through).
- **Key Configuration loads from the saved map.** The rows' builder (`0x7fa750`) copies the settings map into a local
  map, walks the row list, and for each row in the shown sub-tab (row ID ranges per `+0x8f0`: Common below `0x17`,
  Event `0x17`–`0x19`, Field `0x1a`–`0x27`, Dungeon `0x28`–`0x35`, Battle `0x36`–`0x41`) takes the binding of the
  row's first input action with an entry, then overrides it with the choice's staged change (a map at `+0x8a8`, keyed
  by row ID) when there is one.
- **And saves on OK.** `0x7e8c10(choice+0x8a8)` copies each row's staged binding to every input action the row lists,
  writes those into the settings map at `0x142ee8bc0`, calls `0x7e7f30(0x142ee8b80)` (the settings object's save,
  `[NEEDS VERIFICATION]`), then `0x7e6470` to refresh the live map. `ConfigMenuChoiceKeyConfig::vf65` calls it on the
  leaving dialog's first answer, and `0x7fbf40` calls it too; both then call `0x7aded0`.
- **Item and Pass.** The battle command panel passes 81 (Pass) and 82 (Item) to `ActionButtonGlyph`, which reads them
  with `GetActionBinding` (`pad-icon-glyph-tables-static.md`). So the command wheel's Item and Pass buttons are input
  actions 82 and 81 in the live map.
- **The field attack.** No field code read here passes a constant to `GetActionBinding`; the action-state tests take
  the action by pointer, so their callers' IDs weren't read. `[NEEDS VERIFICATION]`: the probe below shows it.
- **`<PAD_ICON n>`.** Still not static: the tag's handler isn't in code the disassembler reads
  (`pad-icon-glyph-tables-static.md`). The numbers by ear (6 LT, 7 RT, 9 RB, 10 Y, 12 B, 13 X) don't look like Key
  Configuration's row IDs either: Common's 13th cell defaults to LB
  ([`key-config-pad-mask-by-ear-2026-12-01.md`](../raw-sources/key-config-pad-mask-by-ear-2026-12-01.md)), and that
  its row ID is 12 is `[NEEDS VERIFICATION]`. Whether `n` is an input action, a fixed button or a table index is
  `[NEEDS VERIFICATION]`.

## The probe and the by-ear steps

Debug builds now log, at each `<PAD_ICON n>` the mod cleans (text it may then skip as a repeat),
`pad-icon n=<n> bindings=<map>` with every input action as `id=pad:0x…(buttons) mouse:n key:0x…`, or `same` when the
map hasn't changed since the last line (`src/Metaphor.Core/Input/ActionBindingsProbe.cs`; the map is read through
`GetActionBinding`'s `lea`, `src/Metaphor.Hooks/ActionBindingsRead.cs`). The dialogue's term names must be on (they
are testing, on in a Debug deploy), since only they clean the tag:

1. With default bindings, read a tutorial that uses `<PAD_ICON 9>` (the first town's local-map tip). Expect the full
   map once, about 60 actions, with 81 (Pass) on `0x0800(RB)` and 82 (Item) on `0x0008(Menu)`: that checks the walk.
2. In Key Configuration, Controller tab, swap the action whose default is RB (Field: the local map) to LB, and OK.
3. Read the same tutorial again. Note the glyph drawn for `<PAD_ICON 9>` and the new `bindings=` line. If the glyph
   moved to LB, `n` follows an action: the input action whose pad mask changed from `0x0800` to `0x0400` is icon 9's.
   If the glyph stayed RB, `n` is a fixed button.
4. Swap the field attack (default X) to another button and OK; the input action whose mask left `0x8000` is the field
   attack's ID.
5. Restore defaults.

## Steps

Ghidra 12.2, the shared project (`scripts/dev/ghidra.ps1 batch`), on the build above:

1. `decompile 0x7ade80`, `callers 0x7ade80`, `global 0x2ee85d0`, `decompile 0x7fa750`.
2. `decompile 0x7aded0`, `0x7add60`, `0x7abf30`, `0xd19d00`, `0xd1a190`; `callers` of each.
3. `decompile 0x7feca0`, `0x7fbf40`, `0x7adb40`, `0x7e6470`; `callers 0x7fbf40`, `0x7e6470`, `0x7e7130`,
   `0x7eaae0`.
4. `decompile 0x7e8c10`, `0x7e7130`, `0x7e8e60`, `0x7f4140`; `callers 0x7e8e60`, `0x7e8c10`.
5. `decompile 0x80b8c0`, `0x80b8d0`, `0x5ea730`; `disasm 0x7aded0`; `global 0x2eeaf50`, `0x2eeaf58`;
   `decompile 0x25290`; `decompile 0x7ae290`, `callers 0x7ae290`, `0x7ae000`, `0x7ae520`.
6. `tools/Metaphor.SignatureCheck --bytes <exe> 0x7ade70 0x60` for `GetActionBinding`'s bytes, and `--probes` on
   `input-probes.json`: one match at `0x7ade80`.
7. The input-action table: a Python 3 standard-library script reading `0x1823c00`–`0x1823f2f` from the exe file as
   16-byte rows of four `int32`, mapping RVAs through the section table.

The decompiled output stayed in `out/` (rule 4).
