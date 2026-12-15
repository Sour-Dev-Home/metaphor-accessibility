// Writes the choice catalogue (#1946) to data/choices/choices.json and its page to
// docs/contributors/reference/choice-catalogue.md: every choice message, where the scripts and event timelines put it
// up, which sessions saw it, and whether the mod speaks it. Ids and counts only, never the text.
// Usage: dotnet run --project tools/Metaphor.ChoiceCatalogue -- --messages extracted/<dir>/EN --scripts <cnut folder>
//        --events <EVT folder> [--sessions <sessions folder>]
//        dotnet run --project tools/Metaphor.ChoiceCatalogue -- --page
// Exit 0 on success, 1 when the files couldn't be read, 2 on a usage error or a refused path.

using Metaphor.ChoiceCatalogue;

return ChoiceCatalogueCommand.Run(args, Directory.GetCurrentDirectory(), Console.Out, Console.Error);
