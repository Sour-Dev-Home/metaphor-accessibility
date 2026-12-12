# Which calls put up a choice, and what play sessions logged for them (#1946)

- **Source:** the shared Ghidra project (Ghidra 12.2, `scripts/dev/ghidra.ps1 disasm <rva>`, run 2026-12-11 on the
  project pool of #1945); the maintainer's local play-session logs under the sessions folder (38 `message-log.txt`
  files, 2026-11-21 to 2026-12-09, Debug and release builds of the mod), read with grep and awk; and the community tools
  listed in [`modding-tools-survey-2026-11-13.md`](modding-tools-survey-2026-11-13.md). The logs hold game text, so they
  stay local; only record types, kinds, labels, screen classes and counts are kept here.
- **Saved:** 2026-12-11.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

Addresses are relative to the game module. Script function addresses are from
[`squirrel-script-functions-all-2026-11-16.md`](squirrel-script-functions-all-2026-11-16.md).

## Existing tools (rule 3)

- The survey lists no tool that lists a game's choices. NutCracker-Metaphor decompiles `.cnut` roughly, has no
  licence shown and isn't maintained ("I don't plan on maintaining this", survey), so it isn't used. MF.Toolkit edits
  messages and compiles Squirrel, but doesn't list choices. Atlus Script Tools doesn't list the game.
- The repository already reads everything needed: `SquirrelScript` (`Metaphor.Features.Field`) for `.cnut`,
  `EvtTimeline` (`tools/Metaphor.ScriptTable`) for `.EVT`, and the decompiled message files Oracle 7
  (`tools/Metaphor.PromptCatalogue`) reads.

## What each script choice function calls

From `disasm` of each function, its first call or jump:

| Script function | Address | Calls |
|---|---|---|
| `MsgRequestSelect` | `0x90c5d0` | `JMP 0xa05f510` (`.text1`), which calls `0x9f8d70` ([`msg-select-functions-2026-11-16.md`](msg-select-functions-2026-11-16.md)) |
| `MsgRequestSelectAccessSpot` | `0x90c620` | `CALL 0x9f8d70` at `0x90c666` |
| `MsgRequestSelectAccessSpot_Ex` | `0x90c670` | `CALL 0x9f8d70` at `0x90c6b5` |
| `MsgRequestSelect_CancelExit` | `0x90c720` | `CALL 0x9f8d70` at `0x90c761` |
| `MsgRequestSelect_Ex` | `0x90c770` | `CALL 0x9f8d70` at `0x90c7b0` |
| `MsgRequestSelect_Shop` | `0x90c7c0` | `CALL 0x9f8d70` at `0x90c808` |
| `MsgRequestSystemMessageSelect` | `0x90c930` | `CALL 0x9f8d70` at `0x90c976` |
| `MsgRequestSystemMessageSelect_Ex` | `0x90c9e0` | `CALL 0x9f8d70` at `0x90ca24`, kind 1 (`MOV ECX,0x1` at `0x90ca00`) |
| `MsgRequestSelectID` | `0x90c6c0` | `CALL 0x9f8b30` at `0x90c6dd` |
| `MsgSystemConfirm` | `0x90cc70` | `CALL 0x8fe9c0`, then `CALL 0xf98170` at `0x90cc9c` |

`0x9f8d70` is `MsgRequestSelectByName`, which the mod hooks (`DialogueChoiceHook`); it calls the select window
builder `0x9ee5e0` at `0x9f8fa7` (`callers 0x9ee5e0`). `0x9f8b30` calls `0x2219d0` and `0x9ee1c0`, and `0x9ee1c0`
calls `0x9f1880`, `0x9e1710` and `0x9eb890`: neither reaches `0x9f8d70` or `0x9ee5e0` directly. Whether a deeper call
does is `[NEEDS VERIFICATION]`. The `MsgRequestSelectID_Ex`, `MsgRequestSystemMessageSelectID` and `_Ex` names no
script holds.

## What the session logs recorded

Over the 38 logs: 108 `select` records (the scripts' choice hook: 104 of kind 0, 4 of kind 1) and 345 `select-window`
records (132 of kind 0, 213 of kind 1). Each `select-window` paired with the next `cursor` record's `screen=`:

| Opened by | Kind | Choice | Screen class | Count |
|---|---|---|---|---|
| no script (no `select` before it) | 1 | `System_Choice_YESNO` | `YesNoChoiceSample@ope@ui@app` | 208 |
| no script | 0 | event labels (`MES_e…`) | `CommonTalkChoice@ope@ui@app` | 30 |
| a script (a `select` since the last window) | 0 | any label | `CommonTalkChoice@ope@ui@app` | 101 |
| a script | 0 | `MES_h_dng_start_00_002` | `BTL_OrderTop@ope@ui@app` | 1 |
| a script | 1 | `System_Choice_YESNO` | `YesNoChoiceSample@ope@ui@app` | 5 |

No `select-window` record of a kind other than 0 or 1, and none of kind 1 with another choice, was logged.
