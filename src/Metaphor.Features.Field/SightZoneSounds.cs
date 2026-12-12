using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the sight-zone warning (#693) plays: three smoother candidates for the maintainer's A/B, after the
/// sizzle tracked well but sounded like "an awful crackling" (by ear 2026-12-01c), the sizzle itself, and the hum. The
/// pulse is the default since the hum sounded piercing and the thump too muffled (by ear 2026-12-05). Each is a loop
/// from <c>tools/Metaphor.NavSounds</c> (ADR 0030), level-matched to the sizzle but for the hum.</summary>
public enum SightZoneSound
{
    /// <summary>A soft G4 tone that swells in and out two and a half times a second: the default (by ear 2026-12-05).
    /// </summary>
    Pulse,

    /// <summary>A muted low double thump, like a slow heartbeat, once a second.</summary>
    Thump,

    /// <summary>A breathy band of noise around 700 Hz over a soft D major chord, rising and falling every two seconds.</summary>
    Swell,

    /// <summary>The first sound: dense short noise bursts.</summary>
    Sizzle,

    /// <summary>A smooth, steady chord of pure tones with a slow shimmer and no noise, <see cref="SightZoneSounds.HumLouderDecibels"/>
    /// louder than the others: the default from 2026-12-03 until it sounded piercing (by ear 2026-12-05).</summary>
    Hum,
}

/// <summary>The setting <c>field.sightZoneSound</c> and each sound's file.</summary>
public static class SightZoneSounds
{
    /// <summary>How much louder the hum is than the others (RMS, decibels): the maintainer asked for it louder (by ear
    /// 2026-12-03).</summary>
    public const double HumLouderDecibels = 6;

    /// <summary>The settings file's <c>field.sightZoneSound</c>: pulse (the default), thump, swell, sizzle or hum.
    /// </summary>
    public static SettingChoice Choice { get; } = new(
        "field", "sightZoneSound", ["pulse", "thump", "swell", "sizzle", "hum"],
        ["pulse", "thump", "swell", "sizzle", "hum"], (int)SightZoneSound.Pulse)
    {
        Spoken = "Sight zone sound",
        Description = "What each enemy pulse (`sightZones`) plays, its first 0.4 seconds: pulse (the default), a soft tone " +
            "that swells in and out; thump, a muted low double thump like a slow heartbeat; swell, a breathy rush " +
            "over a soft chord that rises and falls; sizzle, the first sound, a dense crackle; hum, a smooth, steady " +
            "chord with a slow shimmer, louder than the rest. Testing.",
        Order = 2405,
        DefaultChangedNote = "{default} is now the recommended sight zone sound. Yours stays {saved}. " +
            "To try {default}, change Sight zone sound in settings.",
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
        SightZoneSound.Hum => "sight-zone-hum.wav",
        _ => NavSamples.SightZoneFileName,
    };
}
