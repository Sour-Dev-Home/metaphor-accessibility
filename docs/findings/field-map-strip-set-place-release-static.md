# The field map strip's set-the-place is a whole `.ecode` function, not a stub into `.text1`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-map-region-area-name-static.md`](field-map-region-area-name-static.md)
- **Functions:**
  - FieldMapNameSetId | 0xc93070 | .ecode | Field | hooked | Stores the strip's place id at `+0x7e8`, then tail-calls the name composer; a Release listener since #586. | finding; src/Metaphor.Hooks/MapNameHooks.cs; src/Metaphor.Core/hook-signatures.json
For #586. `0xc93070`, the strip's set-the-place, has its own prologue, its own body of about 200 instructions in
`.ecode`, and its own epilogue, ending in a tail call to `0xc94130`, also in `.ecode`. It is not a jump stub whose job is
to hand over to `.text1` (the decision of 2026-11-21 on #586, ADR 0010), though it calls `.text1` stubs from its body as
most `.ecode` functions do. So a hook on it may ship in Release under ADR 0010; the issue's later comments that called
it a stub were wrong.

## Evidence

- `0xc93070` begins `mov [rsp+0x18],rbx; push rbp; push rsi; push rdi; push r14; push r15; sub rsp,0x20`, stores
  `[rdx]` at `[rcx+0x7e8]`, and ends `add rsp,0x20; pop r15; pop r14; pop rdi; pop rsi; pop rbp; jmp 0xc94130`. Its
  signature (`hook-signatures.json`, `FieldMapNameSetId`) matches once in `.ecode`.
- `0xc94130` also begins with its own prologue (`mov [rsp+0x8],rbx; mov [rsp+0x20],rsi; push rdi; sub rsp,0x20`) and
  ends with a tail call.
- The only reference to `0xc93070` is a data reference from outside analysed code (RVA `0x14c8f81c`, past the end of
  `.text1`; which section holds it is `[NEEDS VERIFICATION]`), so its caller is not readable statically; the hook
  needs none.
- The id the strip stores goes to `0xa022d0`, the map-name lookup the arrival banner also feeds with a map id
  ([`field-map-region-area-name-static.md`](field-map-region-area-name-static.md)). That the id is the same map id the
  mod reads for "where am I", so that `FieldPlace` names it, is `[NEEDS VERIFICATION]`: the Release route speaks it
  behind the testing setting `fieldMapPlace` until heard. A session settles it: open the field map in the first dungeon
  and compare the `map strip id=` record with the `place map=` record of a "where am I" press.

## Steps

Ghidra 12.2 project of this build (`scripts/dev/ghidra.ps1`), 2026-12-03, in one `batch`: `callers 0xc93070`,
`callers 0xc94130`, `callers 0xa022d0`, `disasm 0xc93070`, `disasm 0xc94130`. Read the first and last instructions of
each `disasm` and the call and jump targets between them.
