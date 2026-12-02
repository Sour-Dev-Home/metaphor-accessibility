using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the sight-zone warning (#693) plays: three smoother candidates for the maintainer's A/B, after the
/// sizzle tracked well but sounded like "an awful crackling" (by ear 2026-12-01c), and the sizzle itself. Each is a
/// loop from <c>tools/Metaphor.NavSounds</c> (ADR 0030), level-matched to the sizzle.</summary>
public enum SightZoneSound
{
    /// <summary>A soft G4 tone that swells in and out two and a half times a second.</summary>
    Pulse,

    /// <summary>A muted low double thump, like a slow heartbeat, once a second.</summary>
    Thump,

    /// <summary>A breathy band of noise around 700 Hz over a soft D major chord, rising and falling every two seconds.</summary>
    Swell,

    /// <summary>The first sound: dense short noise bursts.</summary>
    Sizzle,
}

/// <summary>The setting <c>field.sightZoneSound</c> and each sound's file.</summary>
public static class SightZoneSounds
{
    /// <summary>The settings file's <c>field.sightZoneSound</c>: pulse, thump, swell (the default) or sizzle.</summary>
    public static SettingChoice Choice { get; } = new(
        "field", "sightZoneSound", ["pulse", "thump", "swell", "sizzle"], ["pulse", "thump", "swell", "sizzle"],
        (int)SightZoneSound.Swell)
    {
        Spoken = "Sight zone sound",
        Description = "What the enemy sight-zone warning (`sightZones`) plays: pulse, a soft tone that swells in and " +
            "out; thump, a muted low double thump like a slow heartbeat; swell (the default), a breathy rush over a " +
            "soft chord that rises and falls; sizzle, the first sound, a dense crackle. Testing.",
        Order = 2405,
    };

    /// <summary>The sound <paramref name="settings"/> give.</summary>
    public static SightZoneSound From(ModSettings settings) => (SightZoneSound)Choice.From(settings);

    /// <summary>The file <paramref name="sound"/> plays: <c>sight-zone-pulse.wav</c> and so on; the sizzle keeps
    /// <see cref="NavSamples.SightZoneFileName"/>.</summary>
    public static string FileName(SightZoneSound sound) => sound switch
    {
        SightZoneSound.Pulse => "sight-zone-pulse.wav",
        SightZoneSound.Thump => "sight-zone-thump.wav",
        SightZoneSound.Swell => "sight-zone-swell.wav",
        _ => NavSamples.SightZoneFileName,
    };
}
