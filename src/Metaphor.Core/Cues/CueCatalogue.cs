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
    [SettingKey("sounds", "enemyNoticed", "Enemy noticed sound", OffByDefault = true, Description = "A field enemy " +
        "noticed you, from its side. Off unless you turn it on. Needs `field.enemyAwareness`.")]
    EnemyNoticed,

    /// <summary>A field enemy gave up the search (#649): three notes falling, lower and gentler than the notice.</summary>
    [SettingKey("sounds", "enemyGaveUp", "Enemy gave up sound", OffByDefault = true, Description = "A field enemy " +
        "gave up the search, from its side. Off unless you turn it on. Needs `field.enemyAwareness`.")]
    EnemyGaveUp,

    /// <summary>A field enemy came within the strike's reach in front of the player (#186): three quick notes rising an
    /// octave, bright and short.</summary>
    [SettingKey("sounds", "strikeInReach", "Strike in reach sound", OffByDefault = true, Description = "A field " +
        "enemy is in reach of your strike, in front of you, from its side. Off unless you turn it on. Needs " +
        "`field.strikeReach`.")]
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

    /// <summary>An action's most notable hit was a weakness (#2284): an octave leap, held at the top.</summary>
    [SettingKey("sounds", "hitWeak", "Weak hit sound", Description = "An action hit a weakness, after the hit " +
        "sound. Needs `speech.battleHitResult` set to sounds or both.")]
    HitWeak,

    /// <summary>An action's most notable hit was a critical (#2284): a very high quick trill, then higher.</summary>
    [SettingKey("sounds", "hitCritical", "Critical hit sound", Description = "An action landed a critical, after the " +
        "hit sound. Needs `speech.battleHitResult` set to sounds or both.")]
    HitCritical,

    /// <summary>An action's most notable hit was nulled (#2284): one low flat note, cut short.</summary>
    [SettingKey("sounds", "hitNulled", "Nulled hit sound", Description = "An action was nulled: it did nothing. " +
        "Needs `speech.battleHitResult` set to sounds or both.")]
    HitNulled,

    /// <summary>An action's most notable hit was resisted (#2284): the weak leap made small, well over an octave
    /// lower.</summary>
    [SettingKey("sounds", "hitResist", "Resisted hit sound", Description = "An action was resisted, after the hit " +
        "sound. Needs `speech.battleHitResult` set to sounds or both.")]
    HitResist,

    /// <summary>An action's most notable result was a miss (#2284): a fast swoop down.</summary>
    [SettingKey("sounds", "hitMissed", "Missed hit sound", Description = "An action missed. Needs " +
        "`speech.battleHitResult` set to sounds or both.")]
    HitMissed,

    /// <summary>A member gained an archetype (#625): a major chord climbed from C5, a breath, then the octave on top.
    /// </summary>
    [SettingKey("sounds", "newArchetype", "New archetype sound", Description = "A member gained an archetype, as its " +
        "line is queued. Needs `speech.newArchetype`.")]
    NewArchetype,

    /// <summary>The screen reader takes the mod's lines but speaks none (#2502, <c>UnspokenSpeech</c>): two bursts of a
    /// fast ring, like an old telephone, the only long cue.</summary>
    [SettingKey("sounds", "linesNotSpoken", "Lines not spoken sound", Description = "NVDA takes the mod's " +
        "lines but isn't speaking them, most likely in sleep mode. At most once a minute, until it speaks again.")]
    LinesNotSpoken,

    /// <summary>The details key was pressed in a scene or movie with nothing to read (#2519): one dull knock, the
    /// quietest cue.</summary>
    [SettingKey("sounds", "nothingToRead", "Nothing to describe sound", Description = "You pressed the details key " +
        "(F3, or R3 on the pad) in a scene or movie with nothing to read. Needs `speech.sceneDescriptions`.")]
    NothingToRead,
}

/// <summary>One note of a cue: a sine at <paramref name="Hertz"/> for <paramref name="Milliseconds"/>.</summary>
public readonly record struct ToneStep(double Hertz, int Milliseconds);

