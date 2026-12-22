using System.Text.Json;
using Metaphor.Core.Cues;

namespace Metaphor.Core.Settings;

/// <summary>Reads the settings file's grouped sections (features, choices, sounds, keys, limits) into the maps
/// <see cref="ModSettings"/> holds (#104, #1195). Each reader keeps what the file sets, defaults the rest, and logs
/// what it can't use.</summary>
internal static class SettingSections
{
    private const string SoundsKey = "sounds";
    private const string KeysKey = "keys";
    private const string LimitsKey = "limits";

    // Each feature's true or false in its group's object; anything else leaves it on and says why.
    internal static SettingMap<Enum, bool> ReadToggles(JsonElement root, SettingCatalogue features, Action<string> log)
    {
        Dictionary<Enum, bool> read = [];
        foreach (var group in features.Features.GroupBy(feature => SettingKey.Of(feature).Group))
        {
            if (Group(root, group.Key, log) is not { } values)
            {
                continue;
            }
            foreach (var feature in group)
            {
                var key = SettingKey.Of(feature);
                if (!values.TryGetProperty(key.Name, out var value))
                {
                    continue;
                }
                if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    read[feature] = value.GetBoolean();
                }
                else
                {
                    log($"settings file: \"{key.Path}\" is not true or false; using the default");
                }
            }
        }
        return new(read);
    }

    // Each choice's word in its group's object (#664), in any case; true or false where the choice once was on or off.
    // Anything else is a typo, so the default stays and the log says why. A group that isn't an object is said once, by
    // ReadToggles, when the group has a feature.
    internal static SettingMap<string, int> ReadChoices(JsonElement root, SettingCatalogue features, Action<string> log)
    {
        Dictionary<string, int> read = new(StringComparer.Ordinal);
        foreach (var choice in features.Choices)
        {
            if (!root.TryGetProperty(choice.Group, out var group) || group.ValueKind != JsonValueKind.Object
                || !group.TryGetProperty(choice.Name, out var value))
            {
                continue;
            }
            if (value.ValueKind == JsonValueKind.String)
            {
                var at = -1;
                for (var i = 0; i < choice.Names.Count; i++)
                {
                    if (string.Equals(choice.Names[i], value.GetString(), StringComparison.OrdinalIgnoreCase))
                    {
                        at = i;
                    }
                }
                if (at >= 0)
                {
                    read[choice.Path] = at;
                    continue;
                }
            }
            else if (value.ValueKind is JsonValueKind.True or JsonValueKind.False
                && (value.GetBoolean() ? choice.TrueIs : choice.FalseIs) is { } legacy)
            {
                read[choice.Path] = legacy;
                continue;
            }
            log($"settings file: \"{choice.Path}\" is not one of {string.Join(", ", choice.Names)}; using " +
                choice.Names[choice.Default]);
        }
        return new(read);
    }

    // Each cue's { "on": true or false, "volume": 0 to 100 }; a value that can't be used keeps that value's default.
    internal static SettingMap<Cue, CueSetting> ReadSounds(JsonElement root, Action<string> log)
    {
        Dictionary<Cue, CueSetting> read = [];
        if (Group(root, SoundsKey, log) is not { } values)
        {
            return new(read);
        }
        foreach (var cue in Enum.GetValues<Cue>())
        {
            var key = SettingKey.Of(cue);
            if (!values.TryGetProperty(key.Name, out var value))
            {
                continue;
            }
            if (value.ValueKind != JsonValueKind.Object)
            {
                log($"settings file: \"{key.Path}\" is not an object like {{ \"on\": true, \"volume\": 100 }}; using the default");
                continue;
            }
            var setting = CueSetting.DefaultFor(cue);
            if (value.TryGetProperty("on", out var on))
            {
                if (on.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    setting = setting with { On = on.GetBoolean() };
                }
                else
                {
                    log($"settings file: \"{key.Path}.on\" is not true or false; using the default");
                }
            }
            if (value.TryGetProperty("volume", out var volume))
            {
                if (volume.ValueKind == JsonValueKind.Number && volume.TryGetInt32(out var number) && number is >= 0 and <= 100)
                {
                    setting = setting with { Volume = number };
                }
                else
                {
                    log($"settings file: \"{key.Path}.volume\" is not a whole number from 0 to 100; using 100");
                }
            }
            read[cue] = setting;
        }
        return new(read);
    }

    // Every group in "keys", whatever feature it belongs to, so a feature added later reads its own; a name the
    // feature doesn't use is never asked for.
    internal static SettingMap<string, int> ReadBindings(JsonElement root, Action<string> log)
    {
        Dictionary<string, int> read = new(StringComparer.Ordinal);
        if (Group(root, KeysKey, log) is not { } groups)
        {
            return new(read);
        }
        foreach (var group in groups.EnumerateObject())
        {
            if (group.Value.ValueKind != JsonValueKind.Object)
            {
                log($"settings file: \"{KeysKey}.{group.Name}\" is not an object; using the default keys");
                continue;
            }
            foreach (var binding in group.Value.EnumerateObject())
            {
                var buttons = BindingNames.IsButtons(binding.Name);
                if (!buttons && !BindingNames.IsKey(binding.Name))
                {
                    continue;
                }
                var text = binding.Value.ValueKind == JsonValueKind.String ? binding.Value.GetString() : null;
                if ((buttons ? BindingNames.Buttons(text) : BindingNames.Key(text)) is { } code)
                {
                    read[$"{group.Name}.{binding.Name}"] = code;
                }
                else
                {
                    log(buttons
                        ? $"settings file: \"{KeysKey}.{group.Name}.{binding.Name}\" is not pad buttons like \"LB+RB\"; using the default"
                        : $"settings file: \"{KeysKey}.{group.Name}.{binding.Name}\" is not a key like \"R\" or \"F5\"; using the default");
                }
            }
        }
        return new(SupersededBindings.Apply(read, log));
    }

    // Every group in "limits", as for "keys": each value a JSON whole number, anything else the feature's default.
    internal static SettingMap<string, int> ReadLimits(JsonElement root, Action<string> log)
    {
        Dictionary<string, int> read = new(StringComparer.Ordinal);
        if (Group(root, LimitsKey, log) is not { } groups)
        {
            return new(read);
        }
        foreach (var group in groups.EnumerateObject())
        {
            if (group.Value.ValueKind != JsonValueKind.Object)
            {
                log($"settings file: \"{LimitsKey}.{group.Name}\" is not an object; using the default limits");
                continue;
            }
            foreach (var limit in group.Value.EnumerateObject())
            {
                if (limit.Value.ValueKind == JsonValueKind.Number && limit.Value.TryGetInt32(out var number))
                {
                    read[$"{group.Name}.{limit.Name}"] = number;
                }
                else
                {
                    log($"settings file: \"{LimitsKey}.{group.Name}.{limit.Name}\" is not a whole number; using the default");
                }
            }
        }
        return new(read);
    }

    // A group's object, or null when the file has none or it isn't an object (said in the log).
    private static JsonElement? Group(JsonElement root, string name, Action<string> log)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }
        if (value.ValueKind == JsonValueKind.Object)
        {
            return value;
        }
        log($"settings file: \"{name}\" is not an object; using its defaults");
        return null;
    }
}
