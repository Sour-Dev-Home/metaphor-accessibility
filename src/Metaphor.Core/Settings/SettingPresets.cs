using System.Text.Json;

namespace Metaphor.Core.Settings;

/// <summary>One of the installer's settings presets (#663): <see cref="Off"/> is every key it turns off, as dotted
/// paths such as <c>speech.menus</c>; every other key keeps its default.</summary>
public sealed record SettingPreset(string Id, string Spoken, IReadOnlySet<string> Off);

/// <summary>The presets, read from <c>scripts/player/settings-presets.json</c>, which the installer reads too: one source
/// for both (#1174). A preset only turns things off, so none turns on a testing feature.</summary>
public static class SettingPresets
{
    private const string ResourceName = "Metaphor.Core.settings-presets.json";

    // The file's ids, as the installer names them, and what F2 calls each.
    private static readonly Dictionary<string, string> Spoken = new(StringComparer.Ordinal)
    {
        ["None"] = "Full",
        ["Some"] = "Some sight",
        ["Most"] = "Most sight",
    };

    /// <summary>What F2 says when no preset matches the settings.</summary>
    public const string Custom = "Custom";

    /// <summary>Every preset, in the file's order: Full, Some sight, Most sight.</summary>
    public static IReadOnlyList<SettingPreset> All { get; } = Parse(JsonList.ReadResource(ResourceName));

    /// <summary>Every key some preset sets, in file order.</summary>
    public static IReadOnlyList<string> Keys { get; } = [.. All.SelectMany(preset => preset.Off).Distinct(StringComparer.Ordinal)];

    /// <summary>Reads a presets file.</summary>
    /// <exception cref="InvalidDataException">The file isn't an object of presets, a preset has an id the menu has no
    /// name for, or a key is anything but <c>false</c>.</exception>
    public static IReadOnlyList<SettingPreset> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("settings presets: not an object");
        }
        List<SettingPreset> presets = [];
        foreach (var member in document.RootElement.EnumerateObject())
        {
            if (!Spoken.TryGetValue(member.Name, out var spoken))
            {
                throw new InvalidDataException($"settings presets: no name for the preset '{member.Name}'");
            }
            HashSet<string> off = new(StringComparer.Ordinal);
            Collect(member.Value, "", off);
            presets.Add(new SettingPreset(member.Name, spoken, off));
        }
        return presets;
    }

    private static void Collect(JsonElement node, string prefix, HashSet<string> off)
    {
        foreach (var member in node.EnumerateObject())
        {
            var key = prefix.Length == 0 ? member.Name : $"{prefix}.{member.Name}";
            if (member.Value.ValueKind == JsonValueKind.Object)
            {
                Collect(member.Value, key, off);
            }
            else if (member.Value.ValueKind == JsonValueKind.False)
            {
                off.Add(key);
            }
            else
            {
                throw new InvalidDataException($"settings presets: '{key}' is not false; a preset only turns things off");
            }
        }
    }
}
