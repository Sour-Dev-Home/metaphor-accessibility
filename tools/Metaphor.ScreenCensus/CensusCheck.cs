namespace Metaphor.ScreenCensus;

/// <summary>What is wrong with a census page against the mod (#1917): a class a feature speaks with no row, a row with
/// no status, and a row whose status the mod no longer gives. Empty when the page is current.</summary>
public static class CensusCheck
{
    /// <summary>Each problem with <paramref name="page"/>'s rows, as a line that says how to fix it.</summary>
    public static IReadOnlyList<string> Problems(string page, ModScreens mod)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(mod);
        var (rows, _) = CensusPage.Parse(page);
        var problems = new List<string>();
        foreach (var (row, line) in rows)
        {
            if (row is null)
            {
                problems.Add($"a row has no status (voiced, partly or unhandled): {line}");
                continue;
            }
            var (status, _) = mod.Of(row.Class);
            if (status != row.Status)
            {
                problems.Add(
                    $"{row.Class} is {CensusPage.Word(row.Status)} on the page but {CensusPage.Word(status)} in the mod: {CensusPage.Regenerate}");
            }
        }
        var listed = rows.Where(r => r.Row is not null).Select(r => r.Row!.Class).ToHashSet(StringComparer.Ordinal);
        problems.AddRange(mod.VoicedClasses.Where(c => !listed.Contains(c)).Order(StringComparer.Ordinal)
            .Select(c => $"{c} is spoken by the mod but has no row: {CensusPage.Regenerate}"));
        return problems;
    }
}
