# The quick menu's Story and Tutorials lists keep their rows as the System menu's do; a Memorandum entry's pages share its title's number

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  the live check is our own Reloaded-II mod's message log
- **Sources:** none, see Steps; builds on
  [`battle-item-list-tab-index-static.md`](battle-item-list-tab-index-static.md),
  [`story-list-titles-static.md`](story-list-titles-static.md) and
  [`memorandum-book-id-table-label-hashes.md`](memorandum-book-id-table-label-hashes.md)
- **Functions:**
  - InstantTutorialChoice::vf17 | 0x140e0bc30 | .ecode | Menus | known only | Builds the quick menu's tutorial list per category, as SystemTutorialChoice::vf17 does. | finding

For #1702 and #1087. Three screens the mod didn't know in the by-ear session of 2026-12-05 (run 3):

- `InstantTutorialChoice` (quick menu > tutorials) keeps its rows' tutorial numbers where `SystemTutorialChoice` does:
  the list at `+0x1478`, its count at `+0x1480`, the numbers from `+0x1488`.
- `InstantStoryChoice` (quick menu > story so far) compiles the same titles' file as `SystemStoryChoice`
  (`System_Story_1.msg`, 2650 chars), and its row 2 opened story entry 1. Row n being entry n past the two rows seen
  is `[NEEDS VERIFICATION]`, as it is for the System list.
- `GlossaryChoice` (a Memorandum entry, opened from `GlossaryListChoice`) has no rows (count 0). The entry's text is in
  `Memorandum_Text.msg` (381 messages), labelled `Memorandum_Message_Page_<k>_<p>` for the title labelled
  `Memorandum_Message_Title_<k>`. Whether the screen shows the pages one at a time is `[NEEDS VERIFICATION]`.

## Evidence

1. **Tutorial list builder.** `InstantTutorialChoice::vf17` (RVA `0xe0bc30`) and `SystemTutorialChoice::vf17` (`0xe0c220`)
   decompile line for line the same but for the fill call (`0xe06750` in the System list, a thunk in the quick menu's)
   and two lambda names: each loops categories 0 to 6, skips 6, fills the list at `+0x1478` and tests the count at
   `+0x1480`.
2. **Story list.** The mod's message log of 2026-12-05 run 3 (Debug): at 1162822 ms `compile id=124
   path=EN/message/system/System_Story_1.msg chars=2650` and `id=125 ... System_Story_2.msg`, then at 1162881 ms
   `cursor ... index=1 ... screen=InstantStoryChoice@ope@ui@app count=2`; confirming that row, `tutorial story window
   ... count=2 id=1` at 1163649 ms. `InstantStoryChoice::vf17` (`0xe0bb30`) is protected and builds no readable list.
3. **Memorandum entry.** The same log: `Memorandum_Text.msg` compiles (`chars=164907`) at 628339 ms as the list opens.
   Its 381 labels are all `Memorandum_Message_Page_<k>_<p>`: 269 values of `<k>`, each one of `Memorandum_Title.msg`'s
   273 title numbers (four titles have no pages), with one to five pages each,
   `_01` first. Opening the 53rd row of a tab at 634453 ms: `cursor ... screen=GlossaryChoice@ope@ui@app count=0`;
   no message is resolved by a hooked call between that and leaving.

## Steps

1. Ghidra 12.2 project of this build (`scripts/dev/ghidra.ps1`, repository commit `2ef4a4cc`, 2026-12-05):
   `vtable app::ui::ope::InstantTutorialChoice`, `vtable app::ui::ope::SystemTutorialChoice`,
   `vtable app::ui::ope::InstantStoryChoice`, `vtable app::ui::ope::SystemStoryChoice`, then `decompile` on each class's
   slot 17 and a line diff of the pairs. The section is from the executable's section headers.
2. In the by-ear session's `message-log.txt` (2026-12-05 run 3, Debug), list the `@` labels of the `compile` blocks of
   `Memorandum_Text.msg` and `Memorandum_Title.msg`, and compare the `<k>` of each page label with the title labels.
