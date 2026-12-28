using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What each "Hear the sounds" row says about its sound's settings (#2487): a preview plays whether or not the
/// sound is on, so the row says when it is off and its help says which settings turn it on. An entry names its settings by
/// path (<see cref="SoundLibraryEntry.Switches"/>), since the menus can't see the other features' settings (ADR 0022);
/// they are looked up in the <paramref name="catalogue"/> every module's settings are in.</summary>
public sealed class SoundSwitches(SettingCatalogue catalogue)
{
    /// <summary>What a row says while its sound is off.</summary>
    public const string Off = "off";

    // One setting a sound needs: whether these settings give it, and how the help says it, null when another says it.
    private sealed record Need(Func<ModSettings, bool> Met, string? Said);

    /// <summary>The start of the row's value under <paramref name="settings"/>: "off, " while the sound doesn't play in the
    /// game; "silent while X is 0, " while a volume the preview follows too is 0; else nothing.</summary>
    public string Prefix(SoundLibraryEntry entry, ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(settings);
        if (Muting(entry, settings) is { } muted)
        {
            return $"silent while {muted} is 0, ";
        }
        return Needs(entry).All(need => need.Met(settings)) ? "" : Off + ", ";
    }

    /// <summary>The help's last sentence: "It plays in the game while Sonar is on.", or nothing for a sound with no setting
    /// of its own.</summary>
    public string Help(SoundLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var said = Needs(entry).Select(need => need.Said).OfType<string>().ToList();
        return said.Count == 0 ? "" : $" It plays in the game while {Listed(said)}.";
    }

    private static string Listed(List<string> said) =>
        said.Count == 1 ? said[0] : $"{string.Join(", ", said.SkipLast(1))} and {said[^1]}";

    /// <summary>Whether <paramref name="path"/> is a setting this can look up; a test asks it of every entry.</summary>
    public bool Knows(string path) => Find(path) is not null;

    /// <summary>Whether the feature at <paramref name="path"/> is on; false when no module declares it.</summary>
    public bool IsOn(string path, ModSettings settings) =>
        catalogue.Features.FirstOrDefault(feature => SettingKey.Of(feature).Path == path) is { } feature &&
        settings.IsOn(feature);

    // A setting not in the catalogue, such as when only the menus' module is loaded, is left out.
    private IEnumerable<Need> Needs(SoundLibraryEntry entry)
    {
        if (entry.Cue is { } cue)
        {
            yield return new(settings => settings.Sound(cue).On, $"{SettingKey.Of(cue).Spoken} is on");
        }
        foreach (var need in (entry.Switches ?? []).Select(Find).OfType<Need>())
        {
            yield return need;
        }
    }

    // "A or B" is met by either; one with a setting not in the catalogue isn't known.
    private Need? Find(string paths)
    {
        var any = paths.Split(" or ").Select(FindOne).ToList();
        if (any.Contains(null))
        {
            return null;
        }
        var said = any.Select(need => need!.Said).OfType<string>().ToList();
        return new(settings => any.Exists(need => need!.Met(settings)), said.Count == 0 ? null : string.Join(" or ", said));
    }

    // "field.sonar" is a feature, "field.sidePathSound=cue" a choice at one of the levels after the sign, and
    // "limits.field.wallVolume" a slider that has to be above 0 (one folded into its feature's row is said by that row).
    private Need? FindOne(string path)
    {
        var parts = path.Split('=');
        if (parts.Length == 2)
        {
            if (catalogue.Choices.FirstOrDefault(choice => choice.Path == parts[0]) is not { } choice)
            {
                return null;
            }
            var levels = parts[1].Split('|');
            return levels.All(level => choice.Names.Contains(level, StringComparer.Ordinal))
                ? new(settings => levels.Contains(choice.Names[choice.From(settings)], StringComparer.Ordinal),
                    $"{choice.Spoken} is set to {string.Join(" or ", levels.Select(level => choice.SaidAs[Index(choice, level)]))}")
                : null;
        }
        if (catalogue.Limits.FirstOrDefault(limit => $"limits.{limit.Path}" == path) is { } slider)
        {
            return new(settings => slider.From(settings) > 0, slider.FoldedInto is null ? $"{slider.Spoken} is above 0" : null);
        }
        return catalogue.Features.FirstOrDefault(feature => SettingKey.Of(feature).Path == path) is { } on
            ? new(settings => settings.IsOn(on), $"{SettingKey.Of(on).Spoken} is on")
            : null;
    }

    private static int Index(SettingChoice choice, string level) => choice.Names.ToList().IndexOf(level);

    // The volume at 0 that silences the preview itself: the master, then the sound's own or its kind's.
    private static string? Muting(SoundLibraryEntry entry, ModSettings settings)
    {
        if (!settings.SoundCues || settings.SoundCueVolume <= 0)
        {
            return "Sound cue volume";
        }
        if (entry.Cue is { } cue && settings.Sound(cue).Volume <= 0)
        {
            return $"{SettingKey.Of(cue).Spoken} volume";
        }
        var kind = entry.Cue is null ? entry.Channel is { } channel ? CueVolumes.SliderOf(channel) : null : CueVolumes.Other;
        return kind is not null && kind.From(settings) <= 0 ? kind.Spoken : null;
    }
}
