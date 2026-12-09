# The mod's player-facing text: what is ours and what is the game's

An inventory for #962. [ADR 0025](../../adr/0025-mod-text-in-string-tables-following-the-game-language.md) proposes
what to do with it. First taken by hand on 2026-11-24 (`30ca116f`); retaken on 2026-12-09 on `main` at `17c69898` with
the lister below, which replaces the hand counts.

Every line the mod says in its own words is an English literal or interpolated string beside the logic: there is no
strings class, `.resx` or other seam. Lines that are the game's own text already follow the game's language, because
the mod reads them from the compiled message files the game loads, by label, hash or serial, with the language folder
(`EN/message/...`) stripped (`MessageSerials.FromMessageFolder`).

## How to retake it

`ModStrings` in `tests/Metaphor.Architecture.Tests/` parses every `.cs` file under `src/` with Roslyn (syntax only, no
preprocessor symbols; `src/` has no `#if DEBUG` since ADR 0034, so dev-mode code counts too) and sorts each string
literal, interpolation or concatenation (counted once, holes shown as `{expression}`) into one kind. Its rules and
their limits are in `ModStrings.cs`; `ModStringsTests` pins them on planted snippets and on the real source.

```sh
MOD_STRINGS_TSV=artifacts/mod-strings.tsv dotnet test tests/Metaphor.Architecture.Tests --filter ModStringsTests
tail -n +2 artifacts/mod-strings.tsv | cut -f1,4 | sort | uniq -c
```

The TSV has one row per string: project, file, line, kind, text. It covers `src/` only; the installer exe and
`scripts/player/` (about 50 spoken and printed install messages in the 2026-11-24 count) are not scanned.

| Kind | What it is |
|---|---|
| Sentence | text with a space or a placeholder, starting with a capital or a placeholder: a line or template in the mod's words |
| Word | one capitalised word ("Chest", "Party"): a candidate for a label the game already has |
| Setting | a `[SettingKey]` setting's spoken name or description |
| Fragment | the same as Sentence but starting in lower case: spoken glue (", and ", "the protagonist") or a diagnostic in the "area: message" style; the syntax can't tell which |
| Compare | a capitalised word or sentence the code matches other text against (`==`, a case label, `StartsWith`) |
| Log | a log call's text, an exception's message or a `ToString` |

Everything else (keys, paths, formats, PascalCase names, button letters such as "LB", lower-case single words) is
`Other` and not counted below. The heuristic errs both ways: lower-case stand-ins such as `GameTerms`' "item" are missed,
and some Sentences are diagnostics passed through a helper the lister doesn't know as a log (dev checks such as
`RoundTripCheck.cs`; not counted). A literal inside another string's placeholder counts only as part of that string, so
`$"{(full ? "Full" : "Brief")}, saved."` is one Sentence and its two words aren't Words.

## Counts on 2026-12-09

| Project | Sentence | Word | Setting | Fragment | Compare | Log |
|---|---:|---:|---:|---:|---:|---:|
| `Metaphor.Core` | 124 | 108 | 20 | 166 | 3 | 223 |
| `Metaphor.Features.Battle` | 88 | 22 | 86 | 39 | 1 | 31 |
| `Metaphor.Features.Dialogue` | 32 | 1 | 36 | 3 | 0 | 0 |
| `Metaphor.Features.Field` | 175 | 14 | 124 | 49 | 0 | 124 |
| `Metaphor.Features.Menus` | 241 | 91 | 176 | 94 | 5 | 4 |
| `Metaphor.Features.Updates` | 1 | 0 | 2 | 0 | 0 | 5 |
| `Metaphor.Hooks` | 2 | 0 | 0 | 67 | 0 | 61 |
| `Metaphor.Composition` | 0 | 0 | 0 | 0 | 0 | 0 |
| **Total** | **663** | **236** | **444** | **418** | **9** | **448** |

The 444 Setting strings are the name and description of 222 `[SettingKey]` settings;
`docs/players/reference/settings.md` is generated from them. The two Hooks Sentences are a thread's name and Prism's
start-failure message.

## Which could come from the game

- **Words (236):** mostly names the game shows itself: screens and menus ("Settings", "Party", "Memorandum",
  "Tactics", "Synthesis", "Equipment", "Calendar", "Archetype", "Skill", "Item"), battle words ("Enemy", "Victory",
  "Turn", "Weak") and field kinds ("Chest", "Door", "Exit", "Enemy"). Each is a candidate for a game label once one is
  pinned. The ordinals "First" to "Tenth" (`HitWords.cs`) and key names (`BindingNames.cs`, `GamePrompts.cs`) are the
  mod's own unless the game's key-config screen has them.
- **Sentences (663) and Settings (444):** the mod's own. The game has no words for the mod's settings, sonar, tips or
  positions. Most field and battle lines wrap a game name in mod English ("Guiding to {name}", "{name} is stunned",
  "{name}, {n} steps {direction}"), so they need whole-sentence templates, not translated fragments.
- **Fragments (418):** mostly diagnostics that stay English; the spoken ones are glue joined in code (", ", " and ",
  "the protagonist" in `DescriptionText.cs`), which a template replaces.
- **Compares (9):** none matches displayed English. Eight match message-label groups (`ItemFocus.cs`: `"Scenario"`,
  `"Insects"`, `"Follower"`, `"Info"`; `PartyFocus.cs`: `"Text"`) or binding names (`BindingNames.cs`: `"Button"`,
  `"Buttons"`, `"Key"`), which don't change with the language. `EnemyAffinities.cs` compares a name with the mod's own stand-in
  `"Enemy"`, so a translated stand-in needs the comparison to use the same table entry.

English grammar is built into code in a few places: a plural (`MapCursor.cs`, "step" or "steps"), ordinals
(`HitWords.cs`), word order ("{n} of {total}", "{name}, {n} steps {direction}") and lists joined with ", " and " and "
(`ActionLines.cs`, `BindingNames.cs`, `GameKeyUses.cs`).

## Already the game's text

Message-window lines, speaker names (`CharaName.msg` through `CharaID.bin`), item, skill, class, enemy, quest, mission
and map names, battle banners, tutorial pages and most menu rows (read from the game's own resolve calls). The decoders
are in `src/Metaphor.Core/Messages/` (`MessageLibrary`, `MessageSerials`, `GameNames`, `GameTerms`) and fed by the hook
layer's message listeners.

## What the mod knows of the language

Only the voice language (`GameVoiceLanguage` in `src/Metaphor.Core/Settings/VoiceLanguage.cs`, read by
`src/Metaphor.Hooks/VoiceLanguageRead.cs`). The text language is not read: #1178 tracks it, and its candidate global
`base+0x27a8c74` is `[NEEDS VERIFICATION]` ([values](../../findings/voice-language-values.md),
[what was tried](../../findings/voice-setting-leftovers-text-language-and-volume-setter.md)). Nothing reads the Steam
language.

## Tests

About 420 test assertions compared English text in the 2026-11-24 count (`Metaphor.Core.Tests` 186,
`Metaphor.Features.Menus.Tests` 121, `Metaphor.Features.Field.Tests` 59, `Metaphor.Features.Battle.Tests` 30, others
fewer), plus the Pester tests of the install scripts; not retaken. No snapshot files hold spoken text.
