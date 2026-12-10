# 49 English messages carry a button placeholder, all `PAD_ICON`; the PC tutorial table shows 40 of them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline, as
  [`tutorial-table-maps-numbers-to-labels.md`](tutorial-table-maps-numbers-to-labels.md) did
- **Sources:** none, see Steps
- **Functions:** none

For #1918: 49 messages in the English message files hold 63 `<PAD_ICON n>` tags, the only tag of the 33 in the files
that draws a button or key ([`pad-icon-glyph-tables-static.md`](pad-icon-glyph-tables-static.md)). The catalogue,
[`data/prompts/key-prompts.json`](../../data/prompts/key-prompts.json), lists each by file, id and placeholder, no text.
40 are pages of the PC tutorial table (`TutorialIDPC.bin`), which the mod speaks through `TutorialPopups`; 5 are pages
whose `_PC` id the table lists instead, so PC players don't see them `[NEEDS VERIFICATION]`; 4 have no route the mod
speaks: two title-screen messages and one tutorial page, in both forms, that the table doesn't list.

## Evidence

The tool's summary counts every tag name in the files (33 names; `PAD_ICON` 63 times). The numbers used on PC tutorial
pages are 0, 1, 2, 5 to 15; 16 and 18 appear only in messages the table doesn't list. How the mod names each, for the
pad and the keyboard with default and swapped bindings, is `KeyPromptCatalogueTests`: after keyboard input every number
says "key" (#109), and on the pad 11, 16 and 18 say "button"
([`pad-icon-number-is-a-default-button.md`](pad-icon-number-is-a-default-button.md)).

## Steps

1. Game exe SHA-256 checked against the build above (`sha256sum`); `extracted/game-build.txt` names it.
2. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/ui/tutorial/TutorialIDPC.bin --out extracted/tutorial` (.NET 9 SDK, `METAPHOR_GAME_EXE` set).
3. `dotnet run --project tools/Metaphor.PromptCatalogue -c Release -v q -- --messages extracted/msg108/EN --tutorials
   extracted/tutorial/COMMON/ui/tutorial/TutorialIDPC.bin`, over the English decompiled message files that
   [`archetype-affinities-and-study-prerequisites-tables.md`](archetype-affinities-and-study-prerequisites-tables.md)
   also reads. It matches a label to a page by the label's MD5, as `TutorialTable` does.
