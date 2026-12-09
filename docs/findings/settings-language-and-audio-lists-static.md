# The Settings language and audio-device lists move a shared cursor their own update reads, at +0x28

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory (existing session logs, re-read)
- **Sources:** [`settings-language-and-audio-lists-sessions-2026-11-21-to-12-01.md`](../raw-sources/settings-language-and-audio-lists-sessions-2026-11-21-to-12-01.md),
  [`settings-page-names-sessions-2026-11-24-to-30.md`](../raw-sources/settings-page-names-sessions-2026-11-24-to-30.md),
  [`difficulty-select-shared-cursor.md`](difficulty-select-shared-cursor.md)
- **Functions:**
  - CampLanguageSelectUpdate | 0xf480b0 | .ecode | Settings | hooked | `UUIC_Common_CampLanguageSelect::vf13`, the text-language list's update; passes `[this+0x28]` to the input reader. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/ScreenClassHooks.cs
  - CampAudioSelectUpdate | 0xf45770 | .ecode | Settings | hooked | `UUIC_Common_CampAudioSelectPc::vf13`, the audio-device list's update; passes `[this+0x28]` to the input reader. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/ScreenClassHooks.cs

The System page's text-language list and the Sound page's audio-device list (#561) are, like New Game's difficulty
list, UI classes that aren't choices: each update hands the `CursorManager` at its `+0x28` to the input reader
`0xe9acc0`, so their moves reach the menu cursor hook, but with no screen class (`screen=?`), and the mod drops them.
Hooking each update to record the list as its manager's owner names them, as `DifficultySelectUpdate` does. Their
items' names aren't readable yet.

## Evidence

- **Who reads input that way.** `callers 0xe9acc0` (the difficulty list's input reader,
  [`difficulty-select-shared-cursor.md`](difficulty-select-shared-cursor.md)) lists
  `UUIC_Common_CampAudioSelectPc::vf13` (`0xf45770`, call at `0xf45864`) and `UUIC_Common_CampLanguageSelect::vf13`
  (`0xf480b0`, call at `0xf481a4`) among its callers, beside the difficulty list's and the title's language and voice
  lists. In both, `this` is kept in `rsi` from the entry (`mov rsi, rcx`) and the call's first argument is
  `mov rbx, [rsi+0x28]` then `mov rcx, rbx`, as in the difficulty list. That `0x28` holds the same manager the cursor
  hook logs is `[NEEDS VERIFICATION]` in a run, as it was settled for the difficulty list.
- **The language list's moves are logged.** In the 2026-11-23 session, after `System_Option_95` resolved, a `count=12`
  manager of class `0x22045e8` logged `screen=?` and stepped 1 to 11 and back to 0 on each down press (raw source).
  The 2026-12-01c session logged it the same way. The 2026-11-21 session named both lists `SingleChoiceBase`, on an
  older mod build; no move was made in either there.
- **Headings.** Each list resolves its heading just before its first cursor record: `System_Option_95` for the
  language list, `System_message_PC_32` for the audio list (raw source). The Brightness screen resolves
  `System_Option_85`, its instruction, as it opens
  ([`settings-page-names-sessions-2026-11-24-to-30.md`](../raw-sources/settings-page-names-sessions-2026-11-24-to-30.md)).
- **Names.** The list items' text isn't in the session's text panes or in the English message files; the language list's
  index is compared with the current language's id in `0x7dccc0` (the System page's language step, #562's finding),
  and the audio list holds the PC's devices. Which language each index is, and how many rows the audio list has on another PC, are
  `[NEEDS VERIFICATION]`.
- **Class names.** The exe's type descriptors name the classes `.?AVUUIC_Common_CampLanguageSelect@ui@app@@`
  (`0x2bc23d0`) and `.?AVUUIC_Common_CampAudioSelectPc@ui@app@@` (`0x2bc2410`), in `.debug`, so the run-time type
  reader names them `UUIC_Common_CampLanguageSelect@ui@app` and `UUIC_Common_CampAudioSelectPc@ui@app`, as it names the
  difficulty list.
- **When the owner is recorded.** The hook records the owner on every call, before the update's state switch on
  `[this+0x18]`. Whether the update also runs while the list is closed, so that a stale `+0x28` could name another
  screen's reused manager, is `[NEEDS VERIFICATION]` (by ear: the System and Sound pages still speak after the lists
  close).
- **Signatures.** The two updates are the same code but for jump distances, so each pattern keeps its own
  (`0x217`/`0x22e`/`0x21d` against `0x227`/`0x23e`/`0x22d`); each matches once on disk
  (`tools/Metaphor.SignatureCheck/settings-list-probes.json`). Not yet checked in memory.

## In-game checks

With `settingsSubLists` on, from the title menu's Settings:

1. System page, Language Selection: expect its heading and "1 of 12"; press down to the end and once more: "1 of 12"
   again. Back out with B; note the language each position shows on screen.
2. Sound page, Audio Output: expect its heading and "1 of n"; move and back out.
3. Graphics page, Screen Brightness: expect its instruction after the level or position.
4. After each list closes, move on its page: the rows still say their names (no stale owner).

## Steps

1. Ghidra 12.2, the shared project ([`query-the-ghidra-project.md`](../contributors/how-to/query-the-ghidra-project.md)):
   `callers 0xe9acc0`; `disasm 0xf480b0`; `disasm 0xf45770`; `vtable app::ui::UUIC_Common_CampLanguageSelect`;
   `vtable app::ui::UUIC_Common_CampAudioSelectPc`.
2. The first 96 bytes of each function, read from `METAPHOR.exe` by a Python 3.12 script (standard library only) run
   outside the repository, to write the patterns; then
   `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --probes "$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/settings-list-probes.json`:
   `ok CampLanguageSelectUpdate: 1 match at 0xf476b0 (rva 0xf480b0)`, `ok CampAudioSelectUpdate: 1 match at 0xf44d70
   (rva 0xf45770)`.
3. The session logs, as the raw source says.
