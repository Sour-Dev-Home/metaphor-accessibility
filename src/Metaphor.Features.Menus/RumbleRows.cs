using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>One rumble row in "Hear the sounds" (#2288): its name, what it means, and the pattern the field plays for it.
/// </summary>
public sealed record RumbleEntry(string Spoken, string Meaning, string Description, RumblePattern Pattern);

/// <summary>The rumble rows at the end of "Hear the sounds" (#2288, the gallery's rumble row from #2286): each plays its
/// cue's controller rumble on focus, and again on Enter, A, Left or Right, as the sound rows do, so a player can feel
/// each pattern and set <c>rumbleStrength</c> from the pad without walking to a drop. A row passes the rumble switch and
/// strength (<see cref="RumbleSettings.Behind"/>) but not each cue's own switch, so every pattern can be felt before
/// turning its cue on.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SoundLibrary)]
public sealed class RumbleRows
{
    /// <summary>What a row says while <see cref="RumbleSetting.Rumble"/> is off: nothing would be felt.</summary>
    public const string OffMeaning = "Controller rumble is off; turn it on to feel this";

    private readonly IPadRumble rumble;

    /// <summary>Every rumble cue, as the field plays it.</summary>
    public static IReadOnlyList<RumbleEntry> Entries { get; } =
    [
        new("Rumble: drop", "One low thump", "Drop rumble: a drop ahead that is said also gives one low thump on " +
            "the controller.", RumblePatterns.Fall),
        new("Rumble: high drop", "Two harder thumps", "A high drop ahead gives two harder low thumps, with drop " +
            "rumble on.", RumblePatterns.High),
        new("Rumble: edge", "One short high buzz", "An edge with no floor found below gives a short buzz on the " +
            "controller's high motor, with drop rumble on.", RumblePatterns.Edge),
        new("Rumble: blocked bump", "One short low thump", "Blocked bump rumble: pushing against something in the " +
            "field gives a short low thump with the bump sound.", RumblePatterns.Bump),
        new("Rumble: guidance heartbeat", "Slow far away, quicker as you near the target", "Guidance heartbeat " +
            "rumble: while guidance beeps, a soft low pulse that quickens as you near the target. This plays it far " +
            "away, within 30 steps, then within 10, about eight seconds.", RumblePatterns.HeartbeatDemo),
    ];

    /// <summary>Rows that play on <paramref name="rumble"/>, the feature's own rumble.</summary>
    public RumbleRows(IPadRumble rumble)
    {
        ArgumentNullException.ThrowIfNull(rumble);
        this.rumble = rumble;
    }

    /// <summary>The rows to append to the sound library's.</summary>
    public IReadOnlyList<PlayerSetting> Rows() => [.. Entries.Select(entry => (PlayerSetting)new Row(this, entry))];

    /// <summary>Plays <paramref name="entry"/>'s pattern once.</summary>
    public void Play(RumbleEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        rumble.Play(entry.Pattern);
    }

    private sealed record Row(RumbleRows Library, RumbleEntry Entry)
        : PlayerSetting(SoundLibrary.Section, Entry.Spoken, Entry.Description), IPreviewRow
    {
        // In Sounds and volume, "Hear the sounds" (#1174), after the sound rows.
        public override string Key => SettingsLayout.HearTheSoundsKey;

        public override string Value(ModSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return settings.IsOn(RumbleSetting.Rumble) ? Entry.Meaning : OffMeaning;
        }

        public override SettingChange? Change(ModSettings settings, int steps) => null;

        public void Preview() => Library.Play(Entry);
    }
}
