namespace Metaphor.Core.Cues;

/// <summary>Which file a navigation sound plays (#2067): the one place that turns a sound's set 1 file name, the sound
/// set and the sampled setting into the files to look for, in order. The field (<c>NavSamples</c>), the settings menu's
/// "Hear the sounds" rows and the sonar's tips all ask here, so a row can't play another file than the field and a tip
/// can't name another sound. Set 1 files have no suffix, set 2's end in <c>-b</c> and set 3's in <c>-c</c>
/// (<c>sonar-people.wav</c>, <c>sonar-people-b.wav</c>, <c>sonar-people-c.wav</c>).</summary>
public static class NavSoundFiles
{
    /// <summary>The highest sound set, whose files play whole.</summary>
    public const int WholeSet = 3;

    /// <summary><paramref name="setOneFile"/> in <paramref name="set"/>: <c>sonar-people-c.wav</c> for set 3.</summary>
    public static string WithSet(string setOneFile, int set)
    {
        ArgumentNullException.ThrowIfNull(setOneFile);
        var stem = Path.GetFileNameWithoutExtension(setOneFile);
        return set switch
        {
            2 => $"{stem}-b.wav",
            WholeSet => $"{stem}-c.wav",
            _ => $"{stem}.wav",
        };
    }

    /// <summary>The files to look for, first match wins: the sampled one (<see cref="SampledSounds.FileName(string)"/>
    /// of <paramref name="nameForSet"/>'s set 1 name) in set 3 with <paramref name="sampled"/>, then the set's own, then
    /// set 1's when the set is another. <paramref name="nameForSet"/> gives a sound's file in a set; a sound with one
    /// file for every set ignores it.</summary>
    public static IReadOnlyList<string> Candidates(Func<int, string> nameForSet, int set, bool sampled)
    {
        ArgumentNullException.ThrowIfNull(nameForSet);
        var list = new List<string>(3);
        if (set == SampledSounds.Set && sampled)
        {
            list.Add(SampledSounds.FileName(nameForSet(1)));
        }
        list.Add(nameForSet(set));
        if (set != 1)
        {
            list.Add(nameForSet(1));
        }
        return [.. list.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary><see cref="Candidates(Func{int, string}, int, bool)"/> for a sound with a file in each set.</summary>
    public static IReadOnlyList<string> Candidates(string setOneFile, int set, bool sampled) =>
        Candidates(s => WithSet(setOneFile, s), set, sampled);

    /// <summary>The first of <paramref name="candidates"/> that <paramref name="exists"/> says is there, or null: the
    /// sound is then its plain tone.</summary>
    public static string? Pick(IReadOnlyList<string> candidates, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(exists);
        return candidates.FirstOrDefault(exists);
    }

    /// <summary>What a sonar file sounds like, in a few words: the one table the sonar's tips and the sound legend take
    /// their wording from (<c>docs/players/reference/sound-legend.md</c>). Null for a file it doesn't know.</summary>
    public static string? SoundName(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Names.GetValueOrDefault(file);
    }

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sonar-people.wav"] = "mallet note",
        ["sonar-people-b.wav"] = "murmur",
        ["sonar-people-c.wav"] = "pair of mallet notes",
        ["sampled-sonar-people.wav"] = "marimba note",
        ["sonar-objects.wav"] = "bell note",
        ["sonar-objects-b.wav"] = "shimmer",
        ["sonar-objects-c.wav"] = "bell-like hum",
        ["sonar-exits.wav"] = "low wooden pluck",
        ["sonar-exits-b.wav"] = "breeze",
        ["sonar-exits-c.wav"] = "long low pluck",
        ["sampled-sonar-exits.wav"] = "wooden knock",
        ["sonar-pickups.wav"] = "two-note chime",
        ["sonar-pickups-b.wav"] = "glitter",
        ["sonar-pickups-c.wav"] = "gliding drop",
        ["sonar-enemies.wav"] = "fluttering hiss",
        ["sonar-enemies-b.wav"] = "low rumble",
        ["sonar-enemies-c.wav"] = "fluttering hiss",
    };
}
