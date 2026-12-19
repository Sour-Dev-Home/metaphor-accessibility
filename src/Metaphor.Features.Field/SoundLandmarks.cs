using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The objective key's sound landmark (#2259), only while <see cref="FieldFeature.ObjectiveSoundLandmarks"/>
/// is on: a target within <see cref="Reach"/> of a looping fire or water emitter (<see cref="SoundEmitters"/>) is
/// named with it, "the objective, by the fire", so the player can listen for it on the way.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectiveSoundLandmarks)]
public sealed class SoundLandmarks
{
    /// <summary>How near the target an emitter must stand, across the ground, in game units: 5 steps of the nearby
    /// list's 100 (<see cref="Nearby.UnitsPerStep"/>). The mod's choice: wider than the 300 the guidance report
    /// takes for a feature to explain a waypoint, to allow for <c>at</c> being the model's place rather than the
    /// sound's (the file's offsets are unchecked), and small enough that the sound is near the target rather than
    /// across the room. The emitters' own falloff is unread (most are <c>-1</c>, the cue's own), so how far one carries
    /// is [NEEDS VERIFICATION] (#2196).</summary>
    public const float Reach = 500;

    private readonly Lazy<SoundEmitters> emitters;
    private readonly Func<bool> isOn;

    /// <summary>Landmarks from <paramref name="emitters"/> (read once, on first use while on), on while
    /// <paramref name="isOn"/> says so.</summary>
    public SoundLandmarks(Func<SoundEmitters> emitters, Func<bool> isOn)
    {
        ArgumentNullException.ThrowIfNull(emitters);
        ArgumentNullException.ThrowIfNull(isOn);
        this.emitters = new(emitters);
        this.isOn = isOn;
    }

    /// <summary>"the fire" or "the water" for a target at <paramref name="x"/>, <paramref name="z"/> on field
    /// <paramref name="field"/>, or null with the setting off or no such emitter within <see cref="Reach"/>.</summary>
    public string? Near(string field, float x, float z) => isOn() ? emitters.Value.Near(field, x, z, Reach) : null;

    /// <summary>The target's name with <paramref name="by"/>: "the objective, by the fire".</summary>
    public static string Named(string name, string by) => $"{name}, by {by}";
}
