using Metaphor.Core.Settings;

namespace Metaphor.Core.Cues;

/// <summary>A short sound the mod plays to say what just happened, faster than words (#636, ADR 0019). Each one is
/// explained for players in <c>docs/players/reference/sound-cues.md</c>; a new cue is added here and there, with its
/// own key in the settings file's <c>sounds</c> object (#661).</summary>
public enum Cue
{
    /// <summary>One of the player's party was hit: two low notes, falling.</summary>
    [SettingKey("sounds", "allyHit", "Ally hit sound", Description = "Someone in your party was hit.")]
    AllyHit,

    /// <summary>An enemy was hit: two high notes, rising.</summary>
    [SettingKey("sounds", "enemyHit", "Enemy hit sound", Description = "An enemy was hit.")]
    EnemyHit,

    /// <summary>The mark key wrote a marker to the report log (#597): one short high note, then the same again.
    /// </summary>
    [SettingKey("sounds", "mark", "Mark sound", Description = "The mark key wrote a marker.")]
    Mark,

    /// <summary>A field enemy noticed the player (#649): two notes see-sawing twice, like a short siren.</summary>
    [SettingKey("sounds", "enemyNoticed", "Enemy noticed sound", Description = "A field enemy noticed you, from its " +
        "side. Needs `field.enemyAwareness`.")]
    EnemyNoticed,

    /// <summary>A field enemy gave up the search (#649): three notes falling, lower and gentler than the notice.</summary>
    [SettingKey("sounds", "enemyGaveUp", "Enemy gave up sound", Description = "A field enemy gave up the search, " +
        "from its side. Needs `field.enemyAwareness`.")]
    EnemyGaveUp,

    /// <summary>A field enemy came within the strike's reach in front of the player (#186): three quick notes rising an
    /// octave, bright and short.</summary>
    [SettingKey("sounds", "strikeInReach", "Strike in reach sound", Description = "A field enemy is in reach of your " +
        "strike, in front of you, from its side. Needs `field.strikeReach`.")]
    StrikeInReach,

    /// <summary>A field enemy came within reach of the Squad Battle engage (#1583): a low note twice, then a fifth up,
    /// a call rather than the strike's bright climb.</summary>
    [SettingKey("sounds", "squadBattleInReach", "Squad Battle cue sound", Description = "A field enemy is close " +
        "enough to start a Squad Battle, from its side. Needs `field.squadBattleCue`.")]
    SquadBattleInReach,

    /// <summary>A walkable branch leaves the corridor ahead (#2170): two soft notes rising a fourth, from the branch's
    /// side, in the middle for a fork.</summary>
    [SettingKey("sounds", "sidePath", "Side path sound", Description = "An opening on the left or right, from its " +
        "side, or a fork, in the middle. Needs `field.sidePaths` with `field.sidePathSound` set to cue.")]
    SidePath,

    /// <summary>The corridor's floor ends a few steps ahead with no way on (#2170): two low notes falling a fifth.
    /// </summary>
    [SettingKey("sounds", "deadEnd", "Dead end sound", Description = "The floor ends a few steps ahead with no way " +
        "on. Needs `field.sidePaths` with `field.sidePathSound` set to cue.")]
    DeadEnd,
}

/// <summary>One note of a cue: a sine at <paramref name="Hertz"/> for <paramref name="Milliseconds"/>.</summary>
public readonly record struct ToneStep(double Hertz, int Milliseconds);

/// <summary>A cue's notes, played one after the other.</summary>
public sealed record CueTone(IReadOnlyList<ToneStep> Steps);

/// <summary>What each cue sounds like. Cues differ in pitch and direction, so even one heard alone is told apart:
/// allies low and falling, enemies high and rising.</summary>
public static class CueCatalogue
{
    // A4 then D4, a falling fifth: 140 ms.
    private static readonly CueTone AllyHit = new([new ToneStep(440, 70), new ToneStep(294, 70)]);

    // A5 then E6, a rising fifth: 100 ms, shorter and brighter.
    private static readonly CueTone EnemyHit = new([new ToneStep(880, 50), new ToneStep(1320, 50)]);

    // D6 twice with a silent gap (a 0 Hz step), like a pen's click: 110 ms, neither rising nor falling, so it isn't a
    // hit.
    private static readonly CueTone Mark = new([new ToneStep(1175, 40), new ToneStep(0, 30), new ToneStep(1175, 40)]);

    // F6, B5, F6, B5: a tritone see-sawing like a siren, 140 ms, the only cue that turns at every note, so it is told
    // from strike-in-reach's climb and gave-up's fall by shape, and shares no pitch with either (#649).
    private static readonly CueTone EnemyNoticed = new(
        [new ToneStep(1397, 35), new ToneStep(988, 35), new ToneStep(1397, 35), new ToneStep(988, 35)]);

    // E5, C5, A4: a falling third twice, 150 ms, below the notice and evenly paced, so it reads as letting go.
    private static readonly CueTone EnemyGaveUp =
        new([new ToneStep(659, 50), new ToneStep(523, 50), new ToneStep(440, 50)]);

    // D6, A6, D7: an octave climbed in three quick steps, 90 ms, the only three-note rise, so it reads as "go".
    private static readonly CueTone StrikeInReach =
        new([new ToneStep(1175, 25), new ToneStep(1760, 25), new ToneStep(2349, 40)]);

    // C4, C4, G4: a low note twice with a gap, then a fifth up, 150 ms; the lowest cue and the only one that repeats
    // then rises, so it is told from strike-in-reach's high climb (#1583).
    private static readonly CueTone SquadBattleInReach = new(
        [new ToneStep(262, 35), new ToneStep(0, 15), new ToneStep(262, 35), new ToneStep(392, 65)]);

    // C5 then F5, a rising fourth, 80 ms: mid-register and short, so it sits under the speech as a hint (#2170).
    private static readonly CueTone SidePath = new([new ToneStep(523, 40), new ToneStep(698, 40)]);

    // F4 then B-flat 3, a falling fifth, 120 ms: low and falling, "no way on" (#2170).
    private static readonly CueTone DeadEnd = new([new ToneStep(349, 50), new ToneStep(233, 70)]);

    /// <summary>The notes <paramref name="cue"/> plays.</summary>
    public static CueTone For(Cue cue) => cue switch
    {
        Cue.AllyHit => AllyHit,
        Cue.EnemyHit => EnemyHit,
        Cue.Mark => Mark,
        Cue.EnemyNoticed => EnemyNoticed,
        Cue.EnemyGaveUp => EnemyGaveUp,
        Cue.StrikeInReach => StrikeInReach,
        Cue.SquadBattleInReach => SquadBattleInReach,
        Cue.SidePath => SidePath,
        Cue.DeadEnd => DeadEnd,
        _ => throw new ArgumentOutOfRangeException(nameof(cue)),
    };
}
