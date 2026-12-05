# Squirrel 3's opcode numbers and what the ones the story flag graph reads do

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` and
  `squirrel/sqvm.cpp`, fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>`. MIT licence (Copyright
  (c) 2003-2022 Alberto Demichelis). Nothing is copied into our code; the numbers and meanings are recorded here in our
  words.
- **Saved:** 2026-12-05.
- **Game build:** none; this is the upstream language. That the game's `.cnut` files use these numbers is checked in
  [story-order-from-scripts-static.md](../findings/story-order-from-scripts-static.md), on top of
  [field-script-hit-exits-name-their-destination-static.md](../findings/field-script-hit-exits-name-their-destination-static.md)
  (opcodes 2, 6 and 8) and
  [field-script-exits-open-by-story-flags-static.md](../findings/field-script-exits-open-by-story-flags-static.md)
  (15, 16 and 30).

## Instruction layout (`sqopcodes.h`, `struct SQInstruction`)

Eight bytes: a 32-bit `_arg1`, then the byte `op`, then the bytes `_arg0`, `_arg2` and `_arg3`.

## Opcode numbers (`sqopcodes.h`, `enum SQOpcode`)

| Number | Name | Number | Name |
|---|---|---|---|
| `0x01` | `_OP_LOAD` | `0x17` | `_OP_RETURN` |
| `0x02` | `_OP_LOADINT` | `0x1C` | `_OP_JMP` |
| `0x04` | `_OP_DLOAD` | `0x1D` | `_OP_JCMP` |
| `0x05` | `_OP_TAILCALL` | | |
| `0x06` | `_OP_CALL` | `0x1E` | `_OP_JZ` |
| `0x08` | `_OP_PREPCALLK` | `0x22` | `_OP_APPENDARRAY` |
| `0x0A` | `_OP_MOVE` | `0x2B` | `_OP_AND` |
| `0x0F` | `_OP_EQ` | `0x2C` | `_OP_OR` |
| `0x10` | `_OP_NE` | `0x2E` | `_OP_NOT` |

## What they do (`sqvm.cpp`, `SQVM::Execute`)

Registers are stack slots from the call's base; `TARGET` is register `arg0`.

- `LOADINT`: `TARGET` = the integer `arg1`. `LOAD`: `TARGET` = constant `arg1`.
- `PREPCALLK`: looks up constant `arg1` (the function's name) in the object in register `arg2`; the closure goes to
  `TARGET`.
- `CALL`: calls the closure in register `arg1`, with `arg3` arguments from register `arg2`; the result goes to
  `TARGET`.
- `TAILCALL`: a `CALL` whose result the function returns at once (`return f(...)`); the compiler
  (`sqfuncstate.cpp`, not read here) emits it, so whether it can reach a game's `.cnut` is `[NEEDS VERIFICATION]`.
- `MOVE`: `TARGET` = register `arg1`.
- `EQ` / `NE`: `TARGET` = whether register `arg2` equals (or not) register `arg1`, or constant `arg1` when `arg3` is not
  0.
- `NOT`: `TARGET` = whether register `arg1` is false.
- `AND` / `OR`: when register `arg2` is false (`AND`) or true (`OR`), copy it to `TARGET` and jump by `arg1`.
- `JZ`: when register `arg0` is false, jump by `arg1`. `JMP`: jump by `arg1`. A jump adds `arg1` to the instruction
  pointer, which already points past the jump.
- `RETURN`: returns from the function.
