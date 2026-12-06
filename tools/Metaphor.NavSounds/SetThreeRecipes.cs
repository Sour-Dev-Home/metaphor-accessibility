using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>Sound set 3's sonar (#1085 round 2, the 2026-11-30 decisions): three pitched layers an octave apart, told
/// apart by timbre and rhythm, for an A/B against set 1. Exits are the lowest, one long low tone; objects an octave up,
/// a bell-like hum that swells in and out; people two octaves up, two short marimba notes. The sonar plays these files
/// whole (<see cref="NavSamples.WholeMilliseconds"/>), and the per-kind peaks keep the loudest three the limits allow
/// below full scale, so they can't clip the mixer together.</summary>
public static class SetThreeRecipes
{
    /// <summary>How long the exits' tone lasts.</summary>
    public const int ExitsMilliseconds = 1800;

    /// <summary>How long the objects' swell lasts.</summary>
    public const int ObjectsMilliseconds = 1000;

    /// <summary>How long the people's two notes last.</summary>
    public const int PeopleMilliseconds = 500;

    /// <summary>The set's file number.</summary>
    public const int Set = 3;

    /// <summary>A kind's pitch in set 3: exits E3, objects E4 and people E5, an octave apart.</summary>
    public static double Hertz(SonarKind kind) => kind switch
    {
        SonarKind.People => PeopleHertz,
        SonarKind.Objects => ObjectsHertz,
        _ => ExitsHertz,
    };

    private const double ExitsHertz = 164.814;
    private const double ObjectsHertz = ExitsHertz * 2;
    private const double PeopleHertz = ExitsHertz * 4;

    // Two exits (sonarPerKind's maximum) and one more voice stay under full scale: 2 x 0.33 + 0.30 = 0.96.
    private const double ExitsPeak = 0.33;
    private const double ObjectsPeak = 0.28;
    private const double PeoplePeak = 0.30;

    /// <summary>Exits: a low wooden pluck that rises slowly and rings for 1.8 s.</summary>
    public static Recipe Exits { get; } = new(
        NavSamples.FileName(SonarKind.Exits, Set), ExitsPeak,
        () => Voices.Pluck(
            ExitsHertz, ExitsMilliseconds, ExitsPeak, NavSoundSet.Seed + 80, brightness: 0.3, sustain: 0.997,
            attackMilliseconds: 300, releaseMilliseconds: 600));

    /// <summary>Objects: a glockenspiel's partials held as a hum, swelling in and out over a second with a 3 Hz
    /// tremolo.</summary>
    public static Recipe Objects { get; } = new(
        NavSamples.FileName(SonarKind.Objects, Set), ObjectsPeak,
        () => Voices.Hum(
            ObjectsHertz, ObjectsMilliseconds, Voices.Glockenspiel, ObjectsPeak, tremoloHertz: 3, tremoloDepth: 0.35));

    /// <summary>People: two soft marimba notes, the second 200 ms after the first and a little lighter.</summary>
    public static Recipe People { get; } = new(
        NavSamples.FileName(SonarKind.People, Set), PeoplePeak,
        () => Voices.Mallet(
            PeopleMilliseconds, [new(PeopleHertz, 0), new(PeopleHertz, 200, 0.85)], PeoplePeak,
            attackMilliseconds: 15, releaseMilliseconds: 120));

    /// <summary>How long the pickups' drop lasts.</summary>
    public const int PickupsMilliseconds = 450;

    /// <summary>How long the pickups' drop takes to rise its octave.</summary>
    public const int PickupsGlideMilliseconds = 120;

    // E5, rising an octave to the pickups' E6 (Sonar.Hertz): under the notice cue's 2.8 to 4 kHz, where it sat too near.
    private const double PickupsHertz = 659.255;
    private const double PickupsPeak = 0.26;

    // Almost a pure sine, slowly fading, with a faint octave so small speakers carry it: round where the notice pings.
    private static readonly IReadOnlyList<Overtone> Drop = [new(1, 1, 250), new(2, 0.08, 60)];

    /// <summary>Pickups (#1584, #1704): one soft, round drop that glides up an octave, E5 to E6, over its first
    /// <see cref="PickupsGlideMilliseconds"/>, like a water drop. Set 1's two-note coin chime sounded too like the
    /// notice cue's high see-saw of pings (by ear 2026-12-05, run 3), so set 3 differs from it in timbre (a near-pure
    /// sine, softly attacked, against a bright struck ping), contour (one smooth rise against four alternating steps)
    /// and register (under 1.4 kHz against 2.8 to 4 kHz). Our own synthesis, no sample.</summary>
    public static Recipe Pickups { get; } = new(
        NavSamples.FileName(SonarKind.Pickups, Set), PickupsPeak,
        () => Voices.Struck(
            PickupsMilliseconds, [new(PickupsHertz, 0)], Drop, PickupsPeak, attackMilliseconds: 12,
            releaseMilliseconds: 150, bend: new(0, PickupsGlideMilliseconds, 2)));

    /// <summary>Enemies (#1583): set 1's fluttering hiss (#1159), played whole.</summary>
    public static Recipe Enemies { get; } = Recipes.EnemiesFor(Set);

    /// <summary>The set's recipes, lowest layer first, then the pickup and enemy voices.</summary>
    public static IReadOnlyList<Recipe> All { get; } = [Exits, Objects, People, Pickups, Enemies];
}
