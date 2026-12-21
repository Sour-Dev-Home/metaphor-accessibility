# Squirrel 3's SET and GET opcodes: writing and reading an array's or table's slot

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` (`enum
  SQOpcode`) and `squirrel/sqvm.cpp` (`SQVM::Execute`, the `_OP_SET` and `_OP_GET` cases), fetched with `gh api
  repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence (Copyright (c) 2003-2022 Alberto
  Demichelis). Nothing is copied into our code; the numbers and meanings are recorded here in our words.
- **Saved:** 2026-12-21.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md) and
  [squirrel-3-arrays-2026-12-21.md](squirrel-3-arrays-2026-12-21.md).

`STK(a)` is register `a` from the call's stack base; `TARGET` is register `arg0`.

| Number | Name | What it does (`SQVM::Execute`) |
|---|---|---|
| `0x0D` | `_OP_SET` | Sets the slot `STK(arg2)` of the object in `STK(arg1)` (an array's index, a table's key) to `STK(arg3)`; when `arg0` is not `0xFF`, `TARGET` gets that value too. |
| `0x0E` | `_OP_GET` | Reads the slot `STK(arg2)` of the object in `STK(arg1)` into `TARGET`. |
