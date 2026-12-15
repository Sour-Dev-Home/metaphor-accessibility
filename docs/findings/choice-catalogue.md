# 2,387 English choices: 1,742 take a route the mod speaks, none is known unvoiced, 645 have no route found

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable; our own Reloaded-II mod reading the running game's memory and hooking its functions
  (the maintainer's local session logs, grep and awk only)
- **Sources:** [`choice-routes-2026-12-11.md`](../raw-sources/choice-routes-2026-12-11.md);
  [`select-by-id-route-2026-12-11.md`](../raw-sources/select-by-id-route-2026-12-11.md);
  [`msg-select-functions-2026-11-16.md`](../raw-sources/msg-select-functions-2026-11-16.md);
  [`select-window-reply-choice-2026-11-20.md`](../raw-sources/select-window-reply-choice-2026-11-20.md);
  [`yes-no-dialog-labels-2026-11-20.md`](../raw-sources/yes-no-dialog-labels-2026-11-20.md);
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md); builds on
  [`event-and-scene-data-static.md`](event-and-scene-data-static.md) and
  [`battle-event-confirm-question-static.md`](battle-event-confirm-question-static.md)
- **Functions:**
  - MsgRequestSelect_Ex | 0x90c770 | .ecode | Messages and Text | known only | Squirrel function: puts up a choice by its labels through MsgRequestSelectByName. | docs/raw-sources/choice-routes-2026-12-11.md; [NEEDS VERIFICATION] section
  - MsgRequestSelectAccessSpot | 0x90c620 | .ecode | Messages and Text | known only | Squirrel function: puts up a choice by its labels through MsgRequestSelectByName. | docs/raw-sources/choice-routes-2026-12-11.md; [NEEDS VERIFICATION] section
  - MsgRequestSystemMessageSelect_Ex | 0x90c9e0 | .ecode | Messages and Text | known only | Squirrel function: puts up a system choice (kind 1) through MsgRequestSelectByName. | docs/raw-sources/choice-routes-2026-12-11.md; [NEEDS VERIFICATION] section
  - MsgRequestSelectID | 0x90c6c0 | .ecode | Messages and Text | known only | Squirrel function: puts up a choice by number through 0x9f8b30, not MsgRequestSelectByName. | docs/raw-sources/choice-routes-2026-12-11.md; [NEEDS VERIFICATION] section
  - MsgRequestSelectById | 0x9f8b30 | .ecode | Messages and Text | hooked | What MsgRequestSelectID calls; calls 0x9ee1c0, not the select window builder 0x9ee5e0; the hook passes its choice on as one by label (#1952). | docs/raw-sources/select-by-id-route-2026-12-11.md; src/Metaphor.Hooks/DialogueHooks.cs

For #1946 (Oracle 9). The catalogue, [`data/choices/choices.json`](../../data/choices/choices.json), lists every choice
message by id, file and option count, with where the scripts and event timelines put it up and which sessions saw it;
[its page](../contributors/reference/choice-catalogue.md) lists the unvoiced and unknown choices, and the tool prints the totals (#1964).
Of 2,387 choices, 801 are named by a script's
choice call and 936 are put up by an event timeline; sessions add 5 more. Every route found is one the mod speaks, so
no choice is known to be unvoiced. 645 have no route found: 466 field messages (NPC talk, mostly), 131 follower talks,
15 system messages and 33 others. The 4 calls that ask for a choice by number, all in one lottery script, have their
own hook since #1952, which passes them on to the label route's features; the catalogue counts them voiced for that.
Not heard in play: the message file that script opens is not in the game's archive, so whether the game ever runs it,
and whether the hook's file number is a compile id, are `[NEEDS VERIFICATION]`
([`select-by-id-route-2026-12-11.md`](../raw-sources/select-by-id-route-2026-12-11.md)).

## Evidence

- **A choice is a `SEL` message.** In the decompiled message files a choice's label line reads `@label SEL 0` (once
  `SEL` alone), its body one option a line, then `<WAIT>`. All 2,387 English choices end so. The yes/no choice
  `System_Choice_YESNO` is one, with its two lines as its two options
  ([`yes-no-dialog-labels-2026-11-20.md`](../raw-sources/yes-no-dialog-labels-2026-11-20.md)). Two choices have an
  option line that starts with `@`, which the reader keeps as an option.
- **Script calls.** Every script choice function that takes labels calls `MsgRequestSelectByName` (`0x9f8d70`), which
  `DialogueChoiceHook` hooks; `MsgRequestSelectID` calls `0x9f8b30` instead, and `MsgSystemConfirm` hands its question
  and `System_Choice_YESNO` to `0xf98170` ([`choice-routes-2026-12-11.md`](../raw-sources/choice-routes-2026-12-11.md)).
  Read with Squirrel 3's opcodes, 602 choices are passed as a constant straight to one of these, and 199 more only
  through script functions that pass their own parameter on (`SEL_MSG`, `SEL_MSG_CAN`, `GoToPoint` and two others).
  `MsgRequestSelectID` is called by `SEL_MSG_ID` only, and that 4 times; its request holds a file and two positions
  where the label route's holds what its labels look up to, and `DialogueChoiceByIdHook` hooks `0x9f8b30`
  ([`select-by-id-route-2026-12-11.md`](../raw-sources/select-by-id-route-2026-12-11.md)). 165 choices with no call site are string
  constants in a script, reaching a call through a variable or a table, which a static read doesn't follow.
- **Event timelines.** A `Msg_` command whose data word `+0x00` has bit `0x2` set puts up a choice: its line index
  (`+0x04`) is the prompt and the 16-bit word at `+0x08` the choice. 897 of the 17,391 `Msg_` commands
  ([`event-and-scene-data-static.md`](event-and-scene-data-static.md)) have the bit. What the other bits and words do
  is `[NEEDS VERIFICATION]`. In `e01_004_001` the command reads prompt 2, choice 3: the labels `MES_e01_004_001_002` and
  `_003` that the select window hook logged for Gallica's first reply choice
  ([`select-window-reply-choice-2026-11-20.md`](../raw-sources/select-window-reply-choice-2026-11-20.md)), and 9 of the
  11 choices sessions saw on that route have such a command (step 4). Daily events keep lines in variant files
  (`d02_001_000_003.msg` holds `MES_d02_001_000_003_003`) while their timeline names `MES_d02_001_000_003`; each variant
  is listed, as which one shows is `[NEEDS VERIFICATION]`. 8 choice commands name a line no file declares.
- **Sessions.** In 28 sessions with a choice record, every window no script opened was either of kind 0, on
  `CommonTalkChoice`, or the yes/no, on `YesNoChoiceSample`
  ([`choice-routes-2026-12-11.md`](../raw-sources/choice-routes-2026-12-11.md)). 33 choices were seen; of the 22 the
  scripts opened, 19 have a script call site. Three NPC talk choices (`MES_npc_0001_001_KING_*`) were opened by the
  scripts but appear in no script's constants, so NPC talk labels are not literals in the `.cnut` files; where they come
  from is `[NEEDS VERIFICATION]`.
- **Status.** A route counts as spoken when the feature that speaks it is declared in `src/` and the screen it shows
  on is voiced in the [screen census](../contributors/reference/screen-census.md): `DialogueChoices` for the scripts'
  choices, `SelectWindowChoices` on `CommonTalkChoice` for kind 0 windows, `YesNoDialogFocus` on `YesNoChoiceSample`
  for the yes/no. That every kind 0 window no script opened is a reply choice rests on these sessions' 30 samples. A
  spoken route says the options; whether every prompt is said too is not checked here (the confirm's question is
  [#1578](battle-event-confirm-question-static.md)'s).

## Steps

1. Game exe SHA-256 checked against the build above; `extracted/game-build.txt` names it.
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk .cnut` and `list base.cpk .EVT`
   (.NET 9 SDK, `METAPHOR_GAME_EXE` set), then `extract base.cpk <paths> --out extracted/scripts` and `--out
   extracted/events`, 300 and 200 paths a call: 783 EVTs, and every script but the 11 language folders'
   `ui/script/ui_la.cnut` (2,180 of 2,191).
3. `dotnet run --project tools/Metaphor.ChoiceCatalogue -- --messages extracted/msg108/EN --scripts extracted/scripts
   --events extracted/events --sessions <sessions folder>`, over the English decompiled message files Oracle 7 reads
   ([`key-prompt-catalogue.md`](key-prompt-catalogue.md)). It prints `2180 scripts, 801 choices named at a call; 897
   event choice commands, 936 choices put up by one`, then `2387 choices: 1742 voiced, 0 unvoiced, 645 unknown`.
4. In `data/choices/choices.json`, the choices whose `seen` holds `replyWindow` (11) and those of them with a non-empty
   `events` (9); likewise `scriptSelect` (22) and a non-empty `scripts` (19), with grep.
5. The Ghidra and session-log steps are the raw source's.
