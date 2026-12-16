using System.Text.Json;
using Metaphor.Core.Cues;

namespace Metaphor.Core.Settings;

/// <summary>What the player says about lines the game's voice actors speak (#57, #104).</summary>
public enum VoicedLinesMode
{
    /// <summary>The default: the speaker's name for English voice, the full line for Japanese voice, and the full
    /// line while the voice language is unknown.</summary>
    Auto,

    /// <summary>Only the speaker's name; a voiced line with no speaker is silent.</summary>
    NameOnly,

    /// <summary>The speaker and the line, as for an unvoiced line.</summary>
    FullLine,

    /// <summary>Nothing.</summary>
    Nothing,
}

/// <summary>The settings file's contents (#104), each setting defaulting when missing or unusable.</summary>
public sealed record ModSettings
{
    /// <summary>The file's name in the mod's user-config folder.</summary>
    public const string FileName = "settings.json";

    private const string VoicedLinesKey = "voicedLines";
    private const string CheckForUpdatesKey = "checkForUpdates";
    private const string SoundCuesKey = "soundCues";
    private const string SoundCueVolumeKey = "soundCueVolume";

    /// <summary>What every setting is without a usable file.</summary>
    public static ModSettings Defaults { get; } = new();

    /// <summary>How voiced dialogue lines are spoken.</summary>
    public VoicedLinesMode VoicedLines { get; init; } = VoicedLinesMode.Auto;

    /// <summary>Whether the mod asks GitHub once per launch for a newer release (#576, ADR 0018). On by default; false
    /// turns the request off.</summary>
    public bool CheckForUpdates { get; init; } = true;

    /// <summary>Whether the mod plays its sound cues (#636, ADR 0019). On by default.</summary>
    public bool SoundCues { get; init; } = true;

    /// <summary>How loud the sound cues are, 0 (silent) to 100 (#636). 60 by default.</summary>
    public int SoundCueVolume { get; init; } = 60;

    /// <summary>Whether the first-launch welcome has been said (#617). The mod sets it in the file after saying it;
    /// false says it again on the next launch.</summary>
    public bool Welcomed { get; init; }

    /// <summary>The settings file's key for the tips already heard (#1109).</summary>
    public const string TipsHeardKey = "tipsHeard";

    // The ids, sorted and newline-joined, so settings read twice from the same file compare equal.
    private string TipsHeard { get; init; } = string.Empty;

    /// <summary>The ids of the first-time tips already said (#1109, <see cref="TipStore"/>).</summary>
    public IReadOnlyList<string> HeardTips => TipsHeard.Length == 0 ? [] : TipsHeard.Split('\n');

    /// <summary>Whether the tip <paramref name="id"/> has been said.</summary>
    public bool HasHeardTip(string id) => HeardTips.Contains(id, StringComparer.Ordinal);

    // Only what the file sets: a feature or cue it doesn't name is on at full volume, a binding it doesn't name is the
    // feature's default. Compared by value, so the same file read twice gives equal settings.
    private SettingMap<Enum, bool> Toggles { get; init; } = SettingMap<Enum, bool>.Empty;

    private SettingMap<Cue, CueSetting> Sounds { get; init; } = SettingMap<Cue, CueSetting>.Empty;

    private SettingMap<string, int> Bindings { get; init; } = SettingMap<string, int>.Empty;

    private SettingMap<string, int> Limits { get; init; } = SettingMap<string, int>.Empty;

    private SettingMap<string, int> Choices { get; init; } = SettingMap<string, int>.Empty;

    /// <summary>The index in its names that the file gives <paramref name="choice"/> (#664), or its default.</summary>
    public int Choice(SettingChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return Choices.Get(choice.Path, choice.Default);
    }

    /// <summary>What to tell the player once about <paramref name="choice"/> (#1662): its
    /// <see cref="SettingChoice.DefaultChangedNote"/>, with <c>{saved}</c> and <c>{default}</c> as the levels saved and recommended, when the file saves a
    /// level other than the default and the note's tip isn't heard yet; otherwise null. Their choice is left alone.</summary>
    public (string Id, string Note)? DefaultChange(SettingChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (choice.DefaultChangedNote is not { } note
            || !Choices.Entries.TryGetValue(choice.Path, out var saved)
            || saved == choice.Default || saved < 0 || saved >= choice.SaidAs.Count)
        {
            return null;
        }
        var id = $"default-changed-{choice.Path}";
        return HasHeardTip(id) ? null : (id, note.Replace("{saved}", choice.SaidAs[saved], StringComparison.Ordinal)
            .Replace("{default}", choice.SaidAs[choice.Default], StringComparison.Ordinal));
    }

