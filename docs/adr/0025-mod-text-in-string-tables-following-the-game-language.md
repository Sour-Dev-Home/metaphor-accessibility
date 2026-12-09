---
status: proposed
---

# The mod's own words live in one string table per language, picked by the game's text language

Proposed for #962 (2026-11-24, redrafted 2026-12-09 with the maintainer's choices from #962); nothing beyond English
is built until the maintainer accepts it.

The mod speaks the game's own text wherever the game has a word for it, and keeps its own words in string tables, one
per language, chosen by the language the game shows its text in. The
[inventory](../contributors/reference/mod-strings-inventory.md) (retaken 2026-12-09 by a lister in the architecture
tests) counts about 660 sentences, 240 single words and the names and descriptions of 222 settings, all English
literals in code, and finds that the game's own text already follows its language.

- **Game words first.** A line that names something the game names (a screen, an item, "Chest", "Party") takes the
  game's message by label, as the game's text does today. A mod word is only for what the game never says. The
  inventory's Words are the list to check against the game's message files.
- **Tables:** one JSON file per language, `src/Metaphor.Core/Strings/<language>.json`, embedded in the assembly: a
  flat map from a stable key (`field.guidingTo`) to a whole sentence with named placeholders (`"Guiding to {name}"`).
  English is the source and the fallback for a missing key. No new dependency and no satellite assemblies, which
  Reloaded-II's load context would have to find (`[NEEDS VERIFICATION]` if `.resx` is reconsidered).
- **Grammar** stays in the table: whole sentences, never fragments joined in code; a plural is a key per CLDR plural
  category (`one`, `other`, and `few` or `many` where a language has them), picked by a small rule per language;
  ordinals and lists are keys too. A comparison with the mod's own word (`EnemyAffinities.cs`' "Enemy" stand-in) reads
  the same table entry.
- **Language:** the game's text language only, read in memory behind the build check as the voice language is
  (`src/Metaphor.Hooks/VoiceLanguageRead.cs`). No setting overrides it. Its global and values are
  `[NEEDS VERIFICATION]`: the candidate `base+0x27a8c74` ([values](../findings/voice-language-values.md)) needs a
  static pin and a run in a second text language (#1178). Until it is read, and for any unknown value, the mod speaks
  English.
- **First second language:** Spanish. An agent drafts the table; the maintainer checks it by ear in Spanish, and a
  Spanish-speaking player checks it too.
- **Checks:** a test fails when a language's table lacks an English key's placeholders, has keys English doesn't, or a
  source file speaks a literal outside the table (after the move; the inventory's lister is the start of that test).
  Tests keep asserting English by fixing the language.
- **Stays English for now:** log lines and exception messages, the installer and `scripts/player/` (later, by Windows
  display language) and player docs. The settings reference is generated from the English table.
- **When:** after v0.1.0 (#962, 2026-12-01); feature by feature, each with its tests.

## Considered options

- **`.resx` and `ResourceManager`:** .NET's standard, culture fallback built in, but satellite assemblies under
  Reloaded-II and a binary-ish format translators edit through tools.
- **gettext `.po`:** the best translator tooling, but needs a parser dependency (ground rule 3, ADR 0005's pinning).
  Set aside by the maintainer on #962 (2026-11-24).
- **A setting to pick the language:** set aside on #962 (2026-11-24); one language source keeps the mod and the game
  in step.
- **Machine translation at run time:** no; it needs a network (architecture rule 3) or a large model.

## Consequences

About 1,100 strings move to keys (the sentences and setting text; the 240 words go to game labels where the game has
them, to keys where it doesn't), feature by feature, each with its tests; until
then English literals and table keys live side by side. Each new language is a table plus a by-ear pass by a speaker of
it. Which languages the game ships, and their folder names beside `EN`, are `[NEEDS VERIFICATION]` from an install's
archive listing.

Open for the maintainer: accepting this ADR; whether players may send further languages by PR, and who checks them;
whether the settings reference gets a page per language; and whether the installer and `scripts/player/` follow the
game's language or Windows'.
