# Squirrel 3's LOADBOOL, DMOVE, JCMP and CMP opcode numbers, beside the ones saved on 2026-12-05

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` and
  `squirrel/sqvm.cpp`, fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence
  (Copyright (c) 2003-2022 Alberto Demichelis). Nothing is copied into our code; the numbers and meanings are recorded
  here in our words.
- **Saved:** 2026-12-18.
- **Game build:** none; this is the upstream language. Adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md), which has the instruction layout and the
  other opcodes the tools read.

## Opcode numbers (`sqopcodes.h`, `enum SQOpcode`)

| Number | Name |
|---|---|
| `0x1A` | `_OP_LOADBOOL` |
| `0x1B` | `_OP_DMOVE` |
| `0x1D` | `_OP_JCMP` |
| `0x28` | `_OP_CMP` |

## What they do (`sqvm.cpp`, `SQVM::Execute`)

- `LOADBOOL`: register `arg0` = true when `arg1` is not 0, else false.
- `DMOVE`: two moves at once, register `arg0` = register `arg1` and register `arg2` = register `arg3`.
- `JCMP` and `CMP` compare two registers by the kind in `arg3`; the calendar reader (#2190) doesn't read them, so a
  calendar test written with `<`, `>` or their kin is missed.
