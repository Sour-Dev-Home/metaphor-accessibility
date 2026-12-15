using System.Globalization;
using System.Text;

namespace Metaphor.ChoiceCatalogue;

/// <summary>The choice catalogue's reference page (#1946), rendered from the catalogue and the mod, and the check that
/// fails when either is stale, as <c>CensusCheck</c> does for the screen census.</summary>
public static class ChoicePage
{
    /// <summary>Where the page lives, from the repository root.</summary>
    public const string RelativePath = "docs/contributors/reference/choice-catalogue.md";

    /// <summary>How to regenerate both files.</summary>
    public const string Regenerate =
        "regenerate with `dotnet run --project tools/Metaphor.ChoiceCatalogue -- --page` (docs/contributors/reference/choice-catalogue.md)";

    /// <summary>The page for <paramref name="catalogue"/>, whose statuses <paramref name="routes"/> gave.</summary>
    public static string Render(Catalogue catalogue, ChoiceRoutes routes)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(routes);
        var choices = catalogue.Choices;
        var page = new StringBuilder();
        page.Append(CultureInfo.InvariantCulture, $"""
            # Choice catalogue

            Every choice message in game build {catalogue.GameBuild[..8]}'s {catalogue.Language} message files, where the
            scripts and event timelines put it up, and whether the mod speaks it (#1946). Ids, counts and file names
            only; the full list is [`{Catalogue.RelativePath}`](../../../{Catalogue.RelativePath}). Do not edit by hand;
            regenerate both from the repository root, from the game's files (extracted with `Metaphor.CpkExtract`):

            ```sh
            dotnet run --project tools/Metaphor.ChoiceCatalogue -- --messages <EN message folder> --scripts <.cnut folder> --events <.EVT folder> [--sessions <sessions folder>]
            ```

            or, after a change to the mod, with no game files, from the committed catalogue:

            ```sh
            dotnet run --project tools/Metaphor.ChoiceCatalogue -- --page
            ```

            A test (`ChoiceCatalogueTests`) fails when a status here or in the catalogue no longer matches the mod.
            Without `--sessions`, the sessions seen are kept as they were. How each part is read, and on what evidence,
            is [the finding](../../findings/choice-catalogue.md).

            The page has no totals and one line per entry, a blank line between entries, so two pull requests that
            change different choices or routes merge without a conflict (#1964); the tool prints the totals when it
            runs, and the catalogue holds every choice.

            ## Routes

            Each entry is the route | the feature that speaks it | its screen | whether it is spoken now.

            """);
        foreach (var route in Enum.GetValues<ChoiceRoute>())
        {
            var (feature, screen) = ChoiceRoutes.Of(route);
            page.Append(CultureInfo.InvariantCulture,
                $"\n- {route} | {Code(feature)} | {Code(screen)} | {(routes.Speaks(route) ? "yes" : "no")}\n");
        }
        page.Append(CultureInfo.InvariantCulture, $"""

            - **voiced**: a route it takes is spoken now.
            - **unvoiced**: it takes routes, and none is spoken.
            - **unknown**: no script names it at a call, no event timeline puts it up, and no session saw it.

            ## Other facts

            - Sessions counted: {(catalogue.Sessions is { } sessions ? sessions.ToString(CultureInfo.InvariantCulture) : "none")}.

            - Event choice commands whose choice line has no message in its scene's file: {catalogue.EventChoicesWithoutMessage}.

            ## Calls by number

            Calls that ask for a choice by number (`MsgRequestSelectID`) name no choice, so no choice below counts them.

            - Calls: {catalogue.SelectByIdCalls}.

            """);
        if (catalogue.SelectByIdCalls > 0)
        {
            foreach (var script in catalogue.SelectByIdScripts ?? [])
            {
                page.Append(CultureInfo.InvariantCulture, $"\n- Script: `{script}`\n");
            }
            page.Append(CultureInfo.InvariantCulture, $"\n- Status: {catalogue.SelectByIdStatus}\n");
        }
        page.Append("\n## Unvoiced\n\nEach entry is the choice | its file | its options | its routes | where it comes up.\n");
        foreach (var choice in choices.Where(c => c.Status == ChoiceStatus.Unvoiced))
        {
            page.Append(CultureInfo.InvariantCulture,
                $"\n- `{choice.Id}` | `{choice.File}` | {choice.Options} | {string.Join(", ", choice.Routes)} | {Where(choice)}\n");
        }
        page.Append("\n## Unknown\n\nEach entry is the choice | its file | its options | whether a script holds its label as a constant.\n");
        foreach (var choice in choices.Where(c => c.Status == ChoiceStatus.Unknown))
        {
            page.Append(CultureInfo.InvariantCulture,
                $"\n- `{choice.Id}` | `{choice.File}` | {choice.Options} | {(choice.ScriptConstants > 0 ? "constant" : "no constant")}\n");
        }
        return page.ToString();
    }

    /// <summary>Each problem with the committed <paramref name="json"/> and <paramref name="page"/> against the mod, as
    /// a line that says how to fix it. Empty when both are current.</summary>
    public static IReadOnlyList<string> Problems(string json, string page, ChoiceRoutes routes)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(routes);
        if (Catalogue.Read(json) is not { } catalogue)
        {
            return [$"the catalogue isn't one this reads: {Regenerate}"];
        }
        var current = catalogue.WithStatuses(routes);
        var problems = catalogue.Choices.Zip(current.Choices)
            .Where(pair => pair.First.Status != pair.Second.Status)
            .Select(pair => $"{pair.First.Id} is {pair.First.Status} in the catalogue but {pair.Second.Status} in the mod: {Regenerate}")
            .ToList();
        if (catalogue.SelectByIdStatus != current.SelectByIdStatus)
        {
            problems.Add(
                $"the calls by number are {catalogue.SelectByIdStatus} in the catalogue but {current.SelectByIdStatus} in the mod: {Regenerate}");
        }
        if (page.ReplaceLineEndings("\n") != Render(current, routes))
        {
            problems.Add($"the page isn't what the catalogue and the mod render: {Regenerate}");
        }
        return problems;
    }

    private static string Where(Choice choice)
    {
        var parts = choice.Scripts.Select(s => $"{s.Call}{(s.Via is null ? "" : $" via {s.Via}")} in {s.Scripts} (`{s.First}`)")
            .Concat(choice.Events.Select(e => $"event `{e}`"))
            .ToList();
        if (choice.Sessions > 0)
        {
            parts.Add($"seen in {choice.Sessions} sessions");
        }
        return parts.Count == 0 ? "none" : string.Join("; ", parts);
    }

    private static string Code(string? text) => text is null ? "none" : $"`{text}`";
}
