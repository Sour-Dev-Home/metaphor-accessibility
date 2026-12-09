# The text language is the global at base+0x27a8c74, 1 to 12 in the order of the game's language-folder table

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`)
- **Sources:** [`voice-setting-leftovers-text-language-and-volume-setter.md`](voice-setting-leftovers-text-language-and-volume-setter.md),
  [`voice-language-values.md`](voice-language-values.md),
  [`title-names-voice-tutorials-static.md`](title-names-voice-tutorials-static.md),
  [`settings-revert-and-language-dialogs-static.md`](settings-revert-and-language-dialogs-static.md)
- **Functions:**
  - TextLanguageGetter | 0x7bbc30 | .ecode | Settings | read | Returns the text language, `base+0x27a8c74`; the only analysed instruction that addresses it. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/TextLanguageRead.cs
  - TextLanguageSetter | 0x7bc6a0 | .ecode | Settings | known only | A jump into `.text1` (`0x8b43fe0`), the language change's first call; that it stores the global is inferred. | finding
  - AppChangeLanguage | 0x7bad70 | .ecode | Settings | known only | Calls the setter, then starts the `appChangeLanguage` task (step `0x7bae10`) that reloads the language's files. | finding
  - LocalisedPath | 0x7be470 | .ecode | Messages and Text | known only | Prefixes a path with a language's folder, a string per language at `0x27a8e80 + n × 0x20`; language 0 gets `/`. | finding
  - SteamTextLanguage | 0x7bcbd0 | .ecode | Settings | known only | The text language for Steam's game language, or 2 when it maps to none. | finding
  - SavedTextLanguage | 0x3dc610 | .ecode | Settings | known only | Returns `base+0x2dff8e0`, the settings block's `+0x30`, which `0x3dcba0` sets when the language task ends. | finding

`base+0x27a8c74` holds the game's text language, and `TextLanguageGetter` (`0x7bbc30`) is its one reader in analysed
code: the font loader, the message-path builders and the Language Selection steps all call it. It is set only through
`appChangeLanguage`, from the Language Selection list or at start-up from the saved settings or Steam's language. Its
values index the game's language-folder table, whose literals are `JP/`, `EN/`, `FR/`, `IT/`, `DE/`, `ES/`, `PT-BR/`,
`RU/`, `KO/`, `ZH-CN/`, `ZH-TW/` and `ES-419/` in that order, so 1 is Japanese, 2 English and 12 Latin American
Spanish. That 2 is English matches game session 1, where it read 2 with English text. The other values are
`[NEEDS VERIFICATION]`: the code that fills the table at run time isn't analysed (see Evidence).

| Value | Folder | Language |
| --- | --- | --- |
| 1 | `JP` | Japanese |
| 2 | `EN` | English (also Steam's fallback) |
| 3 | `FR` | French |
| 4 | `IT` | Italian |
| 5 | `DE` | German |
| 6 | `ES` | Spanish |
| 7 | `PT-BR` | Brazilian Portuguese |
| 8 | `RU` | Russian |
| 9 | `KO` | Korean |
| 10 | `ZH-CN` | Simplified Chinese |
| 11 | `ZH-TW` | Traditional Chinese |
| 12 | `ES-419` | Latin American Spanish |

## Evidence

Addresses are RVAs on the build above.

- **The reader.** `global 0x27a8c74` lists one instruction, the read at `0x7bbc30`, a 6-byte `mov eax,[rip+disp32]`
  then `ret`, the second of four such getters (`0x7bbc20` to `0x7bbc50`, of `0x27a8c7c`, `c74`, `c78` and `c70`). The
  getter has 138 call sites. Among them: `FontDataManager`'s loader (`0x9dad10`) passes its value with each
  `font/font_*.bin` path to `LocalisedPath`; `0x5bd760` passes it to `LocalisedPath` with ten
  `message/event/daily_dinner_*` paths; the
  Language Selection steps (`0x7dccc0`, `0x7dbba0`, `0x7da480`) compare it with the list's choice.
- **The writer.** `0x7bc6a0` is a single `JMP 0x148b43fe0`, into `.text1` (`0x36c5000`, `0x115179c0` long, per
  [`battle-target-cursor-index-static.md`](battle-target-cursor-index-static.md)), which this note doesn't read. That
  it stores the language in `0x27a8c74` is `[NEEDS VERIFICATION]`, inferred: it is the first call of the language
  change, as `0x7bc6d0` (which stores `0x27a8c78`) is of the voice change, and no analysed code writes the global. Its one
  caller is
  `AppChangeLanguage` (`0x7bad70`), which then starts the task `"appChangeLanguage"`, the twin of the
  `appChangeVoiceLanguage` task beside it in the strings. The task's step (`0x7bae10`) reloads data, then hands the
  value to `0x3dcba0`, which stores it in `0x2dff8e0` (the settings block's `+0x30`, which `0x3dcc20` fills from the
  getter when the block is built). `global` finds no write to `0x27a8c74` in analysed code.
- **Who sets it.** `AppChangeLanguage`'s callers: the Language Selection step `0x7dccc0` (state 5, with the list's
  choice, after the `System_Option_99`/`_107` question; #1829's finding) and two more settings steps, `0x7dbba0` and
  `0x7da480`; and the start-up steps `0x732a20`, `0x733140` and `0x7338a0` (the title flow with its `Title_System_*`
  windows). `0x7338a0` passes `SavedTextLanguage` (`0x3dc610`, `0x2dff8e0`) in one state and a value read from loaded
  save data (`0xfa1ca0`) in another; `0x732a20` passes `SteamTextLanguage` (`0x7bcbd0`), which looks Steam's language up
  in a map and returns 2 when it finds none. Which state runs on which start-up, and which `system.sav` record holds the
  value, are `[NEEDS VERIFICATION]`.
- **The values.** `LocalisedPath` (`0x7be470`) takes the language as its third argument and copies the `std::string`
  at `0x27a8e80 + n × 0x20`; for 0 it writes `/`. That table is zero on disk (file offset `0x27a6e80`): it is filled
  at run time, by code not in the analysed functions (`global` of its entries finds only `LocalisedPath`'s reads, and of
  the folder literals none). The literals sit together in `.udata` at `0x181c2a8` to `0x181c2e0`, just after
  `appChangeLanguage` and `appChangeVoiceLanguage`: `JP/`, `EN/`, `FR/`, `IT/`, `DE/`, `ES/`, `PT-BR/`, `RU/`, `KO/`,
  `ZH-CN/`, `ZH-TW/`, `ES-419/`, then Steam's language names (`english`, `french`, ...). Reading the table as these
  twelve in order, from 1, fits three independent checks:
  - `base.cpk` has exactly these twelve language folders (plus `EO`), each with `message/MapName.msg`.
  - The Language Selection and language-task code treats 6 and 12 as the same language (`ES` and `ES-419`) when it
    decides whether the name notice and the name reload apply.
  - The global's value on disk is 1 (file offset `0x27a6c74`) and game session 1 read 2 with English text
    ([`voice-language-values.md`](voice-language-values.md)).
- **What wasn't found.** The subtitle stream choice for the animated movies wasn't traced. The movie subtitles the mod
  speaks come from the event's message file (`<folder>/message/event/e01_001_001.msg`), which `LocalisedPath` places
  in the text language's folder, so the text language is the subtitles' language `[NEEDS VERIFICATION]` (by a run in
  another language).

## Steps

Ghidra 12.2 (`ghidra_12.2_PUBLIC`) with JDK 25.0.5+8, the shared project built by `pwsh scripts/dev/ghidra.ps1 build`
on the build above, Windows 11 x64, 2026-12-09. Each line is one `pwsh scripts/dev/ghidra.ps1 batch` file.

1. `global 0x27a8c74`; `callers 0x7bbc30`; `disasm 0x7bbc30`; `decompile 0x3dcc20`; `callers 0x3dcc20`;
   `decompile 0x7dccc0`.
2. `decompile 0x7bad70`, `0x7bae10`, `0x3b0b80`, `0x3b0ea0`, `0x5bd760`, `0x9dad10`, `0x7bc6d0`; `global 0x27a8c70`,
   `0x27a8c7c`; `callers 0x7bad70`.
3. `decompile 0x7be470`, `0x3dcba0`, `0x732a20`; `callers 0x7bc6a0`; `disasm 0x7bc6a0` (one `JMP`; its target is
   not followed here).
4. `global 0x27a8e80`, `0x27a8e90`, `0x27a8ea0`, `0x27a8eb0`, `0x27a8ec0`.
5. `decompile 0x7bcbd0`, `0x733140`, `0x7338a0`; `global 0x181c2a8`, `0x181c2e0`.
6. `decompile 0x3dc610`, `0xfa1ca0`, `0x7bb0a0`.
7. The exe's bytes, with `xxd`: file offsets `0x27a6c70` (16 bytes), `0x27a6e80` (`0x1c0`) and
   `0x181b0a8` (the folder literals; `.udata` RVAs are file offset plus `0x1200`). The getter's bytes are at file
   offset `0x7bb230`; `tools/Metaphor.SignatureCheck` matches `TextLanguageGetter` once there.
8. `METAPHOR_GAME_EXE=<game exe> dotnet run --project tools/Metaphor.CpkExtract -c Release -- list base.cpk
   MapName.msg`: 13 folders.

Nothing in `.text1`, including the setter's jump target, is relied on; the class and file names are the exe's own; no game text is
quoted.

## In-game check

To settle the `[NEEDS VERIFICATION]` values, with a Debug build: switch the text language (System, Language Selection)
to French, then to Japanese, and watch the `subtitles` line the opening movie writes (`text=French`, `text=Japanese`),
or `base+0x27a8c74` with `session.ps1 inspect` (3, then 1).
