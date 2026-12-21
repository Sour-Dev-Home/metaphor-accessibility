# Squirrel 3's array opcodes: making an array and appending to it

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` and
  `squirrel/sqvm.cpp`, fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence
  (Copyright (c) 2003-2022 Alberto Demichelis). Nothing is copied into our code; the numbers and meanings are recorded
  here in our words.
- **Saved:** 2026-12-21.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md) and
  [squirrel-3-bitwise-and-compare-2026-12-16.md](squirrel-3-bitwise-and-compare-2026-12-16.md).

`STK(a)` is register `a` from the call's stack base; `TARGET` is register `arg0`.

| Number | Name | What it does (`SQVM::Execute`) |
|---|---|---|
| `0x21` | `_OP_NEWOBJ` | By `arg3` (`NewObjectType`): 0 a table, 1 an array with room for `arg1` items, 2 a class; into `TARGET`. |
| `0x22` | `_OP_APPENDARRAY` | Appends one value to the array in `STK(arg0)`; `arg2` (`AppendArrayType`) says where the value is. |

`AppendArrayType`, the kinds of `arg2` for `_OP_APPENDARRAY`:

| `arg2` | Name | The value appended |
|---|---|---|
| 0 | `AAT_STACK` | register `arg1` |
| 1 | `AAT_LITERAL` | the function's constant (literal) number `arg1` |
| 2 | `AAT_INT` | the integer `arg1` itself (sign-extended from 32 bits on 64-bit builds) |
| 3 | `AAT_FLOAT` | `arg1`'s bits read as a float |
| 4 | `AAT_BOOL` | the bool `arg1` |
