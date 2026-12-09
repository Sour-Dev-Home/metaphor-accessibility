# Squirrel 3: which registers each instruction writes, and how a call's frame and a return work

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` and
  `squirrel/sqvm.cpp`, fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`. MIT licence
  (Copyright (c) 2003-2022 Alberto Demichelis). Nothing is copied into our code; the meanings are recorded here in our
  words.
- **Saved:** 2026-12-09.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md), for the register tracking of #1870.

## Opcode numbers not in the earlier note (`sqopcodes.h`, `enum SQOpcode`)

`0x00` `_OP_LINE`, `0x03` `_OP_LOADFLOAT`, `0x07` `_OP_PREPCALL`, `0x09` `_OP_GETK`, `0x0B` `_OP_NEWSLOT`,
`0x0C` `_OP_DELETE`, `0x0D` `_OP_SET`, `0x0E` `_OP_GET`, `0x11` to `0x16` the arithmetic (`ADD`, `SUB`, `MUL`, `DIV`,
`MOD`, `BITW`), `0x18` `_OP_LOADNULLS`, `0x19` `_OP_LOADROOT`, `0x1A` `_OP_LOADBOOL`, `0x1B` `_OP_DMOVE`,
`0x1F` `_OP_SETOUTER`, `0x20` `_OP_GETOUTER`, `0x21` `_OP_NEWOBJ`, `0x23` `_OP_COMPARITH`, `0x24` `_OP_INC`,
`0x25` `_OP_INCL`, `0x26` `_OP_PINC`, `0x27` `_OP_PINCL`, `0x28` `_OP_CMP`, `0x29` `_OP_EXISTS`,
`0x2A` `_OP_INSTANCEOF`, `0x2D` `_OP_NEG`, `0x2F` `_OP_BWNOT`, `0x30` `_OP_CLOSURE`, `0x31` `_OP_YIELD`,
`0x32` `_OP_RESUME`, `0x33` `_OP_FOREACH`, `0x34` `_OP_POSTFOREACH`, `0x35` `_OP_CLONE`, `0x36` `_OP_TYPEOF`,
`0x37` `_OP_PUSHTRAP`, `0x38` `_OP_POPTRAP`, `0x39` `_OP_THROW`, `0x3A` `_OP_NEWSLOTA`, `0x3B` `_OP_GETBASE`,
`0x3C` `_OP_CLOSE`.

## Registers written other than the target (`sqvm.cpp`, `SQVM::Execute`)

`TARGET` is register `arg0`, and `STK(n)` register `n`, both from the frame's base. Searching `Execute` for writes to
`STK(...)` other than through `TARGET` finds:

- `DLOAD`: `TARGET` = literal `arg1`, and register `arg2` = literal `arg3`.
- `DMOVE`: register `arg0` = register `arg1`, then register `arg2` = register `arg3`, as two statements in that
  order.
- `LOADNULLS`: registers `arg0` to `arg0 + arg1 - 1` = null.
- `PREPCALL` / `PREPCALLK`: `TARGET` = the closure, and register `arg3` = the object it was looked up in (`this`).
- `FOREACH`: through `FOREACH_OP`, registers `arg2`, `arg2 + 1` and `arg2 + 2` (key, value, iterator). It then moves
  the instruction pointer (already past it) by 1 for a next item, by 0 for a generator, or by `arg1` when done.
- `INCL`: register `arg1` += `arg3` in place. `PINCL`: `TARGET` = register `arg1`, then register `arg1` += `arg3`.
- `TAILCALL`: copies `arg3` registers from `arg2` down to the frame's start, then leaves the function.
- Every other instruction writes at most `TARGET` (`NEWSLOT` only when `arg0` is not `0xFF`); jumps (`JMP`, `JZ`,
  `JCMP`), `RETURN`, `APPENDARRAY`, `NEWSLOTA`, `CLOSE`, `POPTRAP` and `LINE` write none.

## Calls, returns and jumps

- `CALL`: the callee's frame starts at the caller's register `arg2` (`StartCall(closure, target, arg3, _stackbase +
  arg2, ...)`), so the callee's own registers overlay the caller's from `arg2` up; the result then goes to `TARGET`
  when `arg0` is not `0xFF`. `StartCall` checks `arg3` against the callee's `_nparameters`, which counts `this`, and
  register 0 of the frame is `this`: so `arg2` is the register `PREPCALLK` wrote `this` into (its `arg3`), `arg3`
  counts `this`, and argument `n` is in register `arg2 + n`.
- A closure made by `CLOSURE` can hold an open outer variable that points at a register of the function that made
  it, and `SETOUTER` writes through it, so a call that runs that closure can change any of those registers.
- `RETURN`: `Return(arg0, arg1, ...)` returns register `arg1` when `arg0` is not `0xFF`, else no value.
- `JCMP`: compares registers `arg2` and `arg0` by `arg3` and jumps by `arg1` when false. `POSTFOREACH` jumps by
  `arg1 - 1` when its generator is dead. `PUSHTRAP` records `arg1` past the next instruction as the handler. `THROW`
  leaves the function or goes to the handler.
