# What a choice asked for by number passes, and where the scripts ask for one (#1952)

- **Source:** the shared Ghidra project (Ghidra 12.2, `scripts/dev/ghidra.ps1 batch` with `decompile` of `0x90c6c0`,
  `0x9f8b30`, `0x9f8d70`, `0x9ee1c0`, `0x9ee5e0`, and `callers` of `0x9ee1c0`, `0x9eb890` and `0x9f8b30`, run
  2026-12-11); `tools/Metaphor.SignatureCheck --bytes <exe> 0x9f8b30 0x50` and a run without options; the compiled
  scripts extracted as in [`choice-routes-2026-12-11.md`](choice-routes-2026-12-11.md) step 2, read with
  `SquirrelScript.Read` (`Metaphor.Features.Field`) and Squirrel 3's opcodes
  ([`squirrel-3-opcodes-2026-12-05.md`](squirrel-3-opcodes-2026-12-05.md)) by a throwaway program, not kept; and
  `tools/Metaphor.CpkExtract list base.cpk <part of a name>` (.NET 9 SDK). Only addresses, argument shapes, function and
  file names, and numbers are kept here; no decompiled output or game text.
- **Saved:** 2026-12-11.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

Addresses are relative to the game module. Script function names and addresses are from
[`squirrel-script-functions-all-2026-11-16.md`](squirrel-script-functions-all-2026-11-16.md) (lines 1143 to 1154).

## The calls

- `MsgRequestSelectID` (`0x90c6c0`) takes three 32-bit arguments `a, b, c` and calls `0x9f8b30(0, a, b, c, -1, 0)`.
- `0x9f8b30` has four callers (`callers 0x9f8b30`): `MsgRequestSelectID` at `0x90c6dd`, `MsgRequestSelectID_Ex`
  (`0x90c6f0`) at `0x90c70a`, `MsgRequestSystemMessageSelectID` (`0x90c980`) at `0x90c99f` and
  `MsgRequestSystemMessageSelectID_Ex` (`0x90c9b0`) at `0x90c9d0`. What the last three pass is not read here.
- `0x9f8b30(kind, a, b, c, e, f)` builds the same option block as `MsgRequestSelectByName` (`0x9f8d70`): the same
  global `[0x2f04978]` reads and writes, the same `fw::StaticArray<app::msg::APP_MSG_SELECT_OPTION,15>` vtable. It then
  calls `0x9ee1c0(a, kind, b, c, f, block)`, where `MsgRequestSelectByName` calls the select window builder `0x9ee5e0`.
- `0x9ee1c0` is called only by `0x9f8b30` (`callers 0x9ee1c0`; one data reference besides). It fills a request whose
  first five 32-bit words are `a, kind, b, a, c`, the MD5 of the empty string after them, and passes it to `0x9eb890`
  with the message manager `[0x2f04960]`.
- `0x9ee5e0` (`SelectWindowRequest`, kind and two label strings) hashes each label (`0x13d6e70`), looks each up in the
  message manager (`0x9e60f0`), and fills its request's first five words with the prompt's first int, the kind, the
  prompt's second int, the prompt's first int again (the choice's, when the kind is 1), and the choice's second int,
  then the prompt label's MD5, and passes it to `0x9eb890` too. `0x9eb890`'s callers are `0x9ee5e0`, `0x9ee1c0`,
  `0x9ee9f0` and `0x9ee3f0`.
- So `MsgRequestSelectID(a, b, c)` puts in the request, where the label route puts what it looked its labels up to,
  `a` as the file and `b` and `c` as the prompt's and the choice's positions. The two ints `0x9e60f0` returns are a
  message file id and a label index ([`corner-advice-report-message-open-static.md`](../findings/corner-advice-report-message-open-static.md));
  the same lookup's pair was the compile id and the position in play
  ([`travel-map-destination-text-static.md`](../findings/travel-map-destination-text-static.md)). That `a` is a
  compile id as the compile hook reports it was not seen in play: `[NEEDS VERIFICATION]`. The scripts pass what
  `MsgOpen` returned, which [`dialogue-window-flag-2026-11-16.md`](dialogue-window-flag-2026-11-16.md) reads as a
  reference-counted message handle.
- `0x9f8b30` starts `48 8B C4 48 89 58 10 48 89 70 18 48 89 78 20 89 48 08 55 41 54 41 55 41 56 41 57 48 8D A8 38 FF
  FF FF 48 81 EC A0 01 00 00 C5 F8 29 70 C8 C5 F8 29 78 B8 45 8B F9 45 8B E0 44 8B EA` in `.ecode` (file offset
  `0x9f8130`); the next instruction reads a global by a relative address, so the pattern stops before it. It is a whole
  function, not a jump stub, and the run without options matched it once.

## The scripts' calls

- The script function `SEL_MSG_ID(a, b, c)`, which every script with the common helpers defines, calls
  `MsgRequestSelectID(a, b, c)` and waits for `MsgCheckEnd`.
- Only `COMMON/field/source/script/npc/npc_0001_002_TOBAKU_01.cnut` calls `SEL_MSG_ID`, all 4 times in its `talk01`,
  each followed by `MsgGetSelectedID`. `talk01` keeps in register 1 the handle `MsgOpen` returned for
  `message/field/npc_0001_002_KING_001_01.msg` (instructions 6 to 9, and the same file on each branch to 41), and the
  calls pass register 1 and two integer constants: `(13, 1)`, `(14, 1)` and `(0, 1)` on three branches of one `if`
  (instructions 147, 153, 159), and `(18, 3)` after the `Lotto_*` window closes (214), whose selection 0, 1 and 2 picks
  100, 500 and 1000.
- No file of that name is in `base.cpk` in any language: `list base.cpk npc_0001_002_KING_001` lists nothing, while
  `list base.cpk KING_001_01` lists `npc_0001_003_KING_001_01.msg` in every language folder. `base.cpk` is the only
  archive in the game folder. The lottery's other script, `npc_TOBAKU.cnut`, names its choices by label
  (`MES_npc_TOBAKU_*` constants, held in `message/field/npc_0003_002_OCEAN_23.msg`). Whether the game ever runs
  `npc_0001_002_TOBAKU_01.cnut`'s `talk01` is `[NEEDS VERIFICATION]`.
