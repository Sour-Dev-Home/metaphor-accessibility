// Writes the cutscene script table (#1015) to the git-ignored out/script-table/: one row per line of every in-engine
// scene, movie and EVT-less scene, from the player's own install or extracted/
// (docs/contributors/how-to/build-the-script-table.md).
// Usage: dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- [--game <folder> | --extracted <folder>]
//        [--lang EN] [--scenes e01_*,e00_*]
// Or, for the scene index (#1619 item 5, ids and counts only): ... -- scene-index --story-graph <file> --out <file.json>
// Or, the whole-game scene list: ... -- scene-list --story-events <story-events.json> --out data/scenes/scene-list.json (#1019),
//        and its coverage page: ... -- scene-coverage --scene-list <file> (--out <page.md> | --check <page.md>)
// Or, for the description coverage report (#1019, read-only): ... -- coverage --index data/scenes/chapter1-scenes.json
//        --cards <scene cards folder>
// Or, to list the scene descriptions flagged in a report log, with their text (#2494, local only): ... -- description-flags
//        --log <report-log.txt> [--cards <scene cards folder>]
// Or, for the cards the mod ships, trimmed from gpu-fleet's export (#2493): ... -- scene-cards --from <export folder>
// Exit 0 on success, 1 when the files couldn't be read, 2 on a usage error or a refused path.

using Metaphor.ScriptTable;

return args switch
{
    ["scene-index", .. var rest] =>
        SceneIndexCommand.Run(rest, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    ["scene-list", .. var rest] =>
        SceneListCommand.Run(rest, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    ["scene-coverage", .. var rest] => SceneCoverageReportCommand.Run(rest, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    ["description-flags", .. var rest] => DescriptionFlagsCommand.Run(rest, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    ["scene-cards", .. var rest] => SceneCardImportCommand.Run(rest, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    ["coverage", .. var rest] => SceneCoverageCommand.Run(rest, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
    _ => ScriptTableCommand.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Console.Error),
};
