# The Story list's titles are the story titles' file in order, named by the story table

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline, as
  [`tutorial-table-maps-numbers-to-labels.md`](tutorial-table-maps-numbers-to-labels.md) did; the live check is our own
  Reloaded-II mod's message log.
- **Sources:** none, see Steps
- **Functions:** none

For #1454: the System menu's Story list is the choice `SystemStoryChoice@ope@ui@app`. Opening it compiles
`EN/message/system/System_Story_1.msg` (46 titles) and `System_Story_2.msg` (91 pages) just before its first cursor,
and no `GetMessageBySerial` call names a title. The game's story table, `COMMON/ui/story/StoryID.bin`, lists 46
entries; entry n's title label is message n of `System_Story_1.msg`, so a row's title is the titles' file's message at
the row's position, if the list's rows are the table's first entries in order. That last step is
`[NEEDS VERIFICATION]`: the run saw count 42 and read no row numbers from the choice.

## Evidence

1. **Screen and files.** The mod's message log of the by-ear session of 2026-12-03 (Debug, mod `c793b913`) at 1641945
   ms: `compile id=111 path=EN/message/system/System_Story_1.msg chars=2650`, then `id=112 ... System_Story_2.msg`,
   then at 1641989 ms `cursor ... index=41 top=7 row=34 ... screen=SystemStoryChoice@ope@ui@app count=42`. No
   `resolve` record falls between the list's open and its close at 1644750 ms.
2. **Table layout.** `STORY`, a 32-bit count at `+0x8` (46), then 46 entries of `0x60` bytes from `+0x10`
   (`0x10 + 46 × 0x60` = 4,432, the file's size). An entry: a 32-bit field (values such as `0x1165`, perhaps a story
   flag `[NEEDS VERIFICATION]`), 4 zero bytes, the title label's MD5 at `+0x8`, then four `0x12`-byte page slots from
   `+0x18`, each a label MD5 and a 16-bit number (1 to 91, `0xffff` when unused; an image, by
   `COMMON/ui/texture/story_img.apk` `[NEEDS VERIFICATION]`). An unused slot holds the MD5 of the empty string.
3. **The hashes are labels, in file order.** Every title hash is the MD5 of a `Story_Title_` label of
   `System_Story_1.msg`, and entry n's is that file's message n for all 46; every used page slot names a
   `Story_Page_` label of `System_Story_2.msg` (one to three pages an entry). The labels' numbers aren't the order:
   `_41` comes fifth. `COMMON/event/Story.dat` lists `Story_001 = 0` to `Story_046 = 45` in the same order.
4. **The exe holds no `Story_Title` or `Story_Page` string**, so the labels come from the table, not code.

## Steps

Python 3.12.10 and the repository's `tools/Metaphor.CpkExtract` (this commit), on 2026-12-04:

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk` and kept the names containing `story`;
   extracted `COMMON/ui/story/StoryID.bin`, `COMMON/event/Story.dat` and the two English story message files to the
   git-ignored `extracted/` folder.
2. A throwaway script (not committed) hashed every `@label` of the two files with MD5 (UTF-8) and decoded each table
   entry against them, comparing entry n's title with the file's message n.
3. Searched the exe's bytes for `Story_Title` and `Story_Page`: no match.

The only game text quoted is the first title, `Story_Title_01`'s "Death of a King" (message 0 of the English
`System_Story_1.msg`), as the code's and the player docs' example; the extracted copies stay out of git.

## Capture steps for the pop-up (not built)

Superseded: the pop-up is `UUIC_Common_Story`, read from its update
([story-popup-window-static.md](story-popup-window-static.md)).

How an entry's pop-up opens, and which page it shows, isn't known. In a Debug session with the message log on, open
System > Story, move to an entry, open it, turn its pages, close it, and press the mark key at each step. In the log,
look for: the `cursor` lines of `SystemStoryChoice` (does the index stay, and does a second choice or `count` appear
while the pop-up is up); any `compile` or `resolve` between the open and the close (the pages' text arriving another
way); `ui-anim` lines of `Main@story@system@camp@layout@ui@app` or `Line@story...` (the pop-up's layout opening); and
any `input` press that opens or turns a page.
