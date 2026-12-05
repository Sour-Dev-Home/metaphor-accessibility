using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar's first-time tips (#1099, <see cref="TipStore"/>): one sentence the first time each kind of thing
/// sounds, saying what the sound is and how the sonar's key works. The key is read from its binding
/// (<see cref="FieldKeys.All"/>), so a rebinding changes the tip; whether the key matters depends on the mode
/// (<see cref="SonarMode"/>): the key only works in held mode. The tip names the sound the player hears: the active
/// sound set's when <see cref="FieldFeature.SoundFiles"/> is on, else a plain tone. Objects include chests and things to
/// examine, and pickups too while their own voice (<see cref="FieldFeature.PickupVoice"/>, #1584) is off.</summary>
public static class SonarTips
{
    /// <summary>What the sonar calls when a kind first sounds: says its tip once, queued, through <paramref name="tips"/>.</summary>
    public static Action<SonarKind> OnSounded(TipStore tips, Func<ModSettings> settings, IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(tips);
        ArgumentNullException.ThrowIfNull(settings);
        return kind => tips.Say(Id(kind), Text(kind, settings()), announcer);
    }

    /// <summary>The tip's id in the list of tips heard.</summary>
    public static string Id(SonarKind kind) => $"sonar-{kind.ToString().ToLowerInvariant()}";

    /// <summary>The tip for <paramref name="kind"/> under <paramref name="settings"/>.</summary>
    public static string Text(SonarKind kind, ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var meaning = Meaning(kind, settings);
        var keys = FieldKeys.All
            .Select(entry => entry.Key)
            .First(key => key.Key?.Name == "sonarKey")
            .Keys(settings);
        var mode = (SonarMode)Sonar.ModeLimit.From(settings);
        if (keys is null)
        {
            return $"{meaning}.{WhereToHear}";
        }
        return mode == SonarMode.Held
            ? $"{meaning}; the sonar sounds while you hold {keys}.{WhereToHear}"
            : $"{meaning}; in the settings the sonar can sound only while you hold {keys}.{WhereToHear}";
    }

    // What each sound is called, from docs/players/reference/sound-legend.md: plain tones with soundFiles off, else the
    // active set's sounds (1 mallet, bell, pluck; 2 murmur, shimmer, breeze; 3 mallet pair, bell-like hum, long pluck;
    // pickups a two-note chime and enemies a fluttering hiss in sets 1 and 3).
    private static string Meaning(SonarKind kind, ModSettings settings)
    {
        var (sound, what) = kind switch
        {
            SonarKind.People => ("", "a person"),
            SonarKind.Objects => ("", settings.IsOn(FieldFeature.PickupVoice) ? "an object" : "an object or a pickup"),
            SonarKind.Pickups => ("", "something to pick up"),
            SonarKind.Enemies => ("", "an enemy"),
            _ => ("", "an exit"),
        };
        if (settings.IsOn(FieldFeature.SoundFiles))
        {
            sound = (NavSamples.SoundSet.From(settings), kind) switch
            {
                // Sets 1 and 3 share the pickup and enemy sounds; set 2 has their steady loops (#1584, #1583).
                (2, SonarKind.Pickups) => "glitter",
                (2, SonarKind.Enemies) => "low rumble",
                (_, SonarKind.Pickups) => "two-note chime",
                (_, SonarKind.Enemies) => "fluttering hiss",
                (2, SonarKind.People) => "murmur",
                (2, SonarKind.Objects) => "shimmer",
                (2, _) => "breeze",
                (3, SonarKind.People) => "pair of mallet notes",
                (3, SonarKind.Objects) => "bell-like hum",
                (3, _) => "long low pluck",
                (_, SonarKind.People) => "mallet note",
                (_, SonarKind.Objects) => "bell note",
                _ => "low wooden pluck",
            };
        }
        var heard = sound.Length == 0 ? "tone" : sound;
        return kind == SonarKind.People
            ? $"That {heard} shows where people are{GoTo(settings)}"
            : $"That {heard} is {what} nearby";
    }

    // How to walk to a person, from the bound keys (#1506): the next-thing key picks them, the guide key beeps toward
    // them. With no next key bound the sentence is left out.
    private static string GoTo(ModSettings settings)
    {
        var pick = Bound(settings, "nextKey");
        var guide = Bound(settings, "guideKey");
        return (pick, guide) switch
        {
            (not null, not null) => $". To go to someone, pick them with {pick}, then guide with {guide}",
            (null, not null) => $". To go to someone, pick them from the nearby list, then guide with {guide}",
            _ => "",
        };
    }

    private static string? Bound(ModSettings settings, string name) => FieldKeys.All
        .Select(entry => entry.Key)
        .First(key => key.Key?.Name == name)
        .Keys(settings);

    // Spoken, so it can't link to the sound legend page (#1085); the settings menu plays every sound.
    private const string WhereToHear = " Hear every sound in the settings menu, under Sounds and volume, Hear the sounds.";
}
