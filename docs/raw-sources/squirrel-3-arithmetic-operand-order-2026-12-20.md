# Squirrel 3's ADD and SUB take their operands as register arg2 then register arg1

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), file `squirrel/sqvm.cpp`, fetched with
  `gh api repos/albertodemichelis/squirrel/contents/squirrel/sqvm.cpp?ref=<commit>`. MIT licence (Copyright (c)
  2003-2022 Alberto Demichelis). Nothing is copied into our code; the meanings are recorded here in our words.
- **Saved:** 2026-12-20.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-register-writes-2026-12-09.md](squirrel-3-register-writes-2026-12-09.md), which numbers `0x11` `ADD` and
  `0x12` `SUB` without their operand order, for #192's days-left counter.

## What they do (`sqvm.cpp`, `SQVM::Execute`, and the `_ARITH_` macro)

- `ADD` (`0x11`): `TARGET` = register `arg2` + register `arg1`. Two integers add as integers; a string with anything
  joins as text (the `ARITH_OP` default case).
- `SUB` (`0x12`): `TARGET` = register `arg2` − register `arg1`, so `op=0x12 a0=4 a1=5 a2=4` is `r4 = r4 − r5`.
- `CALL` (`0x06`) with `arg0` `0xFF`: the call's result is dropped (`StartCall` is given `sarg0`, the signed `arg0`, -1
  there; the return writes a target only when it isn't `0xFF`).
