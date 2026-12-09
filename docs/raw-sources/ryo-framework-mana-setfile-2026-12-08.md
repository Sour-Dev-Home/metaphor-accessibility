# Ryo Framework hooks CRI Mana's `criManaPlayer_SetFile` in Metaphor, and nothing else of the movie player

- **Source:** <https://github.com/RyoTune/Ryo>, commit `1d661e153ad46efa0707379bd9fd61255f357a2c` (the default
  branch's head on 2026-12-08, `gh api repos/RyoTune/Ryo/commits/HEAD`). Files read with `gh api .../contents`:
  `Ryo.Reloaded/CRI/Mana/CriManaPatterns.cs`, `Ryo.Interfaces/Functions/CriManaFunctions.cs`,
  `Ryo.Reloaded/Movies/MovieService.cs`; found with GitHub code search for `criManaPlayer` in the repository.
- **Saved:** 2026-12-08.
- **Licence:** "General Mod License" (see [the tools survey](modding-tools-survey-2026-11-13.md#ryo-framework)). Read
  only; no code copied.
- **Game build:** the pattern below was matched on `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504`
  (Steam build 18330018) on 2026-12-08: one match on disk, at RVA `0x14ba670`, in `.ecode`.

## What it holds

- `CriManaFunctions.cs` declares one delegate:
  `public delegate void criManaPlayer_SetFile(nint player, nint binder, nint path);`
- `CriManaPatterns.cs` has a `metaphor` entry with one pattern, for `criManaPlayer_SetFile`:
  `4C 89 44 24 ?? 48 89 54 24 ?? 48 89 4C 24 ?? 48 83 EC 38 48 83 7C 24 ?? 00 75 ?? 41 B8 FE FF FF FF 48 8D 15 ?? ?? ?? ?? 33 C9 E8 ?? ?? ?? ?? EB ?? 48 8B 44 24 ?? 48 8B 40 ?? 48 89 44 24 ?? 48 8B 44 24`
  (`p3r` and `SMT5V-Win64-Shipping` have their own).
- `MovieService.cs` hooks it, logs the file name, and passes a replacement movie's path to the original when a mod
  supplies one; otherwise it calls the original unchanged.
- No speed, pause, timer or volume call of the movie player is hooked or called.

## Steps

The on-disk match: a throwaway Python script (not kept) turned the pattern into a regular expression over the
executable's bytes and mapped the one hit's file offset to its section through the PE section table.
