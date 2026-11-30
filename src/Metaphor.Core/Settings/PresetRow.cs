namespace Metaphor.Core.Settings;

/// <summary>F2's "Preset" row (#1174, decision 6): Full, Some sight or Most sight, the installer's three
/// (<see cref="SettingPresets"/>), or Custom when the rows a preset sets don't match any of them. Custom is said, never
/// picked. Choosing a preset sets every key the presets set, and asks Yes or No first when the settings are Custom, as
/// the player's own changes would be replaced. A preset turns nothing on that is off by default, so it never turns on a
/// testing feature, and it touches no key the presets don't list, Positions and the speech choice among them.</summary>
public sealed record PresetRow(IReadOnlyList<PlayerSetting> Rows)
    : PlayerSetting(
        SettingsLayout.Help, "Preset",
        "How much the mod says, set in one go: Full, Some sight or Most sight, as the installer asks. It sets only the " +
        "rows the installer's presets set; Custom means those rows match none of them, and choosing a preset then " +
        "asks before replacing them.")
{
    private const string SoundCuesKey = "soundCues";

    /// <summary>The key <see cref="SettingsLayout"/> places it by.</summary>
    public override string Key => SettingsLayout.PresetKey;

    // Each key a preset sets, with how the settings read it; a key whose row isn't listed is left out.
    private IReadOnlyList<(string Key, Func<ModSettings, bool> Read)> Governed =>
    [
        .. SettingPresets.Keys.Select(key => (Key: key, Read: ReadOf(key))).Where(pair => pair.Read is not null)
            .Select(pair => (pair.Key, pair.Read!)),
    ];

    private Func<ModSettings, bool>? ReadOf(string key) =>
        key == SoundCuesKey
            ? settings => settings.SoundCues
            : Rows.OfType<ToggleSetting>().FirstOrDefault(row => row.Key == key && !row.Testing)?.Read;

    private static bool Expected(SettingPreset preset, string key, bool byDefault) => byDefault && !preset.Off.Contains(key);

    private static bool DefaultOf(string key, Func<ModSettings, bool> read) =>
        key == SoundCuesKey ? ModSettings.Defaults.SoundCues : read(ModSettings.Defaults);

    // The index of the first preset every key it sets matches; -1 for Custom.
    private int Current(ModSettings settings)
    {
        var governed = Governed;
        for (var at = 0; at < SettingPresets.All.Count; at++)
        {
            var preset = SettingPresets.All[at];
            if (governed.All(pair => pair.Read(settings) == Expected(preset, pair.Key, DefaultOf(pair.Key, pair.Read))))
            {
                return at;
            }
        }
        return -1;
    }

    public override string Value(ModSettings settings) =>
        Current(settings) is var at && at >= 0 ? SettingPresets.All[at].Spoken : SettingPresets.Custom;

    public override SettingChange? Change(ModSettings settings, int steps)
    {
        var now = Current(settings);
        if (steps == 0 || (now < 0 && steps < 0))
        {
            return null;
        }
        var next = Math.Clamp(now + Math.Sign(steps), 0, SettingPresets.All.Count - 1);
        return next == now ? null : To(settings, now, next);
    }

    public override SettingChange? Activate(ModSettings settings)
    {
        var now = Current(settings);
        return To(settings, now, now < 0 ? 0 : (now + 1) % SettingPresets.All.Count);
    }

    // Only the keys that differ are written; the first is the change and the rest follow it.
    private SettingChange? To(ModSettings settings, int now, int next)
    {
        var preset = SettingPresets.All[next];
        List<SettingChange> changes = [.. Governed
            .Select(pair => (pair.Key, Want: Expected(preset, pair.Key, DefaultOf(pair.Key, pair.Read)), Has: pair.Read(settings)))
            .Where(pair => pair.Want != pair.Has)
            .Select(pair => new SettingChange(pair.Key.Split('.'), pair.Want ? "true" : "false"))];
        if (changes.Count == 0)
        {
            return null;
        }
        return changes[0] with
        {
            Also = changes[1..],
            Ask = now >= 0 ? null
                : $"You have changed settings yourself. Choosing {preset.Spoken} replaces those it sets. Yes or no?",
        };
    }
}
