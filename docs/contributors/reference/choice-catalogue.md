# Choice catalogue

Every choice message in game build 548ddc95's EN message files, where the
scripts and event timelines put it up, and whether the mod speaks it (#1946). Ids, counts and file names
only; the full list is [`data/choices/choices.json`](../../../data/choices/choices.json). Do not edit by hand;
regenerate both from the repository root, from the game's files (extracted with `Metaphor.CpkExtract`):

```sh
dotnet run --project tools/Metaphor.ChoiceCatalogue -- --messages <EN message folder> --scripts <.cnut folder> --events <.EVT folder> [--sessions <sessions folder>]
```

or, after a change to the mod, with no game files, from the committed catalogue:

```sh
dotnet run --project tools/Metaphor.ChoiceCatalogue -- --page
```

A test (`ChoiceCatalogueTests`) fails when a status here or in the catalogue no longer matches the mod.
Without `--sessions`, the sessions seen are kept as they were. How each part is read, and on what evidence,
is [the finding](../../findings/choice-catalogue.md).

## Routes

| Route | Feature that speaks it | Screen | Spoken now |
| --- | --- | --- | --- |
| ScriptSelect | `DialogueChoices` | none | yes |
| ReplyWindow | `SelectWindowChoices` | `CommonTalkChoice@ope@ui@app` | yes |
| YesNo | `YesNoDialogFocus` | `YesNoChoiceSample@ope@ui@app` | yes |
| OtherWindow | none | none | no |

- **voiced**: a route it takes is spoken now.
- **unvoiced**: it takes routes, and none is spoken.
- **unknown**: no script names it at a call, no event timeline puts it up, and no session saw it.

## Totals

2387 choices: 1742 voiced, 0 unvoiced, 645 unknown.
- ScriptSelect: 804 choices.
- ReplyWindow: 938 choices.
- YesNo: 1 choices.
- OtherWindow: 0 choices.
- Named by a script at a call: 801; put up by an event timeline: 936; held as a script constant only: 165.
- Sessions counted: 28; 33 choices seen in one or more.
- Calls that ask for a choice by number (`MsgRequestSelectID`), which name no choice, so no choice above counts them: 4, in `COMMON/field/source/script/npc/npc_0001_002_TOBAKU_01.cnut`: Voiced.
- Event choice commands whose choice line has no message in its scene's file: 8.

## Unvoiced
None.

## Unknown, by message folder

| Folder | Unknown | Held as a script constant | Of all choices there |
| --- | --- | --- | --- |
| `message` | 5 | 2 | 12 |
| `message/event` | 14 | 0 | 266 |
| `message/event/daily` | 5 | 0 | 176 |
| `message/event/follower` | 131 | 99 | 732 |
| `message/event/quest` | 1 | 0 | 58 |
| `message/field` | 466 | 63 | 1097 |
| `message/system` | 15 | 1 | 19 |
| `message/ui` | 8 | 0 | 24 |
