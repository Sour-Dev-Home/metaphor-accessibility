using System.Text.RegularExpressions;

namespace Metaphor.ScreenCensus;

/// <summary>Which screen classes play sessions saw (#1917): each folder under the sessions root is one session, and a
/// class counts once for each session whose text logs (<c>.txt</c>, <c>.log</c>, <c>.jsonl</c>) name it. Only class
/// names and counts leave this type; nothing else from the logs is kept.</summary>
public static partial class SessionSightings
{
    /// <summary>The number of session folders under <paramref name="root"/>, and for each class named in their logs,
    /// how many of them name it.</summary>
    public static (int Sessions, IReadOnlyDictionary<string, int> Seen) Count(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var sessions = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None };
        foreach (var session in Directory.EnumerateDirectories(root, "*", new EnumerationOptions { AttributesToSkip = FileAttributes.None }))
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(session, "*", options)
                         .Where(f => Path.GetExtension(f).ToUpperInvariant() is ".TXT" or ".LOG" or ".JSONL"))
            {
                foreach (var line in File.ReadLines(file))
                {
                    foreach (Match match in ClassName().Matches(line))
                    {
                        names.Add(match.Value);
                    }
                }
            }
            if (names.Count == 0)
            {
                continue;
            }
            sessions++;
            foreach (var name in names)
            {
                seen[name] = seen.GetValueOrDefault(name) + 1;
            }
        }
        return (sessions, seen);
    }

    // A class name as RttiName prints it, a template's ?$ form included, ending in the UI namespace.
    [GeneratedRegex(@"(?<![A-Za-z0-9_@$?])[A-Za-z0-9_@$?]+@ui@app(?![A-Za-z0-9_@$?])")]
    private static partial Regex ClassName();
}
