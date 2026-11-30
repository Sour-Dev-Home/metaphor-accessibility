using System.Text.RegularExpressions;

namespace Metaphor.Core.Settings;

/// <summary>A setting a row needs on (#1174): met while any of <see cref="AnyOf"/> is on, said as <see cref="Spoken"/>
/// when it isn't, as in "Battle outcomes, on, needs Battle hits".</summary>
public sealed partial record SettingNeed(IReadOnlyList<Enum> AnyOf, string Spoken)
{
    /// <summary>Whether <paramref name="settings"/> meet it.</summary>
    public bool Met(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return AnyOf.Any(settings.IsOn);
    }

    /// <summary>What a row says after its value while a need of it isn't met: "needs Battle hits"; null when every
    /// one is.</summary>
    public static string? Unmet(PlayerSetting row, ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Needs.FirstOrDefault(need => !need.Met(settings)) is { } unmet ? $"needs {unmet.Spoken}" : null;
    }

    /// <summary>The needs a <paramref name="description"/> states, as the settings reference writes them: a sentence
    /// "Needs `a`." or "Needs `a` and `b`." (each one a need) or "Needs `a` or `b`." (one need, met by either), each
    /// key a feature in <paramref name="group"/> or a <c>group.name</c> path. A sentence that goes on after the keys,
    /// such as "Needs `x` on for the pings", is a softer note and isn't one; a key no feature has is left out.</summary>
    public static IReadOnlyList<SettingNeed> Of(string description, string group, SettingCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(catalogue);
        var match = Sentence().Match(description);
        if (!match.Success)
        {
            return [];
        }
        var keys = Key().Matches(match.Groups["keys"].Value)
            .Select(key => Feature(key.Groups[1].Value, group, catalogue))
            .OfType<(Enum Feature, string Spoken)>().ToList();
        if (keys.Count == 0)
        {
            return [];
        }
        return match.Groups["keys"].Value.Contains(" or ", StringComparison.Ordinal)
            ? [new([.. keys.Select(key => key.Feature)], string.Join(" or ", keys.Select(key => key.Spoken)))]
            : [.. keys.Select(key => new SettingNeed([key.Feature], key.Spoken))];
    }

    private static (Enum Feature, string Spoken)? Feature(string key, string group, SettingCatalogue catalogue)
    {
        var path = key.Contains('.', StringComparison.Ordinal) ? key : $"{group}.{key}";
        return catalogue.Features.Select(feature => (Feature: feature, Key: SettingKey.Of(feature)))
            .Where(pair => pair.Key.Path == path)
            .Select(pair => ((Enum Feature, string Spoken)?)(pair.Feature, pair.Key.Spoken))
            .FirstOrDefault();
    }

    [GeneratedRegex(@"Needs (?<keys>`[\w.]+`(?: (?:and|or) `[\w.]+`)*)\.")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"`([\w.]+)`")]
    private static partial Regex Key();
}
