# Squirrel 3's GETK and NEWSLOT opcodes: reading a slot by constant name and making a new slot

- **Source:** Squirrel, <https://github.com/albertodemichelis/squirrel> at commit
  `f9267f2f2a9afa1face89d8ea078c686331e30d1` (2026-02-28, branch `master`), files `squirrel/sqopcodes.h` (`enum
  SQOpcode`) and `squirrel/sqvm.cpp` (`SQVM::Execute`, the `_OP_GETK`, `_OP_NEWSLOT` and `_OP_CLOSURE` cases;
  `SQVM::Get`; `SQVM::NewSlot`), fetched with `gh api repos/albertodemichelis/squirrel/contents/<file>?ref=<commit>`
  (SHA-256 of the fetched files: `sqopcodes.h` `0106243677fd85e17e86872856216ca472a33546dd506daa88ceff17ce538a3a`,
  `sqvm.cpp` `f6584e8ee2bfa66e8d574fb294873db25a49a4492d9a9ff50aed03512fddc7a5`). MIT licence (Copyright (c)
  2003-2022 Alberto Demichelis). Nothing is copied into our code; the numbers and meanings are recorded here in our
  words.
- **Saved:** 2026-12-21.
- **Game build:** none; this is the upstream language. It adds to
  [squirrel-3-opcodes-2026-12-05.md](squirrel-3-opcodes-2026-12-05.md). That the game's quest people's scripts use
  these two to store and read their quest number is in
  [side-quests-static.md](../findings/side-quests-static.md).

`STK(a)` is register `a` from the call's stack base (register 0 is the function's `this`); `TARGET` is register
`arg0`; a function's literals are its constants.

| Number | Name | What it does (`SQVM::Execute`) |
|---|---|---|
| `0x09` | `_OP_GETK` | Reads the slot named by the function's constant `arg1` from the object in `STK(arg2)` into `TARGET` (`SQVM::Get`: a table's, class's or instance's slot by key, an array's or string's by index). |
| `0x0B` | `_OP_NEWSLOT` | Makes (or sets) the slot `STK(arg2)` of the object in `STK(arg1)` to `STK(arg3)` (`SQVM::NewSlot`); when `arg0` is not `0xFF`, `TARGET` gets that value too. |
| `0x30` | `_OP_CLOSURE` | Makes a closure of the function's nested function number `arg1` into `TARGET`. |
