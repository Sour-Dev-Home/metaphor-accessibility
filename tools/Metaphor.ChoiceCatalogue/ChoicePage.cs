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
        int Count(ChoiceStatus status) => choices.Count(c => c.Status == status);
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

            ## Routes

            | Route | Feature that speaks it | Screen | Spoken now |
            | --- | --- | --- | --- |

            """);
        foreach (var route in Enum.GetValues<ChoiceRoute>())
        {
            var (feature, screen) = ChoiceRoutes.Of(route);
            page.Append(CultureInfo.InvariantCulture,
                $"| {route} | {Code(feature)} | {Code(screen)} | {(routes.Speaks(route) ? "yes" : "no")} |\n");
        }
        page.Append(CultureInfo.InvariantCulture, $"""

            - **voiced**: a route it takes is spoken now.
            - **unvoiced**: it takes routes, and none is spoken.
            - **unknown**: no script names it at a call, no event timeline puts it up, and no session saw it.

            ## Totals

            {choices.Count} choices: {Count(ChoiceStatus.Voiced)} voiced, {Count(ChoiceStatus.Unvoiced)} unvoiced, {Count(ChoiceStatus.Unknown)} unknown.

            """);
        foreach (var route in Enum.GetValues<ChoiceRoute>())
        {
            page.Append(CultureInfo.InvariantCulture, $"- {route}: {choices.Count(c => c.Routes.Contains(route))} choices.\n");
        }
        page.Append(CultureInfo.InvariantCulture, $"""
            - Named by a script at a call: {choices.Count(c => c.Scripts.Count > 0)}; put up by an event timeline: {choices.Count(c => c.Events.Count > 0)}; held as a script constant only: {choices.Count(c => c.Routes.Count == 0 && c.ScriptConstants > 0)}.
            - {(catalogue.Sessions is { } sessions ? $"Sessions counted: {sessions}; {choices.Count(c => c.Sessions > 0)} choices seen in one or more." : "No sessions counted.")}
            - Calls that ask for a choice by number (`MsgRequestSelectID`), which name no choice, so no choice above counts them: {catalogue.SelectByIdCalls}{ByNumber(catalogue)}.
            - Event choice commands whose choice line has no message in its scene's file: {catalogue.EventChoicesWithoutMessage}.

            ## Unvoiced

            """);
        var unvoiced = choices.Where(c => c.Status == ChoiceStatus.Unvoiced).ToList();
        if (unvoiced.Count == 0)
        {
            page.Append("None.\n");
        }
        else
        {
            page.Append("| Choice | File | Options | Routes | Where |\n| --- | --- | --- | --- | --- |\n");
            foreach (var choice in unvoiced)
            {
                page.Append(CultureInfo.InvariantCulture,
                    $"| `{choice.Id}` | `{choice.File}` | {choice.Options} | {string.Join(", ", choice.Routes)} | {Where(choice)} |\n");
            }
        }
        page.Append("""

            ## Unknown, by message folder

            | Folder | Unknown | Held as a script constant | Of all choices there |
            | --- | --- | --- | --- |

            """);
        foreach (var folder in choices.GroupBy(c => Folder(c.File)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var unknown = folder.Where(c => c.Status == ChoiceStatus.Unknown).ToList();
            if (unknown.Count > 0)
            {
                page.Append(CultureInfo.InvariantCulture,
                    $"| `{folder.Key}` | {unknown.Count} | {unknown.Count(c => c.ScriptConstants > 0)} | {folder.Count()} |\n");
            }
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

    // Where the calls by number are and their status, after their count; nothing when there are none.
    private static string ByNumber(Catalogue catalogue) => catalogue.SelectByIdCalls == 0 ? ""
        : $", in {string.Join(", ", (catalogue.SelectByIdScripts ?? []).Select(s => $"`{s}`"))}: {catalogue.SelectByIdStatus}";

    private static string Folder(string file) => file.Contains('/', StringComparison.Ordinal) ? file[..file.LastIndexOf('/')] : ".";

    private static string Code(string? text) => text is null ? "none" : $"`{text}`";
}
