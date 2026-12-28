using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field's answer to "what does this sound play now?" (#2067, <see cref="INavSoundSource"/>), built on the
/// same <see cref="NavSamples"/> lookups the sonar, wall tones, route pings, landmarks, blocked bump and enemy drone
/// use, and on the settings that change them (<see cref="WallNoise.Choice"/>, <see cref="SightZoneSounds.Choice"/>), so
/// a settings menu row can't play another file than the field.</summary>
public sealed class NavSoundSource(NavSamples samples, Func<ModSettings> settings) : INavSoundSource
{
    /// <summary>The set 1 file name that stands for the enemy drone, whichever sound <c>field.sightZoneSound</c> picks.
    /// </summary>
    public const string EnemyDroneKey = "enemy-drone.wav";

    /// <inheritdoc />
    public (CueSample? Sample, string? File) Resolve(string setOneFile)
    {
        ArgumentNullException.ThrowIfNull(setOneFile);
        var now = settings();
        if (setOneFile.Equals(EnemyDroneKey, StringComparison.OrdinalIgnoreCase))
        {
            var drone = SightZoneSounds.FileName(SightZoneSounds.From(now));
            return samples.Resolve(_ => drone);
        }
        if (setOneFile.Equals(NavSamples.LandmarkFileName, StringComparison.OrdinalIgnoreCase))
        {
            return samples.Resolve(_ => NavSamples.LandmarkFileName);
        }
        if (setOneFile.Equals(NavSamples.BumpFileName(), StringComparison.OrdinalIgnoreCase))
        {
            return samples.Resolve(NavSamples.BumpFileName, gated: false);
        }
        if (WallDirectionOf(setOneFile) is { } direction)
        {
            return Wall(direction, WallNoise.From(now));
        }
        return NavSamples.IsCueFile(setOneFile)
            ? samples.ResolveCue(setOneFile)
            : samples.Resolve(set => NavSoundFiles.WithSet(setOneFile, set));
    }

    // What WallTones.Set plays for each wall sound: the tone's file, the generated noise, or the pad's file with the
    // noise when it is missing. The noise and a pad-less noise have no file.
    private (CueSample? Sample, string? File) Wall(WallDirection direction, WallSound sound) => sound switch
    {
        WallSound.Noise => (WallNoise.Loop(direction), null),
        WallSound.Pad => samples.Resolve(_ => NavSamples.PadFileName(direction), gated: false) is ({ } pad, { } file)
            ? (pad, file)
            : (WallNoise.Loop(direction), null),
        _ => samples.Resolve(set => NavSoundFiles.WithSet(NavSamples.FileName(direction), set)),
    };

    private static WallDirection? WallDirectionOf(string setOneFile) =>
        Enum.GetValues<WallDirection>().Cast<WallDirection?>()
            .FirstOrDefault(direction => NavSamples.FileName(direction!.Value).Equals(setOneFile, StringComparison.OrdinalIgnoreCase));
}
