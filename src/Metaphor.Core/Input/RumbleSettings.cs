using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>Core's rumble switch (#2288): every feature's rumble passes it, in <see cref="Features.FeatureOutputs"/>;
/// the field project lists it, beside the cues that use it.</summary>
public enum RumbleSetting
{
    /// <summary>All the mod's controller rumble, over each cue's own switch (XAG 110: an off switch and a strength;
    /// <c>docs/contributors/explanation/sound-vocabulary-scan-rumble-research.md</c>).</summary>
    [SettingKey("field", "rumble", "Controller rumble", Testing = true, Order = 2252, Description = "Lets the mod " +
        "rumble the controller for the cues that have their own rumble switch (`bumpRumble`, `dropRumble`, " +
        "`beaconRumble`), always alongside their sound or words, never instead. Off turns all of them off. Its strength is " +
        "`field.rumbleStrength` in `limits`. The mod drives an Xbox-style (XInput) controller itself, so the game's " +
        "Controller Vibration setting may not turn it off; a PlayStation or Switch controller rumbles only through " +
        "Steam Input, which is not yet checked.")]
    Rumble,
}

/// <summary>The rumble's strength slider (#2288), and the gate and scale every feature's rumble passes.</summary>
public static class RumbleSettings
{
    /// <summary>The settings file's <c>limits.field.rumbleStrength</c>, in percent of each cue's own strength.</summary>
    public static SliderLimit Strength { get; } = new("field", "rumbleStrength", 100, 10, 100, 10)
    {
        Spoken = "Rumble strength",
        Description = "How hard the mod's controller rumble (`rumble`) is, in percent of each cue's own strength.",
        Order = 105,
    };

    /// <summary>A rumble over <paramref name="inner"/> that plays only while <see cref="RumbleSetting.Rumble"/> is on
    /// in <paramref name="settings"/>, at <see cref="Strength"/>, both read at each pattern so a changed file applies at
    /// once.</summary>
    public static IPadRumble Behind(Func<ModSettings> settings, IPadRumble inner)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(inner);
        return new SettingsRumble(settings, inner);
    }

    private sealed class SettingsRumble(Func<ModSettings> settings, IPadRumble inner) : IPadRumble
    {
        public void Play(RumblePattern pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            var now = settings();
            if (now.IsOn(RumbleSetting.Rumble))
            {
                inner.Play(pattern.Scaled(Strength.From(now) / 100.0));
            }
        }
    }
}
