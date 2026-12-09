# Squirrel 3's load and move opcodes the wrapper reading needs, and where a function's parameters sit

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h`,
  `squirrel/sqvm.cpp`, `squirrel/sqobject.cpp` and `squirrel/sqcompiler.cpp`, fetched with
  `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence (Copyright (c) 2003-2022 Alberto
  Demichelis). Nothing is copied into our code; the numbers and meanings are recorded here in our words.
- **Saved:** 2026-12-09.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md); that the game's scripts use these is checked in
  [field-geometry-script-exits-static.md](../findings/field-geometry-script-exits-static.md).

## Opcode numbers (`sqopcodes.h`, `enum SQOpcode`)

| Number | Name |
|---|---|
| `0x03` | `_OP_LOADFLOAT` |
| `0x07` | `_OP_PREPCALL` |
| `0x0E` | `_OP_GET` |
| `0x18` | `_OP_LOADNULLS` |
| `0x19` | `_OP_LOADROOT` |
| `0x1A` | `_OP_LOADBOOL` |
| `0x1B` | `_OP_DMOVE` |

## What they do (`sqvm.cpp`, `SQVM::Execute`)

`STK(a)` is register `a` from the call's stack base; `TARGET` is register `arg0`.

- `LOADFLOAT`: `TARGET` = `arg1`'s bits read as a float.
- `LOADBOOL`: `TARGET` = whether `arg1` is not zero.
- `DMOVE`: register `arg0` = register `arg1`, and register `arg2` = register `arg3` (two moves in one).
- `DLOAD`: `TARGET` = constant `arg1`, and register `arg2` = constant `arg3`.
- `PREPCALL` and `PREPCALLK`: register `arg3` = the object in register `arg2`, then `TARGET` = its member named by
  register `arg1` (`PREPCALL`) or constant `arg1` (`PREPCALLK`).
- `LOADNULLS`: registers `arg0` to `arg0 + arg1 - 1` = null.
- `JMP`, `JCMP`, `JZ` and `RETURN` write no register: `JZ` and `JCMP` read register `arg0`, `RETURN` uses `arg0` as a
  flag.
- `CALL` starts the callee with `arg3` arguments whose first is register `arg2` of the caller (`StartCall(closure,
  target, arg3, stackbase + arg2, …)`), so the callee's register 0 is the caller's `arg2`.

## Where parameters sit

- `sqcompiler.cpp`, the function body compiler: each function's first parameter is `this`, added before the named
  ones in their order (`AddParameter("this")`, then each name).
- `sqobject.cpp`, `SQFunctionProto::Save`: after the source and function names, eight counts in this order: literals,
  parameters, outer values, local variable infos, line infos, default parameters, instructions, functions; the
  parameters' names follow the literals.
- So in a function with `nparameters` (which counts `this`), registers 1 to `nparameters - 1` hold the named
  parameters on entry, first to last.
