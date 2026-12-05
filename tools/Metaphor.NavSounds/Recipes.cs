using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>A designed cue (#1085, ADR 0030): the file it writes, its loudest sample from 0 to 1 before the centred
/// file's equal-power pan (so the file peaks at about 0.71 of it), and how it is made.
/// Changing a recipe changes its file's bytes, and <c>NavSoundFilesTests</c> fails until the set is rebuilt.</summary>
public sealed record Recipe(string Name, double Peak, Func<double[]> Render);

/// <summary>The designed cues of sound set 1 (#1085, round 1): the sonar's kinds (pickups #1584 and enemies #1583 shared
/// with set 3), the notice and give-up cues (#649), the strike-in-reach cue (#186) and the Squad Battle cue (#1583). Each first-round sonar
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

    /// <summary>How long the pickup voice lasts: its two notes and a ring.</summary>
    public const int PickupsMilliseconds = 450;

    /// <summary>How long the enemy voice lasts: a slow swell, longer than a sonar note so it reads as a presence.
    /// </summary>
    public const int EnemiesMilliseconds = 800;

    /// <summary>How long the Squad Battle cue lasts: its three notes and a short ring.</summary>
    public const int SquadBattleInReachMilliseconds = 520;

    // People are the warm middle, objects bright and high (so quieter for the same loudness), exits low (so louder).
    // Each at most a third, so any three voices (up to two of a kind, field.sonarPerKind) sum below full scale.
    private const double PeoplePeak = 0.32;
    private const double ObjectsPeak = 0.26;
    private const double ExitsPeak = 0.33;

    /// <summary>How long the notice cue lasts: four quick strikes and a short ring (#649).</summary>
    public const int EnemyNoticedMilliseconds = 300;

    /// <summary>How far apart the notice cue's strikes fall.</summary>
    public const int EnemyNoticedStepMilliseconds = 55;

    // Under the notes' full-volume peak (CueWave.MaxPeak) so the strike and Squad Battle cues stay level-matched to it
    // by RMS at its higher pitches (#649); its decaying notes make it gentler than the notice.
    // The gave-up is 3 dB under its first level, 0.75 (by ear 2026-12-05, run 2, #636).
    private const double EnemyGaveUpPeak = 0.53;
    private const double EnemyNoticedPeak = 0.8;

    // #649, #1159: both awareness cues sit in 2 to 4 kHz, where the music is quietest (maintainer-run analysis,
    // 2026-12-05), on pitches no other cue uses: not the hum's E7 and A7, the strike's D7 or the pickups' B6. The
    // notice see-saws a tritone, B7 and F7, both well above the strike bell's top D7, which it was once confused with
    // (#649, by ear 2026-12-01d); the give-up falls G7, D#7, C7, sharing no pitch with it.
    private const double B7 = 3951.066;
    private const double F7 = 2793.826;
    private const double G7 = 3135.963;
    private const double DSharp7 = 2489.016;
    private const double C7 = 2093.005;
    private const double MinorThirdDown = 0.840896;

    // A clear, quickly fading ping with a faint octave: sharper than the give-up's marimba.
    private static readonly IReadOnlyList<Overtone> Ping = [new(1, 1, 180), new(2, 0.12, 40)];

    // Level-matched to the give-up cue by RMS (#186, NavSoundFilesTests): a bell's quick decay needs a higher peak.
    private const double StrikeInReachPeak = 0.8;

    // D6, A6, D7 as in CueCatalogue.
    private const double D6 = 1174.659;
    private const double A6 = 1760;
    private const double D7 = 2349.318;

    // Bright, so quieter for the same loudness; low, so as loud as the exits. Each at most a third, as the others.
    private const double PickupsPeak = 0.26;
    private const double EnemiesPeak = 0.33;

    // Level-matched to the give-up cue by RMS (#1583, NavSoundFilesTests), as the strike cue.
    private const double SquadBattleInReachPeak = 0.8;

    // B6 above the pickups' E6; C4 and G4 as in CueCatalogue.
    private const double B6 = 1975.533;
    private const double C4 = 261.626;
    private const double G4 = 391.995;

    // Odd partials only, like a struck hollow bar or a coin: unlike the marimba's 4th and the glockenspiel's 2.76th.
    private static readonly IReadOnlyList<Overtone> Coin = [new(1, 1, 220), new(3, 0.22, 90), new(5, 0.08, 50)];

    // The enemy hiss's band (#1159): centred in 2.5 to 4 kHz, where the music is quietest (maintainer-run analysis,
    // 2026-12-05), each of its two band-passes about 1.6 kHz wide there.
    private const double EnemiesHertz = 3150;
    private const double EnemiesDamping = 0.5;

    // Strong low harmonics, slowly fading, like a short horn call.
    private static readonly IReadOnlyList<Overtone> Brass =
        [new(1, 1, 300), new(2, 0.55, 220), new(3, 0.4, 160), new(4, 0.22, 110), new(5, 0.12, 80)];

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

    /// <summary>"Enemy noticed you" (#649): a tritone see-sawing twice, B7 and F7, on a clear ping struck every
    /// <see cref="EnemyNoticedStepMilliseconds"/>, like a short siren.</summary>
    public static Recipe EnemyNoticed { get; } = new(
        NavSamples.EnemyNoticedFileName, EnemyNoticedPeak,
        () => Voices.Struck(
            EnemyNoticedMilliseconds,
            [new(B7, 0), new(F7, EnemyNoticedStepMilliseconds, 0.95), new(B7, 2 * EnemyNoticedStepMilliseconds),
                new(F7, 3 * EnemyNoticedStepMilliseconds, 0.95)],
            Ping, EnemyNoticedPeak, attackMilliseconds: 2, releaseMilliseconds: 60, bend: null));

    /// <summary>"Enemy lost you": three falling notes, G7, D#7, C7 (a C minor chord downwards), on a soft mallet,
    /// struck 70 ms apart so each rings into the next, all bending down a minor third across the whole cue so it
    /// sounds like falling away (by ear 2026-12-05).</summary>
    public static Recipe EnemyGaveUp { get; } = new(
        NavSamples.EnemyGaveUpFileName, EnemyGaveUpPeak,
        () => Voices.Mallet(
            EnemyGaveUpMilliseconds, [new(G7, 0), new(DSharp7, 70, 0.9), new(C7, 140, 0.85)], EnemyGaveUpPeak,
            attackMilliseconds: 4, releaseMilliseconds: 70, bend: new(0, EnemyGaveUpMilliseconds, MinorThirdDown)));

    /// <summary>"Strike in reach" (#186): the cue's three rising notes on a bell, struck 30 ms apart so they ring
    /// together into a bright chord, short enough to come and go before the player swings.</summary>
    public static Recipe StrikeInReach { get; } = new(
        NavSamples.StrikeInReachFileName, StrikeInReachPeak,
        () => Voices.Bell(
            StrikeInReachMilliseconds, [new(D6, 0, 0.8), new(A6, 30, 0.9), new(D7, 60)], StrikeInReachPeak,
            attackMilliseconds: 3, releaseMilliseconds: 80));

    /// <summary>Pickups (#1584): two quick notes a fifth apart, E6 then B6, on a hollow coin-like bar (odd partials
    /// only), above every other sonar voice and unlike the people's warm marimba or the objects' glockenspiel. Sets 1
    /// and 3 share it.</summary>
    public static Recipe SonarPickups { get; } = PickupsFor(1);

    /// <summary>Enemies (#1583, #1159): a high hiss of noise around 3.15 kHz under the old throb's 5 Hz flutter, fading
    /// in over 120 ms and out over 250 ms of its 0.8 s; pitchless, so it is the one sonar voice with no note to clash
    /// with the music's key, and above the music's busy 100 Hz to 1 kHz. Sets 1 and 3 share it.</summary>
    public static Recipe SonarEnemies { get; } = EnemiesFor(1);

    /// <summary>"Squad Battle in reach" (#1583): the cue's low note twice and then a fifth up, on a brassy bar (strong
    /// low harmonics), a call where the strike cue is a bright climb.</summary>
    public static Recipe SquadBattleInReach { get; } = new(
        NavSamples.SquadBattleInReachFileName, SquadBattleInReachPeak,
        () => Voices.Struck(
            SquadBattleInReachMilliseconds, [new(C4, 0, 0.85), new(C4, 110, 0.8), new(G4, 220)], Brass,
            SquadBattleInReachPeak, attackMilliseconds: 6, releaseMilliseconds: 120, bend: null));

    /// <summary>The pickup voice's recipe for sound set <paramref name="set"/>.</summary>
    public static Recipe PickupsFor(int set) => new(
        NavSamples.FileName(SonarKind.Pickups, set), PickupsPeak,
        () => Voices.Struck(
            PickupsMilliseconds, [new(Sonar.Hertz(SonarKind.Pickups), 0, 0.85), new(B6, 90)], Coin, PickupsPeak,
            attackMilliseconds: 4, releaseMilliseconds: 120, bend: null));

    /// <summary>The enemy voice's recipe for sound set <paramref name="set"/>.</summary>
    public static Recipe EnemiesFor(int set) => new(
        NavSamples.FileName(SonarKind.Enemies, set), EnemiesPeak,
        () => Voices.Hiss(
            EnemiesHertz, EnemiesDamping, EnemiesMilliseconds, NavSoundSet.Seed + 150, EnemiesPeak, tremoloHertz: 5,
            tremoloDepth: 0.6, attackMilliseconds: 120, releaseMilliseconds: 250));

    /// <summary>Every recipe, sonar first.</summary>
    public static IReadOnlyList<Recipe> All { get; } =
        [SonarPeople, SonarObjects, SonarExits, SonarPickups, SonarEnemies, EnemyNoticed, EnemyGaveUp, StrikeInReach,
            SquadBattleInReach];
}