/// <summary>A cue's notes, played one after the other.</summary>
public sealed record CueTone(IReadOnlyList<ToneStep> Steps)
{
    /// <summary>The peak as a share of the cue volume's, 0 to 1, for a cue meant to be quieter than the rest.</summary>
    public double Level { get; init; } = 1;

    /// <summary>How fast each note dies away, as the milliseconds it takes to fall to about a third (1/e); 0 holds it.
    /// </summary>
    public double DecayMilliseconds { get; init; }
}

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

    // The hit results (#2284): each 150 ms or less, as every cue is (CueWaveTests; the research allows 250), told
    // apart by rhythm and shape more than pitch (the sound palette's rule,
    // docs/contributors/explanation/sound-vocabulary-scan-rumble-research.md#battle-earcons-2284), and none shaped
    // like the hit sounds' single fifth.

    // C6 then C7, an octave leap held at the top, 120 ms: the brightest single rise, "weak".
    private static readonly CueTone HitWeak = new([new ToneStep(1047, 30), new ToneStep(2093, 90)]);

    // C7 and E7 trilled twice, then G7: 140 ms, the highest cue and the only trill, a sharp accent, "critical".
    private static readonly CueTone HitCritical = new([
        new ToneStep(2093, 20), new ToneStep(2637, 20), new ToneStep(2093, 20), new ToneStep(2637, 20),
        new ToneStep(3136, 60)]);

    // G3 alone, 90 ms: the only single-note cue, flat and low, a dull stop, "nulled".
    private static readonly CueTone HitNulled = new([new ToneStep(196, 90)]);

    // G4 then C5, the weak leap's shape made small and low, 120 ms: "resist".
    private static readonly CueTone HitResist = new([new ToneStep(392, 40), new ToneStep(523, 80)]);

    // Eight quick steps falling two octaves, 15 ms each, 120 ms: a swoop with no note to hold on to, "missed".
    private static readonly CueTone HitMissed = new([
        new ToneStep(1568, 15), new ToneStep(1319, 15), new ToneStep(1047, 15), new ToneStep(880, 15),
        new ToneStep(698, 15), new ToneStep(587, 15), new ToneStep(466, 15), new ToneStep(392, 15)]);

    // C5, E5, G5, a breath, C6: 150 ms, the only cue climbing a major chord, in the middle register below the strike's
    // three-step octave (D6 up), and the only rise with a gap before its top: a small fanfare, "gained" (#625).
    private static readonly CueTone NewArchetype = new([
        new ToneStep(523, 30), new ToneStep(659, 30), new ToneStep(784, 30), new ToneStep(0, 15),
        new ToneStep(1047, 45)]);

    // D-sharp 5 and G5 in turn, 25 ms each, ten in a burst, two bursts 150 ms apart: 650 ms, an old telephone ringing
    // twice (#2502). Over four times as long as any other cue, since no line is being spoken for it to hold up;
    // that and its two bursts tell it from the notice's single high see-saw and the critical's trill.
    private static readonly CueTone LinesNotSpoken = new([.. Ring, new ToneStep(0, 150), .. Ring]);

    // One falling knock, 260 Hz to 130 Hz, dying away as it goes, 70 ms, at under half the other cues' peak: a "thunk"
    // with no tune, so it reads as "nothing here" and not as news (#2519). Nulled is as low, but held and louder.
    private static readonly CueTone NothingToRead = new([new ToneStep(260, 15), new ToneStep(130, 55)])
    {
        Level = 0.45,
        DecayMilliseconds = 22,
    };

    private static IEnumerable<ToneStep> Ring =>
        Enumerable.Range(0, 10).Select(n => new ToneStep(n % 2 == 0 ? 622 : 784, 25));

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
        Cue.HitWeak => HitWeak,
        Cue.HitCritical => HitCritical,
        Cue.HitNulled => HitNulled,
        Cue.HitResist => HitResist,
        Cue.HitMissed => HitMissed,
        Cue.NewArchetype => NewArchetype,
        Cue.LinesNotSpoken => LinesNotSpoken,
        Cue.NothingToRead => NothingToRead,
        _ => throw new ArgumentOutOfRangeException(nameof(cue)),
    };
}
