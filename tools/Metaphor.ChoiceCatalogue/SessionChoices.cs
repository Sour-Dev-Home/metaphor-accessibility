using System.Text.RegularExpressions;

namespace Metaphor.ChoiceCatalogue;

/// <summary>Which choices play sessions saw, and by which route (#1946). Each folder under the sessions root is one
/// session; its text logs (<c>.txt</c>, <c>.log</c>) are read for the message log's choice records
/// (<c>MessageLog</c>): <c>select kind=k first="P" second="C"</c>, a choice the scripts opened, and
/// <c>select-window kind=k prompt="P" choice="C"</c>, a select window any code opened. A window right after the scripts'
/// choice with the same labels is that choice. Only labels, routes and counts leave this type.</summary>
public static partial class SessionChoices
{
    /// <summary>The number of session folders under <paramref name="root"/> whose logs hold a choice record, and for
    /// each choice label the routes it was seen by and how many sessions saw it.</summary>
    public static (int Sessions, IReadOnlyDictionary<string, (IReadOnlySet<ChoiceRoute> Routes, int Sessions)> Seen) Count(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var seen = new Dictionary<string, (HashSet<ChoiceRoute> Routes, int Sessions)>(StringComparer.Ordinal);
        var sessions = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var session in Directory.EnumerateDirectories(root, "*", new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            var here = new Dictionary<string, HashSet<ChoiceRoute>>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(session, "*", options)
                         .Where(f => Path.GetExtension(f).ToUpperInvariant() is ".TXT" or ".LOG"))
            {
                Read(File.ReadLines(file), here);
            }
            if (here.Count == 0)
            {
                continue;
            }
            sessions++;
            foreach (var (label, routes) in here)
            {
                var (all, count) = seen.TryGetValue(label, out var known) ? known : ([], 0);
                all.UnionWith(routes);
                seen[label] = (all, count + 1);
            }
        }
        return (sessions, seen.ToDictionary(
            pair => pair.Key, pair => ((IReadOnlySet<ChoiceRoute>)pair.Value.Routes, pair.Value.Sessions), StringComparer.Ordinal));
    }

    /// <summary>Adds the choices <paramref name="lines"/> record to <paramref name="seen"/>, by label.</summary>
    public static void Read(IEnumerable<string> lines, IDictionary<string, HashSet<ChoiceRoute>> seen)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(seen);
        (string? Prompt, string Choice)? scripted = null;
        foreach (var line in lines)
        {
            if (Scripted().Match(line) is { Success: true } select)
            {
                scripted = (select.Groups["first"].Value, select.Groups["second"].Value);
                Note(seen, select.Groups["second"].Value, ChoiceRoute.ScriptSelect);
                continue;
            }
            if (Window().Match(line) is not { Success: true } window)
            {
                continue;
            }
            var (prompt, choice) = (window.Groups["prompt"].Value, window.Groups["choice"].Value);
            var fromScripts = scripted is { } last && last.Prompt == prompt && last.Choice == choice;
            scripted = null;
            if (fromScripts)
            {
                continue;
            }
            Note(seen, choice, choice == ScriptChoiceSites.YesNo ? ChoiceRoute.YesNo
                : window.Groups["kind"].Value == "0" ? ChoiceRoute.ReplyWindow
                : ChoiceRoute.OtherWindow);
        }
    }

    private static void Note(IDictionary<string, HashSet<ChoiceRoute>> seen, string label, ChoiceRoute route)
    {
        if (label.Length == 0)
        {
            return;
        }
        if (!seen.TryGetValue(label, out var routes))
        {
            seen[label] = routes = [];
        }
        routes.Add(route);
    }

    // A label the hook couldn't read is logged as a bare (unreadable); it names no choice, but still pairs.
    [GeneratedRegex(@" ms select kind=-?\d+ first=(?:""(?<first>[^""]*)""|\(unreadable\)) second=(?:""(?<second>[^""]*)""|\(unreadable\))")]
    private static partial Regex Scripted();

    [GeneratedRegex(@" ms select-window kind=(?<kind>-?\d+) prompt=(?:""(?<prompt>[^""]*)""|\(unreadable\)) choice=(?:""(?<choice>[^""]*)""|\(unreadable\))")]
    private static partial Regex Window();
}
