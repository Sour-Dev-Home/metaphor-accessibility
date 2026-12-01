using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>A designed cue (#1085, ADR 0030): the file it writes, its loudest sample from 0 to 1 before the centred
/// file's equal-power pan (so the file peaks at about 0.71 of it), and how it is made.
/// Changing a recipe changes its file's bytes, and <c>NavSoundFilesTests</c> fails until the set is rebuilt.</summary>
public sealed record Recipe(string Name, double Peak, Func<double[]> Render);

/// <summary>The designed cues of sound set 1 (#1085, round 1): the sonar's three kinds, the give-up cue and the
/// strike-in-reach cue (#186). Each sonar
/// sound is one note of <see cref="SonarMilliseconds"/> at its kind's pitch, softly attacked and released; the sonar
/// plays the first <c>field.sonarLength</c> of it with its own fades (#1110), silent after the file ends. Any three
/// sonar voices' peaks sum below full scale, so the most the sonar plays at once cannot clip the mixer.</summary>
public static class Recipes
{
    /// <summary>How long each sonar sound lasts: <c>field.sonarLength</c>'s default (#1110).</summary>
    public const int SonarMilliseconds = 500;

    /// <summary>How long the give-up cue lasts: longer than its notes' 150 ms, so it can ring and bend.</summary>
    public const int EnemyGaveUpMilliseconds = 360;

    /// <summary>How long the strike-in-reach cue lasts: its notes' 90 ms and a short ring.</summary>
    public const int StrikeInReachMilliseconds = 240;

    // People are the warm middle, objects bright and high (so quieter for the same loudness), exits low (so louder).
    // Each at most a third, so any three voices (up to two of a kind, field.sonarPerKind) sum below full scale.
    private const double PeoplePeak = 0.32;
    private const double ObjectsPeak = 0.26;
    private const double ExitsPeak = 0.33;

    // The notes' own full-volume peak (CueWave.MaxPeak); its decaying notes already make it gentler than the notice.
    private const double EnemyGaveUpPeak = 0.8;

    // E5, C5, A4 as in CueCatalogue, and a whole tone (2^(-2/12)) for the bend.
    private const double E5 = 659.255;
    private const double C5 = 523.251;
    private const double A4 = 440;
    private const double WholeToneDown = 0.890899;

    // Level-matched to the give-up cue by RMS (#186, NavSoundFilesTests): a bell's quick decay needs a higher peak.
    private const double StrikeInReachPeak = 0.8;

    // D6, A6, D7 as in CueCatalogue.
    private const double D6 = 1174.659;
    private const double A6 = 1760;
    private const double D7 = 2349.318;

    /// <summary>People: a warm marimba note at the people's pitch.</summary>
    public static Recipe SonarPeople { get; } = new(
        NavSamples.FileName(SonarKind.People), PeoplePeak,
        () => Voices.Mallet(
            SonarMilliseconds, [new(Sonar.Hertz(SonarKind.People), 0)], PeoplePeak, attackMilliseconds: 25,
            releaseMilliseconds: 120));

    /// <summary>Objects: a glockenspiel note at the objects' pitch.</summary>
    public static Recipe SonarObjects { get; } = new(
        NavSamples.FileName(SonarKind.Objects), ObjectsPeak,
        () => Voices.Bell(
            SonarMilliseconds, [new(Sonar.Hertz(SonarKind.Objects), 0)], ObjectsPeak, attackMilliseconds: 10,
            releaseMilliseconds: 150));

    /// <summary>Exits: a low, soft wooden pluck at the exits' pitch.</summary>
    public static Recipe SonarExits { get; } = new(
        NavSamples.FileName(SonarKind.Exits), ExitsPeak,
        () => Voices.Pluck(
            Sonar.Hertz(SonarKind.Exits), SonarMilliseconds, ExitsPeak, NavSoundSet.Seed + 70, brightness: 0.35,
            sustain: 0.985, attackMilliseconds: 15, releaseMilliseconds: 120));

    /// <summary>"Enemy lost you": the cue's three falling notes on a soft mallet, struck 70 ms apart so each rings into
    /// the next, all bending down a whole tone over the last 140 ms.</summary>
    public static Recipe EnemyGaveUp { get; } = new(
        NavSamples.EnemyGaveUpFileName, EnemyGaveUpPeak,
        () => Voices.Mallet(
            EnemyGaveUpMilliseconds, [new(E5, 0), new(C5, 70, 0.9), new(A4, 140, 0.85)], EnemyGaveUpPeak,
            attackMilliseconds: 4, releaseMilliseconds: 70, bend: new(220, 360, WholeToneDown)));

    /// <summary>"Strike in reach" (#186): the cue's three rising notes on a bell, struck 30 ms apart so they ring
    /// together into a bright chord, short enough to come and go before the player swings.</summary>
    public static Recipe StrikeInReach { get; } = new(
        NavSamples.StrikeInReachFileName, StrikeInReachPeak,
        () => Voices.Bell(
            StrikeInReachMilliseconds, [new(D6, 0, 0.8), new(A6, 30, 0.9), new(D7, 60)], StrikeInReachPeak,
            attackMilliseconds: 3, releaseMilliseconds: 80));

    /// <summary>Every recipe, sonar first.</summary>
    public static IReadOnlyList<Recipe> All { get; } =
        [SonarPeople, SonarObjects, SonarExits, EnemyGaveUp, StrikeInReach];
}