    /// <summary>The file inside the mod's folder that turns every testing feature on (#783). Read only in dev mode
    /// (<see cref="DevModeLogs.TestingOn"/>), and the session script adds it for the length of a session; a release
    /// package never carries it.</summary>
    public const string TestingFile = "opt-in-testing.txt";

    // Set by the session, never read from the file: a testing feature is then on unless the file turns it off.
    private bool TestingOn { get; init; }

    /// <summary>These settings with every testing feature on (a by-ear session) or at its own default.</summary>
    public ModSettings WithTesting(bool on) => this with { TestingOn = on };

    /// <summary>Whether <paramref name="feature"/> speaks, plays and takes its keys (#661). On unless the file turns
    /// it off; a feature marked testing is off unless the file turns it on or the session does (#783);
    /// one marked only-by-hand is off unless the file turns it on (#2055).</summary>
    public bool IsOn(Enum feature)
    {
        var key = SettingKey.Of(feature);
        return key.OnlyByHand ? Toggles.Get(feature, false) : IsOn(feature, key.Testing);
    }

    /// <summary><see cref="IsOn(Enum)"/> for a feature that is, or is not, <paramref name="markedTesting"/>.</summary>
    public bool IsOn(Enum feature, bool markedTesting) => Toggles.Get(feature, !markedTesting || TestingOn);

    /// <summary>Whether <paramref name="cue"/> plays, and its volume as a share of <see cref="SoundCueVolume"/>
    /// (#661).</summary>
    public CueSetting Sound(Cue cue) => Sounds.Get(cue, CueSetting.Default);

    /// <summary>The code the file binds to <paramref name="name"/> in <paramref name="group"/> of its <c>keys</c>
    /// object: a virtual-key code for a name ending in <c>Key</c>, a pad mask for one ending in <c>Button</c> or
    /// <c>Buttons</c>, 0 for none. <paramref name="fallback"/>, the feature's default, when the file has no usable
    /// value (#661).</summary>
    public int Binding(string group, string name, int fallback) => Bindings.Get($"{group}.{name}", fallback);

    /// <summary>The whole number the file gives <paramref name="name"/> in <paramref name="group"/> of its
    /// <c>limits</c> object, such as an angle a feature warns at (#828), or <paramref name="fallback"/>, the feature's
    /// default, when it has no usable one. The feature keeps the value within its own range.</summary>
    public int Limit(string group, string name, int fallback) => Limits.Get($"{group}.{name}", fallback);

    /// <summary>Whether <paramref name="other"/> binds the same keys, for saying when they changed.</summary>
    public bool SameBindings(ModSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Bindings.Equals(other.Bindings);
    }

    /// <summary>These settings with each binding in <paramref name="codes"/> (<c>group.name</c> to its code) set, for
    /// asking what a batch of changes would clash with before it is written (#1166).</summary>
    public ModSettings WithBindings(IEnumerable<KeyValuePair<string, int>> codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        var copy = Bindings.Entries.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        foreach (var (path, code) in codes)
        {
            copy[path] = code;
        }
        return this with { Bindings = new(copy) };
    }

    /// <summary>These settings with each binding in <paramref name="paths"/> (<c>group.name</c>) left unbound (<c>0</c>),
    /// as when it clashes with an earlier action (#755).</summary>
    public ModSettings WithoutBindings(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var unbound = paths.ToList();
        if (unbound.Count == 0)
        {
            return this;
        }
        var copy = Bindings.Entries.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        foreach (var path in unbound)
        {
            copy[path] = 0;
        }
        return this with { Bindings = new(copy) };
    }

