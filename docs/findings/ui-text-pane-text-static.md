# A UI text pane's text is the string object its font element points at, in UTF-32

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod's dev-mode logs from the maintainer's session of 2026-12-15 (kept local, read with grep)
- **Sources:** [`ui-focus-candidates-2026-11-16.md`](../raw-sources/ui-focus-candidates-2026-11-16.md)
- **Functions:**
  - FontElem constructor | 0x1414068f0 | .ecode | Messages and Text | known only | Makes a `fw::font::FontElem` holding the string object it is given. | finding
  - FontElem factory | 0x141477c50 | .ecode | Messages and Text | known only | Makes an element and a glyph record for each unit of its string. | finding
  - FontElem split | 0x141409f80 | .ecode | Messages and Text | known only | Copies part of an element, units and glyph records, into another. | finding
  - FontElem layout | 0x1414088b0 | .ecode | Messages and Text | known only | Lays the lines out from the line and glyph records. | finding
  - FontElem vtable | 0x1423622b8 | .udata | Messages and Text | read | Names a pane's element as a `fw::font::FontElem`. | finding

`app::ui::TextPane` holds its `fw::font::FontElem` at `+0x58`. The element's `+0xf0` is a `shared_ptr` to a string
object that starts with a vector (begin at `+0`, end at `+8`) of 32-bit Unicode code points, the shape of the message
log's `fw::font::StringData` ([`message-log-rows-utf32.md`](message-log-rows-utf32.md)). It closes the raw source's
open question of where the element keeps its text. No run has shown the decoded text yet: `[NEEDS VERIFICATION]` live.

## Evidence

- **The string object.** The element's constructor `0x14068f0` sets its vtable (`0x23622b8`) and copies its third
  argument, a `shared_ptr`, to `+0xf0` and `+0xf8`, counting a reference. Its caller, the factory `0x1477c50`, takes the
  unit count from that object as `(end - begin) >> 2` and walks `*(begin + 4 * i)`, making the glyph records.
- **The units are code points.** The factory compares each with `0x30`, `0x41` and `0x61` (digits and letters) and with
  the full-width forms from `0xff01`, and adds or subtracts `0xfee0` to turn one into the other for some fonts. So a
  pane can hold full-width digits; the mod doesn't fold them.
- **Spaces, line breaks and zeros.** It tests each unit against the table at `0x2363a58`, whose entries are `0x20`,
  `0x3000`, `0x0a`, `0x09` and `0xa0`, and loads no glyph image for a match, so line breaks are units in the vector. It
  passes over a zero unit and goes on.
- **The split.** `0x1409f80`, which copies part of an element into another, copies the units through
  `**(elem+0xf0)` too, and starts an element from a one-unit string, `0x20`.
- **What the old probe read.** `TextProbe` took the first pointer field whose target had two or more bytes that
  weren't controls, counting every byte from `0x80` up as a letter or sign. The session's `pane` records found most of
  their "text" at `elem+0x98` (78,690 records) and `elem+0xd8` (58,840): the glyph records (`0x18` bytes each, starting
  with a pointer) and the line records (the same, per `0x14088b0`). Their first bytes are a heap pointer's, which is
  the three to six bytes recorded. `elem+0xa0` and `elem+0xe0` are those vectors' ends, so whatever lay past them. The
  message log's `pane` records and the recording's `Screen.Text` came from the same probe, so both were wrong.

## Steps

Ghidra 12.2 on the shared project (`scripts/dev/ghidra.ps1 batch`, [query the Ghidra
project](../contributors/how-to/query-the-ghidra-project.md)): `decompile` of `0xebf970`, `0x14068f0`, `0x1477c50`,
`0x1409420`, `0x1409f80` and `0x14088b0`; `global 0x23622b8` for the constructor and `callers 0x14068f0` for the
factory. The table's entries are the 8-byte pairs at `0x2363a58` in the exe on disk (`.udata`), read with a script over
its section table, their first 32 bits. The probe's offsets are a count of `text=elem+0x…` in the session's
`message-log.txt`.

Next session: run with `-OptIn ui-text-panes,recording`, open a menu whose words you know and press F8. The `pane`
records should read `text=elem+0xf0` with those words, and `Metaphor.Replay diff <file>` should name real values.
