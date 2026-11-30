using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sonar's first-time tips (#1099, <see cref="TipStore"/>): one sentence the first time each kind of thing
/// sounds, saying what the sound is and how the sonar's key works. The key is read from its binding
/// (<see cref="FieldKeys.All"/>), so a rebinding changes the tip; whether the key matters depends on the mode
/// (<see cref="SonarMode"/>): the key only works in held mode. The sounds are those <see cref="Sonar"/> describes: a
/// murmur for people, a shimmer for objects and a breeze for exits. Objects include chests, items and things to
/// examine, so pickups.</summary>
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
        var meaning = kind switch
        {
            SonarKind.People => "That murmur is a person nearby",
            SonarKind.Objects => "That shimmer is an object or a pickup nearby",
            _ => "That breeze is an exit nearby",
        };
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

    // Spoken, so it can't link to the sound legend page (#1085); the settings menu plays every sound.
    private const string WhereToHear = " Hear every sound in the settings menu, under Sounds and volume, Hear the sounds.";
}