    /// <summary>Reads the file's text; null means no file. Anything unusable, whether the whole file or one setting,
    /// gives the default and a line to <paramref name="log"/>. Keys it doesn't know are ignored, so later settings can
    /// share the file. <paramref name="features"/> are the on/off keys it reads, as the feature modules declare them
    /// (#784).</summary>
    public static ModSettings Parse(string? json, SettingCatalogue features, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(features);
        ArgumentNullException.ThrowIfNull(log);
        if (json is null)
        {
            return Defaults;
        }
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                log("settings file is not a JSON object; using defaults");
                return Defaults;
            }
            return new ModSettings
            {
                VoicedLines = ReadMode(document.RootElement, log),
                CheckForUpdates = ReadCheckForUpdates(document.RootElement, log),
                SoundCues = ReadSoundCues(document.RootElement, log),
                SoundCueVolume = ReadSoundCueVolume(document.RootElement, log),
                Welcomed = ReadWelcomed(document.RootElement, log),
                TipsHeard = ReadTipsHeard(document.RootElement, log),
                Toggles = SettingSections.ReadToggles(document.RootElement, features, log),
                Sounds = SettingSections.ReadSounds(document.RootElement, log),
                Bindings = SettingSections.ReadBindings(document.RootElement, log),
                Limits = SettingSections.ReadLimits(document.RootElement, log),
                Choices = SettingSections.ReadChoices(document.RootElement, features, log),
            };
        }
        // A lone surrogate, raw or escaped, is ArgumentException or InvalidOperationException rather than JsonException
        // (found by the property tests, #443).
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            log($"settings file is not valid JSON ({e.Message}); using defaults");
            return Defaults;
        }
    }

    private static VoicedLinesMode ReadMode(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(VoicedLinesKey, out var value))
        {
            return Defaults.VoicedLines;
        }
        // A mode's name in any case, and nothing else: Enum.TryParse would also take "3", " auto" and "auto, nameOnly"
        // (found by the property tests, #443).
        if (value.ValueKind == JsonValueKind.String && Named(value.GetString()) is { } mode)
        {
            return mode;
        }
        log($"settings file: \"{VoicedLinesKey}\" is not one of auto, nameOnly, fullLine, nothing; using auto");
        return Defaults.VoicedLines;
    }

    // JSON true or false only: a string or a number is a typo, so the check stays on and the log says why.
    private static bool ReadCheckForUpdates(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(CheckForUpdatesKey, out var value))
        {
            return Defaults.CheckForUpdates;
        }
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }
        log($"settings file: \"{CheckForUpdatesKey}\" is not true or false; using true");
        return Defaults.CheckForUpdates;
    }

    // JSON true or false only: a string or a number is a typo, so cues stay on and the log says why.
    private static bool ReadSoundCues(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(SoundCuesKey, out var value))
        {
            return Defaults.SoundCues;
        }
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }
        log($"settings file: \"{SoundCuesKey}\" is not true or false; using true");
        return Defaults.SoundCues;
    }

    // A JSON whole number from 0 to 100; a fraction, a string or anything outside the range gives the default.
    private static int ReadSoundCueVolume(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(SoundCueVolumeKey, out var value))
        {
            return Defaults.SoundCueVolume;
        }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var volume) && volume is >= 0 and <= 100)
        {
            return volume;
        }
        log($"settings file: \"{SoundCueVolumeKey}\" is not a whole number from 0 to 100; using {Defaults.SoundCueVolume}");
        return Defaults.SoundCueVolume;
    }

    // JSON true or false; anything else counts as said, so a typo can't make the welcome repeat on every launch.
    private static bool ReadWelcomed(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(WelcomeFlag.Key, out var value))
        {
            return false;
        }
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }
        log($"settings file: \"{WelcomeFlag.Key}\" is not true or false; using true");
        return true;
    }

    // An array of tip ids; anything else is no tips heard, with a log line.
    private static string ReadTipsHeard(JsonElement root, Action<string> log)
    {
        if (!root.TryGetProperty(TipsHeardKey, out var value))
        {
            return string.Empty;
        }
        if (value.ValueKind != JsonValueKind.Array)
        {
            log($"settings file: \"{TipsHeardKey}\" is not a list; using none");
            return string.Empty;
        }
        return string.Join('\n', value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 })
            .Select(item => item.GetString()!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    /// <summary>The JSON array text for a list of tip ids, as the file keeps them.</summary>
    public static string TipsJson(IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return JsonSerializer.Serialize(ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
    }

    private static VoicedLinesMode? Named(string? text)
    {
        foreach (var mode in Enum.GetValues<VoicedLinesMode>())
        {
            if (string.Equals(mode.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return mode;
            }
        }
        return null;
    }
}
