using System.Text.RegularExpressions;

namespace Metaphor.Core.Settings;

/// <summary>A row's description as the details key says it (#2068). The descriptions are written for the settings
/// page, which names a setting by its name in the settings file (<c>`battleHitSpeech`</c>). Spoken, each such name is
/// the label of the row it names, as the menu says it; a name no row has is read as words ("shared keys hold time"),
/// never as a file name. A short name that is not a setting, a key such as <c>`K`</c>, loses only its backticks.
/// </summary>
public static partial class SpokenDescription
{
    /// <summary>The description of <paramref name="row"/> as spoken, naming settings by the labels of <paramref
    /// name="all"/>, every row the menu can list.</summary>
    public static string Of(PlayerSetting row, IReadOnlyList<PlayerSetting> all)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(all);
        var group = GroupOf(row);
        return Quoted().Replace(row.Description, match => Name(match.Groups[1].Value, group, all));
    }

    /// <summary>Whether <paramref name="token"/> looks like a name in the settings file: a camelCase word or a dotted
    /// path. The test over every description uses it.</summary>
    public static bool IsFileName(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return FileNameShape().IsMatch(token);
    }

    private static string Name(string token, string group, IReadOnlyList<PlayerSetting> all)
    {
        foreach (var path in new[] { token, $"{group}.{token}", $"limits.{group}.{token}" })
        {
            if (all.FirstOrDefault(row => Paths(row).Contains(path, StringComparer.Ordinal)) is { } named)
            {
                return named.Spoken;
            }
        }
        var bare = all.Where(row => row.Key.EndsWith($".{token}", StringComparison.Ordinal)).Take(2).ToList();
        if (bare.Count == 1)
        {
            return bare[0].Spoken;
        }
        return IsFileName(token) ? Words(token) : token;
    }

    // The names a row has in the file: its key, and a merged row's second key.
    private static IEnumerable<string> Paths(PlayerSetting row)
    {
        yield return row.Key;
        if (row is ModeSetting mode)
        {
            yield return string.Join('.', mode.ModePath);
        }
    }

    private static string GroupOf(PlayerSetting row)
    {
        var parts = row.Key.Split('.');
        return parts.Length > 2 && parts[0] == "limits" ? parts[1] : parts[0];
    }

    // The last name of a path as lowercase words: "sharedKeys.holdTime" is "hold time".
    private static string Words(string token) =>
        Humps().Replace(token[(token.LastIndexOf('.') + 1)..], " $1").ToLowerInvariant().Trim();

    [GeneratedRegex("`([^`]*)`")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"^[a-z]+[A-Z]\w*$|^\w+\.\w+")]
    private static partial Regex FileNameShape();

    [GeneratedRegex("([A-Z])")]
    private static partial Regex Humps();
}
