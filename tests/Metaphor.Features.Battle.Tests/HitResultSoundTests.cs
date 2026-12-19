using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The hit result sounds (#2284, the maintainer's decision of 2026-12-19): one sound per action, its most
/// notable result, after the placed hit sounds; <see cref="BattleChoices.HitResult"/> picks words, sounds or both, and
/// sounds leaves out only the words the sound says in full. HP, targets and styles are made up.</summary>
[Trait("Category", "Unit")]
public sealed class HitResultSoundTests
{
    private const long Package = 0x50;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly List<(Cue Cue, long At)> played = [];
    private readonly DateTimeOffset origin;

    public HitResultSoundTests() => origin = time.GetUtcNow();

    private HitLines Lines(HitResultLevel level, bool heard = true)
    {
        var lines = new HitLines(announcer, time, _ => null)
        {
            ActionsOn = () => true,
            ListOn = () => true,
            StyleOn = () => true,
            SlotCue = new PlacedHitCue(new Recording(this)).Play,
        };
        lines.Actions.ResultLevel = () => level;
        lines.Actions.ResultCue = new HitResultCue(new Recording(this)).Play;
        lines.Actions.ResultHeard = _ => heard;
        lines.Actions.EnemyName = hit => hit.Target == 0xb0 ? "Spear Foe" : null;
        lines.Enemies(Package, [0xa0, 0xb0, 0xc0]);
        return lines;
    }

    private static BattleHit Hit(long target, int change, int style = BattleHit.PlainStyle, int kind = 1, int left = 500) =>
        new(target, change, left, kind, BattleSide.Enemy, HpMax: 1000, Style: style);

    private static BattleHit NoNumber(long target, int kind) => new(target, 0, 500, kind, BattleSide.Enemy, HpMax: 1000);

    private static void Action(HitLines lines, params BattleHit[] hits) => Action(lines, null, hits);

    // An action whose start line named the target the player aimed at, when aimed isn't null.
    private static void Action(HitLines lines, string? aimed, params BattleHit[] hits)
    {
        lines.ActionStarted();
        if (aimed is not null)
        {
            lines.Actions.Aimed(aimed, first: true);
        }
        lines.Actions.Named("Slash");
        foreach (var hit in hits)
        {
            lines.Observe(hit);
        }
        lines.Actions.Ended();
    }

    private string Line() => announcer.Said[^1].Text;

    private IEnumerable<Cue> Results() => played.Select(cue => cue.Cue).Where(cue => cue is not (Cue.EnemyHit or
        Cue.AllyHit));

    [Theory]
    [InlineData(new[] { 0, 1, 4 }, HitResult.Weak)] // plain, resist, weak
    [InlineData(new[] { 2, 4, 3 }, HitResult.Weak)] // critical, weak, missed
    [InlineData(new[] { 1, 2 }, HitResult.Critical)] // resist, critical
    [InlineData(new[] { 3, 5, 1 }, HitResult.Nulled)] // missed, nulled, resist
    [InlineData(new[] { 3, 1 }, HitResult.Resist)] // missed, resist
    [InlineData(new[] { 0, 3 }, HitResult.Missed)] // plain, missed
    public void TheMostNotableResultWinsAcrossMixedHits(int[] kinds, HitResult expected)
    {
        BattleHit Made(int kind, int at) => kind switch
        {
            1 => Hit(at, -5, kind: BattleHit.ResistKind),
            2 => Hit(at, -50, BattleHit.CriticalStyle),
            3 => NoNumber(at, BattleHit.MissKind),
            4 => Hit(at, -50, BattleHit.WeakStyle),
            5 => NoNumber(at, BattleHit.NullKind),
            _ => Hit(at, -20),
        };

        Assert.Equal(expected, HitResults.MostNotable(kinds.Select(Made)));
    }

    [Fact]
    public void APlainHitAndAnUnknownResultHaveNone()
    {
        Assert.Null(HitResults.MostNotable([Hit(1, -20), NoNumber(2, BattleHit.UnseenKind)]));
        Assert.Null(HitResults.MostNotable([]));
    }

    [Fact]
    public void WordsPlaysNoResultSoundAndKeepsTheWords()
    {
        var lines = Lines(HitResultLevel.Words);

        Action(lines, Hit(0xb0, -50, BattleHit.WeakStyle));
        time.Advance(1000);

        Assert.Empty(Results());
        Assert.Contains("weak", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void SoundsPlaysTheResultAfterTheHitSoundAndDropsItsWord()
    {
        var lines = Lines(HitResultLevel.Sounds);

        Action(lines, Hit(0xb0, -50, BattleHit.WeakStyle));
        time.Advance(ActionLineCues.ResultAfterMilliseconds - 1);
        Assert.Empty(Results());
        time.Advance(1);

        Assert.Equal([(Cue.EnemyHit, 0), (Cue.HitWeak, ActionLineCues.ResultAfterMilliseconds)], played);
        Assert.DoesNotContain("weak", Line(), StringComparison.Ordinal);
        Assert.Contains("50", Line(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, BattleHit.WeakStyle, 500)]
    [InlineData(null, BattleHit.CriticalStyle, 0)] // ", critical, defeated" keeps ", defeated"
    [InlineData("Spear Foe", BattleHit.WeakStyle, 500)] // the start named it: "50, weak"
    [InlineData("Spear Foe", BattleHit.CriticalStyle, 0)]
    public void SoundsTakesOnlyTheResultWordAndItsCommaOutOfALoneHitsLine(string? aimed, int style, int left)
    {
        var words = Lines(HitResultLevel.Words);
        Action(words, aimed, Hit(0xb0, -50, style, left: left));
        var said = Line();
        var word = style == BattleHit.WeakStyle ? "weak" : "critical";

        var sounds = Lines(HitResultLevel.Sounds);
        Action(sounds, aimed, Hit(0xb0, -50, style, left: left));

        Assert.Contains($", {word}", said, StringComparison.Ordinal);
        Assert.Equal(said.Replace($", {word}", "", StringComparison.Ordinal), Line());
    }

    [Fact]
    public void SoundsKeepsTheWordsWhenTheResultSoundIsMuted()
    {
        var lines = Lines(HitResultLevel.Sounds, heard: false);

        Action(lines, NoNumber(0xa0, BattleHit.MissKind), NoNumber(0xb0, BattleHit.MissKind));

        Assert.Contains("missed", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void ALoneMissTheStartNamedLeavesNoLineInSounds()
    {
        var lines = Lines(HitResultLevel.Sounds);
        Action(lines, "Spear Foe", NoNumber(0xb0, BattleHit.MissKind));

        Assert.Equal([(Cue.HitMissed, 0)], played);
        Assert.Equal("Slash on Spear Foe", Line());
    }

    [Fact]
    public void ALoneMissTheStartDidNotNameKeepsItsWordsInSounds()
    {
        var lines = Lines(HitResultLevel.Sounds);
        Action(lines, NoNumber(0xa0, BattleHit.MissKind));

        Assert.Equal([(Cue.HitMissed, 0)], played);
        Assert.Contains("missed", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void AConditionStaysWhenTheResultWordGoes()
    {
        var lines = Lines(HitResultLevel.Sounds);
        lines.ActionStarted();
        lines.Actions.Named("Slash");
        var hit = Hit(0xb0, -50, BattleHit.WeakStyle);
        lines.Observe(hit);
        lines.Actions.Note(hit, "Anxiety");
        lines.Actions.Ended();

        Assert.Contains("Anxiety", Line(), StringComparison.Ordinal);
        Assert.DoesNotContain("weak", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void BothPlaysTheResultAndKeepsTheWords()
    {
        var lines = Lines(HitResultLevel.Both);

        Action(lines, Hit(0xb0, -50, BattleHit.CriticalStyle));
        time.Advance(1000);

        Assert.Equal([Cue.HitCritical], Results());
        Assert.Contains("critical", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void OneSoundPerActionAfterTheLastHitSoundForSeveralTargets()
    {
        var lines = Lines(HitResultLevel.Both);

        Action(lines, Hit(0xa0, -5, kind: BattleHit.ResistKind), Hit(0xb0, -50, BattleHit.WeakStyle),
            Hit(0xc0, -20));

        var after = 2 * ActionLineCues.SpacingMilliseconds + ActionLineCues.ResultAfterMilliseconds;
        time.Advance(after - 1);
        Assert.Empty(Results());
        time.Advance(1);
        Assert.Equal((Cue.HitWeak, after), Assert.Single(played, cue => cue.Cue != Cue.EnemyHit));
    }

    [Fact]
    public void SoundsKeepsTheWordsWhenTheSoundCannotSayWhichTarget()
    {
        var lines = Lines(HitResultLevel.Sounds);

        Action(lines, Hit(0xa0, -50, BattleHit.WeakStyle), Hit(0xb0, -20), NoNumber(0xc0, BattleHit.NullKind));
        time.Advance(1000);

        Assert.Equal([Cue.HitWeak], Results());
        Assert.Contains("weak", Line(), StringComparison.Ordinal);
        Assert.Contains("nulled", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void SoundsDropsAResultEveryTargetShares()
    {
        var lines = Lines(HitResultLevel.Sounds);

        Action(lines, Hit(0xa0, -50, BattleHit.WeakStyle), Hit(0xb0, -60, BattleHit.WeakStyle));
        time.Advance(1000);

        Assert.Equal([Cue.HitWeak], Results());
        Assert.DoesNotContain("weak", Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnActionThatAllMissedPlaysItsSoundAtOnceWithNoLineInSounds()
    {
        var lines = Lines(HitResultLevel.Sounds);
        var before = announcer.Said.Count;

        Action(lines, NoNumber(0xa0, BattleHit.MissKind), NoNumber(0xb0, BattleHit.MissKind));

        Assert.Equal([(Cue.HitMissed, 0)], played);
        Assert.DoesNotContain(announcer.Said.Skip(before), said => said.Text.Contains("missed", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnknownResultPlaysNoSoundAndKeepsItsWords()
    {
        var lines = Lines(HitResultLevel.Sounds);

        Action(lines, NoNumber(0xb0, BattleHit.UnseenKind));
        time.Advance(1000);

        Assert.Empty(played);
        Assert.Contains("no damage", Line(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, false, HitResultLevel.Words)]
    [InlineData("sounds", false, HitResultLevel.Words)]
    [InlineData("both", false, HitResultLevel.Words)]
    [InlineData("sounds", true, HitResultLevel.Sounds)]
    [InlineData("both", true, HitResultLevel.Both)]
    [InlineData("words", true, HitResultLevel.Words)]
    public void TheSettingActsAsWordsUntilTheTestingSwitchIsOn(string? level, bool on, HitResultLevel expected)
    {
        var catalogue = SettingCatalogue.From([BattleFeature.BattleHitSounds], [BattleChoices.HitResult]);
        var file = level is null
            ? null
            : $$"""{ "speech": { "battleHitResult": "{{level}}", "battleHitSounds": {{(on ? "true" : "false")}} } }""";

        Assert.Equal(expected, BattleChoices.ResultLevel(ModSettings.Parse(file, catalogue, _ => { })));
    }

    [Fact]
    public void EachResultHasItsOwnSoundAndWord()
    {
        var results = Enum.GetValues<HitResult>();

        Assert.Equal(results.Length, results.Select(HitResults.CueOf).Distinct().Count());
        Assert.Equal(["missed", "resist", "nulled", "critical", "weak"], results.Select(HitResults.Word));
        Assert.All(results, result => Assert.True(
            CueCatalogue.For(HitResults.CueOf(result)).Steps.Sum(step => step.Milliseconds) <= 150));
    }

    private sealed class Recording(HitResultSoundTests test) : ICuePlayer
    {
        public void Play(Cue cue) => Play(cue, 0);

        public void Play(Cue cue, double pan) => Play(cue, pan, headShadow: false, sample: null);

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) =>
            test.played.Add((cue, (long)test.time.GetUtcNow().Subtract(test.origin).TotalMilliseconds));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
