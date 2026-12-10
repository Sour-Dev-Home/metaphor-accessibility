// Writes the key-prompt catalogue (#1918) to data/prompts/key-prompts.json: every message in the decompiled message
// files that carries a button placeholder, by file, id and placeholder, and whether the PC tutorial table shows it.
// Ids and placeholders only, never the text.
// Usage: dotnet run --project tools/Metaphor.PromptCatalogue -c Release -v q -- --messages extracted/<dir>/EN
//        [--tutorials extracted/<dir>/COMMON/ui/tutorial/TutorialIDPC.bin]
// Exit 0 on success, 1 when the files couldn't be read, 2 on a usage error or a refused path.

using Metaphor.PromptCatalogue;

return PromptCatalogueCommand.Run(args, Directory.GetCurrentDirectory(), Console.Out, Console.Error);
