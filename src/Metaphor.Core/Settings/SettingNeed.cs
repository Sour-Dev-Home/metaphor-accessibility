using System.Text.RegularExpressions;

namespace Metaphor.Core.Settings;

/// <summary>A setting a row needs on (#1174): met while any of <see cref="AnyOf"/> is on, said as <see cref="Spoken"/>
/// when it isn't, as in "Outcomes, on, needs Hits". With <see cref="Off"/> (#1201) it is met while none is on, said as
/// "needs Distance tiers off".</summary>
public sealed partial record SettingNeed(IReadOnlyList<Enum> AnyOf, string Spoken)
{
    /// <summary>The setting has to be off, from the description's "Needs `x` off."</summary>
    public bool Off { get; init; }

    /// <summary>Whether <paramref name="settings"/> meet it.</summary>
    public bool Met(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Off ? !AnyOf.Any(settings.IsOn) : AnyOf.Any(settings.IsOn);
    }

    /// <summary>What a row says after its value while a need of it isn't met: "needs Hits"; null when every
    /// one is.</summary>
    public static string? Unmet(PlayerSetting row, ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Needs.FirstOrDefault(need => !need.Met(settings)) is { } unmet ? $"needs {unmet.Spoken}{(unmet.Off ? " off" : "")}" : null;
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
        var off = match.Groups["off"].Success;
        return match.Groups["keys"].Value.Contains(" or ", StringComparison.Ordinal)
            ? [new([.. keys.Select(key => key.Feature)], string.Join(" or ", keys.Select(key => key.Spoken))) { Off = off }]
            : [.. keys.Select(key => new SettingNeed([key.Feature], key.Spoken) { Off = off })];
    }

    private static (Enum Feature, string Spoken)? Feature(string key, string group, SettingCatalogue catalogue)
    {
        var path = key.Contains('.', StringComparison.Ordinal) ? key : $"{group}.{key}";
        return catalogue.Features.Select(feature => (Feature: feature, Key: SettingKey.Of(feature)))
            .Where(pair => pair.Key.Path == path)
            .Select(pair => ((Enum Feature, string Spoken)?)(pair.Feature, pair.Key.Spoken))
            .FirstOrDefault();
    }

    [GeneratedRegex(@"Needs (?<keys>`[\w.]+`(?: (?:and|or) `[\w.]+`)*)(?<off> off)?\.")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"`([\w.]+)`")]
    private static partial Regex Key();
}
