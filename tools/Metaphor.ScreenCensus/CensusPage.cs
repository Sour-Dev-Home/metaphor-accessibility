using System.Globalization;
using System.Text;

namespace Metaphor.ScreenCensus;

/// <summary>One screen class's row: its status and the mod's evidence for it, its type information, and how many
/// sessions saw it (null when no session count was taken).</summary>
public sealed record CensusRow(string Class, ScreenStatus Status, string Evidence, string TypeInformation, int? Seen);

/// <summary>The census page (#1917): renders the rows and reads them back, so a test checks the page against the mod
/// without the exe, and the prompt catalogue (#1918) can join its unvoiced prompts on <see cref="CensusRow.Class"/>.
/// </summary>
public static class CensusPage
{
    /// <summary>Where the page lives, from the repository root.</summary>
    public const string RelativePath = "docs/contributors/reference/screen-census.md";

    /// <summary>How to regenerate it.</summary>
    public const string Regenerate =
        "dotnet run --project tools/Metaphor.ScreenCensus -- [--exe <METAPHOR.exe>] [--sessions <sessions folder>]";

    private const string SessionsLead = "Sessions counted: ";

    // A screen's entry starts with this, then the class; it is a list item, not a table row, so a blank line can part
    // it from the next (#1953).
    private const string EntryLead = "- `";

    private const string ScreensHeading = "## Screens";

    /// <summary>The status's word in the table.</summary>
    public static string Word(ScreenStatus status) => status switch
    {
        ScreenStatus.Voiced => "voiced",
        ScreenStatus.Partly => "partly",
        ScreenStatus.Unhandled => "unhandled",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    /// <summary>The status a word in the table names, null for any other word.</summary>
    public static ScreenStatus? StatusOf(string word) => word switch
    {
        "voiced" => ScreenStatus.Voiced,
        "partly" => ScreenStatus.Partly,
        "unhandled" => ScreenStatus.Unhandled,
        _ => null,
    };

    /// <summary>The page for <paramref name="rows"/>, taken on the build whose short hash is <paramref name="build"/>,
    /// with <paramref name="sessions"/> sessions counted (null when none were) and the mod's own screen names that are
    /// not classes.</summary>
    public static string Render(IReadOnlyList<CensusRow> rows, string build, int? sessions, IEnumerable<string> madeUpNames)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(madeUpNames);
        var text = new StringBuilder();
        void Line(string line = "") => text.Append(line).Append('\n');
        Line("# Screen census");
        Line();
        Line($"Every UI screen class in game build {build}'s type information, and how far the mod speaks each (#1917).");
        Line("Class names, module offsets and counts only. Do not edit by hand; regenerate it from the repository root:");
        Line();
        Line("```sh");
        Line(Regenerate);
        Line("```");
        Line();
        Line("A screen class is a class in the exe whose run-time type information has `SingleChoiceBase@ope@ui@app`");
        Line("among its bases and that no other class derives from: the class a cursor owner on screen has, as the");
        Line("cursor log's `screen=` names it. Classes outside that set that the mod speaks are listed too, marked");
        Line("`other`. The tool reads the exe on disk, as `RttiName` and `tools/ghidra/MetaphorQuery.java` read the");
        Line("same layouts; a test (`ScreenCensusTests`) fails when a feature speaks a class this page lacks or a row's");
        Line("status no longer matches the mod. Without `--sessions`, the sessions field is kept as it was. Other");
        Line("lists join on the class through `CensusPage.Parse`, as the prompt catalogue (#1918) can for its");
        Line("unvoiced prompts.");
        Line();
        Line("- **voiced**: a feature claims it in `KnownScreens.All`, and the evidence is the member that declares it;");
        Line("  or a feature reaches it under another name or by a key and says so with `[CoversScreen]`, and the");
        Line("  evidence names that feature.");
        Line("- **partly**: the mod's code names it (a cursor read, a question, a feature's own list) but no feature");
        Line("  claims it: something on it may be said, and its focus is the unknown-screen position (\"n of total\");");
        Line("  the evidence is the files that name it.");
        Line("- **unhandled**: nothing in the mod names it; if it opens, only the unknown-screen position is said.");
        Line();
        Line("The page has no totals and one line per entry, a blank line between screens, so two pull requests that");
        Line("voice different screens merge without a conflict (#1953); the tool prints the totals when it runs.");
        Line();
        Line("## The mod's own screen names, not classes");
        Line();
        foreach (var name in madeUpNames.Order(StringComparer.Ordinal))
        {
            Line($"- `{name}`");
        }
        Line();
        Line(ScreensHeading);
        Line();
        Line(sessions is { } n
            ? string.Create(CultureInfo.InvariantCulture, $"{SessionsLead}{n} play sessions whose logs name a screen class; each entry's last field says how many named it.")
            : $"{SessionsLead}none.");
        Line();
        Line("Each entry is the class | its status | the mod's evidence | its type information | sessions.");
        foreach (var row in rows.OrderBy(r => r.Class, StringComparer.Ordinal))
        {
            var seen = row.Seen is { } s ? s.ToString(CultureInfo.InvariantCulture) : "-";
            var evidence = row.Status == ScreenStatus.Unhandled ? row.Evidence : $"`{row.Evidence}`";
            Line();
            Line($"{EntryLead}{row.Class}` | {Word(row.Status)} | {evidence} | {row.TypeInformation} | {seen}");
        }
        return text.ToString();
    }

    /// <summary>The rows on a page <see cref="Render"/> wrote, in order, and its session count (null when none). A row
    /// whose status word is unknown has a null status, so a test can name it.</summary>
    public static (IReadOnlyList<(CensusRow? Row, string Line)> Rows, int? Sessions) Parse(string page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var rows = new List<(CensusRow?, string)>();
        int? sessions = null;
        var inScreens = false;
        foreach (var line in page.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inScreens = line == ScreensHeading;
                continue;
            }
            if (line.StartsWith(SessionsLead, StringComparison.Ordinal))
            {
                var number = line[SessionsLead.Length..].Split(' ')[0];
                sessions = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
                continue;
            }
            if (!inScreens || !line.StartsWith(EntryLead, StringComparison.Ordinal))
            {
                continue;
            }
            var cells = line[2..].Split(" | ").Select(c => c.Trim()).ToArray();
            if (cells.Length != 5 || StatusOf(cells[1]) is not { } status)
            {
                rows.Add((null, line));
                continue;
            }
            int? seen = int.TryParse(cells[4], NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : null;
            rows.Add((new CensusRow(cells[0].Trim('`'), status, cells[2].Trim('`'), cells[3], seen), line));
        }
        return (rows, sessions);
    }
}
