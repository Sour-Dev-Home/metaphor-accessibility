using Metaphor.Core.Settings;

namespace Metaphor.Core.Cues;

/// <summary>The volume of each kind of the mod's own sounds as a share of the master <c>soundCueVolume</c> (#852), each
/// a slider in the settings file's <c>limits.cues</c>, 0 to 100, read when a cue starts and while a tone is held. All
/// default to 100, so every kind plays at the master volume as before. The wall tones and the route pings keep their
/// own levels, <c>limits.field.wallVolume</c> and <c>routePingVolume</c>, which the features apply as they build each
/// tone.</summary>
public static class CueVolumes
{
    /// <summary>The field sonar's sounds (#827, #928) and the landmark chimes (#905).</summary>
    public static SliderLimit Sonar { get; } = new("cues", "sonarVolume", 100, 0, 100, 5)
    {
        Spoken = "Sonar volume",
        Description = "How loud the field sonar's sounds and the landmark chimes are, as a share of " +
            "`soundCueVolume` (the master). Wall " +
            "tones and route pings have their own, `field.wallVolume` and `field.routePingVolume`.",
        Order = 80,
    };

    /// <summary>The guidance beep toward a nearby thing (#183).</summary>
    public static SliderLimit Guidance { get; } = new("cues", "guidanceVolume", 100, 0, 100, 5)
    {
        Spoken = "Guidance beep volume",
        Description = "How loud the guidance beep is, as a share of `soundCueVolume`.",
        Order = 100,
    };

    /// <summary>The one-shot cues, such as the hit sounds and the mark sound.</summary>
    public static SliderLimit Other { get; } = new("cues", "otherVolume", 100, 0, 100, 5)
    {
        Spoken = "Other sounds volume",
        Description = "How loud the one-shot sounds are (hits and the mark sound), as a share of `soundCueVolume`.",
        Order = 110,
    };

    /// <summary>The volume, 0 to 100, <paramref name="settings"/> give the kind of sound on <paramref name="channel"/>;
    /// 100 for a channel whose kind has its own level in the field's limits.</summary>
    public static int For(ToneChannel channel, ModSettings settings) => SliderOf(channel)?.From(settings) ?? 100;

    /// <summary>The slider of the kind of sound on <paramref name="channel"/>, or null for a kind with its own level in the
    /// field's limits.</summary>
    public static SliderLimit? SliderOf(ToneChannel channel) => channel switch
    {
        ToneChannel.Sonar or ToneChannel.SonarSecond or ToneChannel.SonarThird or ToneChannel.Landmark
            or ToneChannel.SightZone or ToneChannel.SightZoneSecond or ToneChannel.SightZoneThird
            or ToneChannel.ScanPulse or ToneChannel.ScanPulseSecond => Sonar,
        ToneChannel.Guidance => Guidance,
        ToneChannel.Bump => Other,
        _ => null,
    };
}
