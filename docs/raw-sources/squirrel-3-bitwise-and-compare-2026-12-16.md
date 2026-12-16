# Squirrel 3's bitwise, compare-and-jump and constant-lookup opcodes

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` and
  `squirrel/sqvm.cpp`, fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence
  (Copyright (c) 2003-2022 Alberto Demichelis). Nothing is copied into our code; the numbers and meanings are recorded
  here in our words.
- **Saved:** 2026-12-16.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md) and
  [squirrel-3-dmove-and-parameters-2026-12-09.md](squirrel-3-dmove-and-parameters-2026-12-09.md).

`STK(a)` is register `a` from the call's stack base; `TARGET` is register `arg0`.

| Number | Name | What it does (`SQVM::Execute`) |
|---|---|---|
| `0x09` | `_OP_GETK` | `TARGET` = the member of `STK(arg2)` named by constant `arg1`. |
| `0x16` | `_OP_BITW` | `TARGET` = `STK(arg2)` and `STK(arg1)` combined by the operator `arg3`. |
| `0x1D` | `_OP_JCMP` | Compares `STK(arg2)` with `STK(arg0)` by the operator `arg3`; when false, jumps by `arg1`. |

- `BitWiseOP`: 0 and, 2 or, 3 xor, 4 shift left, 5 shift right, 6 unsigned shift right. So `arg3` 4 is
  `STK(arg2) << STK(arg1)`.
- `CmpOP`: 0 greater, 2 greater or equal, 3 less, 4 less or equal, 5 three-way.
