# The Akademeia's study page holds its skill cursor until its skills button is pressed

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do (the
  message logs of two play sessions, read only)
- **Sources:** none, see Steps; builds on
  [`archetype-details-one-tab-and-change-confirm.md`](archetype-details-one-tab-and-change-confirm.md)
- **Functions:**
  - AcademiaClassDetailLearnChoice::vf75 | 0xe4d4f0 | .ecode | Menus | known only | Ends the study page's setup: page mode 0, both skill cursors held. | finding
  - AcademiaClassDetailLearnChoice::vf77 | 0xe4d100 | .ecode | Menus | known only | Enters the skills: page mode 1, both cursors at row 0 and freed. | finding
  - unnamed, at 0xe3c130 | 0xe3c130 | .ecode | Menus | known only | The handler of action 6: from page mode 0 it calls vf77. | finding
  - unnamed, at 0xe3a950 | 0xe3a950 | .ecode | Menus | known only | The handler for going back: from page mode 1 to 0, holding the cursors again. | finding
  - unnamed, at 0xe99eb0 | 0xe99eb0 | .ecode | Menus | known only | Writes one of a cursor manager's switches. | finding

For #1997. An Archetype's details opened from the Archetype Tree to study it (A on the pad) show the skills with a cursor
that the D-pad doesn't move. The page's skills button (Y on the pad) frees it, and going back holds it again. The details
opened with Y from the tree, a different class, have a cursor that moves from the start.

## Evidence

### In the sessions (2026-12-15, chapter 1)

| Opened with | When | What followed |
|---|---|---|
| Y | 1172612 ms, first session | Each D-pad press moved the cursor (commands `0x14` to `0x16`), with sound cue 0 |
| A | 435749 ms, second session | D-pad presses at 437029 to 437633 ms: no cursor record and no sound |
| | 438424 ms | Y: the accept sound (cue 1), and the page stayed |
| | 442295 ms | B: the back sound (cue 2), and the page stayed; there was no D-pad press since Y |
| | 443323 to 446565 ms | D-pad presses: no cursor record and no sound |
| | 447122 ms | B: the back sound, and the page closed |

So the log shows that the D-pad does nothing before Y and after B. Nobody pressed it in between: that it moves the cursor
there comes from the code below and is `[NEEDS VERIFICATION]` in play.

### In the code

`AcademiaClassDetailLearnChoice` (vtable `0x21f4fd8`) keeps a page mode at `+0x1770`:

| Mode | Entered by | Cursors |
|---|---|---|
| 0, the page | `vf75`, the last call of the setup `0xe4a7b0`; going back (`0xe3a950`) from mode 1, or from mode 2 when `+0x1778` is clear | held |
| 1, the skills | `vf77`, from action 6's handler (`0xe3c130`) while the mode is 0 | freed, at row 0 |
| | going back (`0xe3a950`) from mode 2 when `+0x1778`, set as mode 2 is entered from mode 1, is set | freed |
| 2 | action 4's handler (`0xe47230`) | held |

`AcademiaClassDetailChoice` (vtable `0x21f42f8`), the other details class, has an empty `vf75` (`0xe4d4e0`),
so it opens free. The details views of its base class hold the cursor too, but only while their own mode 2 shows
(`0xd8c120`, cleared by `0xd7bd80`). So a cursor held as the view opens marks the study page.

That action 6 is Y follows from the session, where Y gave the accept sound and the next B left the page open. Which button
action 4 is, is `[NEEDS VERIFICATION]`; X at 321356 ms fetched the page's texts again, which fits.

### The switch

`0xe99eb0(manager, 2, value)` holds (1) or frees (0) a cursor. It writes byte 2 of the array at the manager's `+0xb0`,
a `fw::StaticArray<char, n>`: its count is at `+0xb8` and its bytes start at `+0xc0`. The base class's destructor
(`0xe98040`) puts back `fw::ArrayBase<char>`'s vtable (`0x17e4570`) at `+0xb0` and frees nothing there, and the array's
data getter returns `+0x10` of the array for each size checked (2, 3, 5 and 6: `0x5e3a60`, `0x599280`, `0x525df0`,
`0x4f3230`). So the byte is at the manager's `+0xc2`.

- The setter writes byte 0 when the count is 2 or less, so a switch numbered 2 needs a count of at least 3; the count
  itself wasn't found, `[NEEDS VERIFICATION]`. With fewer, the mod reads no mode and speaks as before.
- That the byte reads 1 at the page's first cursor input and 0 after Y is `[NEEDS VERIFICATION]` in play: a dev-mode log
  now shows it as `mode=` on a cursor record with `screen=?`.
- The manager's handler runs while the cursor is held: Y gave no cursor record, though the mod tells an unchanged input
  again after 250 ms without a call (`CursorEvents`). So the switch's change reaches the mod as a new input.

### How the mod learns of Y and B (#2012)

In the 2026-12-15 second session, Y (438424 ms) and B (442295 ms) each gave only a sound cue and no cursor record
before the next cursor input; D-pad presses with the cursor held gave none either. So no event shows B: the held
byte is read only with a cursor input, and the first one after B comes when the cursor is freed again or the page
changes. The mod says "Back to the study choice." only if a read shows the byte back at 1 after 0 (`NewSkillFocus`); that such a
read ever follows B is `[NEEDS VERIFICATION]` by ear. The hint "Y goes through the skills." is said after the opening,
Y being the pad button (said only once the binding map is read) `<PAD_ICON 10>` draws now (`PadIconButtons.Current`); that action 6 is the action of that
default is `[NEEDS VERIFICATION]`, the menus' numbers not being the input actions' (`archetype-tree-character-and-buttons-static.md`).
The prompt bar's labels on the page (read from the log's panes) are "Archetype Explanation", "Skill Description" and
"Rotate" beside "Back" before Y, and only "Rotate" and "Back" after it.

## Steps

1. Game: in each session's `message-log.txt` (the mod's message log, dev mode), read the `pad-bits`, `cursor` and `cue`
   lines at the times above.
2. With Ghidra 12.2, through `scripts/dev/ghidra.ps1 batch`: `vtable 0x21f4fd8`, `vtable 0x21f42f8`; `decompile` of
   `0xe4d4f0`, `0xe4d4e0`, `0xe4d100`, `0xe4a7b0`, `0xe3c130`, `0xe3a950`, `0xe47230` and `0xe99eb0`;
   `offset 0x1770`; `disasm 0xe98040`; `vtable 0x17e4570`; `vtable fw::StaticArray<char,3>` (and 2, 5, 6), then
   `disasm` of each slot 1. The handlers are slot 2 of the lambda vtables `0xe4d650` and `0xe4a7b0` load.
