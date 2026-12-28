using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the enemy drone (#693, #2487) holds: three timbres for the maintainer's A/B, asked for on 2026-12-28 as
/// "a consistent swell or hum, from an instrument, or a pitched drone" after the pulsed marimba could not be heard. Each
/// is a seamless loop from <c>tools/Metaphor.NavSounds</c> (ADR 0030) at
/// <see cref="Metaphor.Core.Cues.EnemyDrone.Hertz"/>, matched to the others in loudness.</summary>
public enum SightZoneSound
{
    /// <summary>A low bowed string, like a cello holding one note: the default, since its bow and its many overtones
    /// place it best and carry over the walls' low noise.</summary>
    Cello,

    /// <summary>A soft, round horn, darker than the cello.</summary>
    Horn,

    /// <summary>A plain warm hum, the smoothest and least like an instrument.</summary>
    Hum,
}

/// <summary>The setting <c>field.sightZoneSound</c> and each sound's file.</summary>
public static class SightZoneSounds
{
    /// <summary>The settings file's <c>field.sightZoneSound</c>: cello (the default), horn or hum. A file that still names
    /// one of the pulsed sounds these replaced (marimba, pulse, thump, swell, sizzle) gives the default, as any level a
    /// choice doesn't know does, so nobody keeps the sound that couldn't be heard; an old "hum", a high shimmer, is now
    /// the warm hum.</summary>
    public static SettingChoice Choice { get; } = new(
        "field", "sightZoneSound", ["cello", "horn", "hum"], ["cello", "horn", "hum"], (int)SightZoneSound.Cello)
    {
        Spoken = "Sight zone sound",
        Description = "What the enemy drone (`sightZones`) holds: cello (the default), a low bowed string; horn, a soft, " +
            "round horn; hum, a plain warm hum. All three are steady, equally loud and at the same low pitches. The " +
            "older pulsed sounds are gone: a file that names one plays the cello, or the new hum for hum. Testing.",
        Order = 2405,
    };

    /// <summary>The sound <paramref name="settings"/> give.</summary>
    public static SightZoneSound From(ModSettings settings) => (SightZoneSound)Choice.From(settings);

    /// <summary>The file <paramref name="sound"/> plays.</summary>
    public static string FileName(SightZoneSound sound) => sound switch
    {
        SightZoneSound.Horn => "enemy-drone-horn.wav",
        SightZoneSound.Hum => "enemy-drone-hum.wav",
        _ => "enemy-drone-cello.wav",
    };
}
