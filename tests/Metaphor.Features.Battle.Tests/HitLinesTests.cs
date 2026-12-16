using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Each target a battle action hits is said as it lands, with its target and what it took: "Enemy, 34",
/// "Rowan 20 healed" (#247, #738: the maintainer's call of 2026-11-22, per hit with target, no later summary, no line
/// for a hit with no change). Hits in, announcements out; made-up numbers and names only.</summary>
[Trait("Category", "Unit")]
public sealed class HitLinesTests
{
    private const int Number = 1;
    private const long LongWait = 10_000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly List<BattleSide> cues = [];
    private readonly HitLines lines;

    public HitLinesTests() =>
        lines = new HitLines(announcer, time, unit => unit == 3 ? "Rowan" : null, new Cue(cues));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private static BattleHit Enemy(long target, int change, int left, int kind = Number) =>
        new(target, change, left, kind, BattleSide.Enemy);

    private static BattleHit Ally(int slot, int unit, int change, int left) =>
        new(0x1000 + slot, change, left, Number, BattleSide.Ally, slot, Unit: unit);

    // #2001, the 2026-12-15 session: a Cyc hit a Mage Soldier the cursor had named (defeated), then a second one the
    // cursor never visited, said "Third enemy" though its table row names it.
    private HitLines Listed(Func<long, int?, string?> rowName)
    {
        var listed = new HitLines(announcer, time, _ => null) { ListOn = () => true, RowName = rowName };
        listed.Enemies(1, [0xa0, 0xb0, 0xc0]);
        return listed;
    }

    [Fact]
    public void AnEnemyTheCursorNeverNamedIsSaidByItsRowNameNotItsPlace()
    {
        var listed = Listed((record, _) => record == 0xa0 ? "Boss" : "Soldier");
        listed.NameEnemyAt(1, "Soldier");

        listed.Observe(Enemy(0xb0, -102, 0));
        listed.Observe(Enemy(0xc0, -53, 167));

        Assert.Equal(["Soldier, 2 of 3, 102, defeated", "Soldier, 53"], Said());
    }

    [Fact]
    public void TwoLivingEnemiesSharingANameAreSaidWithTheirPlace()
    {
        var listed = Listed((record, _) => record == 0xa0 ? "Boss" : "Soldier");

        listed.Observe(Enemy(0xc0, -53, 167));

        Assert.Equal(["Soldier, 3 of 3, 53"], Said());
    }

    [Fact]
    public void AnEnemyWhoseNameCannotBeReadStillGetsItsOrdinal()
    {
        var listed = Listed((_, _) => null);

        listed.Observe(Enemy(0xc0, -53, 167));

        Assert.Equal(["Third enemy, 53"], Said());
    }

    [Fact]
    public void ALoneEnemysDamageIsSaidWithItsTarget()
    {
        lines.Observe(Enemy(0xa0, -34, 89));

        Assert.Equal(["Enemy, 34"], Said());
    }

    [Fact]
    public void AMembersDamageIsSaidByNameOrSlot()
    {
        lines.Observe(Ally(0, 3, -20, 89));
        lines.Observe(Ally(1, 5, -30, 60));

        Assert.Equal(["Rowan 20", "Second ally, 30"], Said());
    }

    [Fact]
    public void WithOutcomesOffTheNumberIsSaidAlone()
    {
        var plain = new HitLines(announcer, time, unit => unit == 3 ? "Rowan" : null, outcomesOn: () => false);

        plain.Observe(Ally(0, 3, -40, 0));
        plain.Observe(Enemy(7, -10, 0));

        Assert.Equal(["Rowan 40", "Enemy, 10"], Said());
    }

    // #695: the popup style (sub-kind) of 2026-12-01's session, game build 548ddc95…: 2 on the one critical heard,
    // 4 on each hit that turned a full turn icon half (weak), 1 on the rest.
    private static BattleHit Styled(long target, int change, int left, int style) =>
        new(target, change, left, Number, BattleSide.Enemy, Style: style);

    [Fact]
    public void WithHitStylesOnACriticalAndAWeakHitSayItAfterTheNumber()
    {
        var styled = new HitLines(announcer, time, _ => null) { StyleOn = () => true };

        styled.Observe(Styled(0xa0, -1474, 1526, BattleHit.CriticalStyle));
        styled.Observe(Styled(0xa0, -583, 0, BattleHit.WeakStyle));
        styled.Observe(Styled(0xa0, -10, 0, BattleHit.PlainStyle));

        Assert.Equal(["Enemy, 1474, critical", "Enemy, 583, weak, defeated", "Enemy, 10, defeated"], Said());
    }

    // #1763: kind 0x1000 came after the game's affinity read of 50 for the target and the attack's element, and took
    // about half a plain hit (2026-12-08 run2, build 548ddc95…, docs/findings/battle-hit-kind-resist-logged.md).
    [Fact]
    public void WithHitStylesOnAResistedHitOnAMemberAndAnEnemySaysResist()
    {
        var styled = new HitLines(announcer, time, unit => unit == 3 ? "Rowan" : null) { StyleOn = () => true };

        styled.Observe(new BattleHit(0x1000, -4, 79, BattleHit.ResistKind, BattleSide.Ally, 0, Unit: 3, Style: 1));
        styled.Observe(new BattleHit(0xa0, -34, 0, BattleHit.ResistKind, BattleSide.Enemy, Style: 1));

        Assert.Equal(["Rowan 4, resist", "Enemy, 34, resist, defeated"], Said());
    }

    [Fact]
    public void WithHitStylesOffAResistedHitSaysItsNumberAlone()
    {
        lines.Observe(Enemy(0xa0, -34, 166, BattleHit.ResistKind));

        Assert.Equal(["Enemy, 34"], Said());
    }

    [Fact]
    public void WithHitStylesOffACriticalSaysItsNumberAlone()
    {
        lines.Observe(Styled(0xa0, -1474, 1526, BattleHit.CriticalStyle));

        Assert.Equal(["Enemy, 1474"], Said());
    }

    [Fact]
    public void AHitThatTakesAnAllyToZeroSaysKnockedOutAfterItsNumber()
    {
        lines.Observe(Ally(0, 3, -40, 0));
        lines.Observe(Ally(1, 5, -30, 0));

        Assert.Equal(["Rowan 40, knocked out", "Second ally, 30, knocked out"], Said());
    }

    [Fact]
    public void AHitThatTakesAnEnemyToZeroSaysDefeated()
    {
        lines.Observe(Enemy(0xa0, -52, 0));

        Assert.Equal(["Enemy, 52, defeated"], Said());
    }

    [Fact]
    public void AnAllyLeftWithHpIsNotKnockedOut()
    {
        lines.Observe(Ally(0, 3, -40, 1));

        Assert.Equal(["Rowan 40"], Said());
    }

    [Fact]
    public void AGainFromZeroSaysRevived()
    {
        lines.Observe(Ally(0, 3, 25, 25));

        Assert.Equal(["Rowan 25 healed, revived"], Said());
    }

    [Fact]
    public void AGainOnALivingAllyDoesNotSayRevived()
    {
        lines.Observe(Ally(0, 3, 25, 80));

        Assert.Equal(["Rowan 25 healed"], Said());
    }

    [Fact]
    public void AGainIsSaidAsHealed()
    {
        lines.Observe(Ally(0, 3, 20, 120));

        Assert.Equal(["Rowan 20 healed"], Said());
    }

    [Fact]
    public void EachHitQueuesAfterTheLastAndNoSummaryFollows()
    {
        lines.Observe(Enemy(0xa0, -10, 40));
        lines.Observe(Enemy(0xb0, -12, 30));
        time.Advance(LongWait);

        Assert.Equal(["Enemy, 10", "Second enemy, 12"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void ABattlesHitLinesAreBattleEventsInOneSetAndTheNextBattlesAnother()
    {
        lines.Observe(Enemy(0xa0, -10, 40));
        lines.Observe(Enemy(0xb0, -12, 30));
        lines.BattleOver();
        lines.Observe(Enemy(0xa0, -14, 20));

        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.BattleEvent, said.Kind)); // #1385
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
        Assert.NotSame(announcer.Said[1].Set, announcer.Said[2].Set);
    }

    // #1385 (maintainer, 2026-12-03): a hit set is one action, so each move banner starts a new one.
    [Fact]
    public void EachActionsHitLinesAreOneSetAndTheNextActionsAnother()
    {
        lines.ActionStarted();
        lines.Observe(Enemy(0xa0, -10, 40));
        lines.Observe(Enemy(0xb0, -12, 30));
        lines.ActionStarted();
        lines.Observe(Enemy(0xa0, -14, 26));

        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
        Assert.NotSame(announcer.Said[1].Set, announcer.Said[2].Set);
        Assert.Equal("hits", announcer.Said[2].Set?.Source);
    }

    [Fact]
    public void ThreeHitsOfOneActionAllSpeakThroughThePolicy()
    {
        using var policy = Policy(out var speech, out var progress);
        var hits = new HitLines(policy, time, _ => null);

        progress.Speaking = true;
        hits.ActionStarted();
        hits.Observe(Enemy(0xa0, -10, 40));
        hits.Observe(Enemy(0xb0, -12, 30));
        hits.Observe(Enemy(0xc0, -14, 20));
        Turns(policy, progress, 4);

        Assert.Equal(["Enemy, 10", "Second enemy, 12", "Third enemy, 14"], speech.Said.Select(said => said.Text));
    }

    [Fact]
    public void ANewActionsHitsReplaceTheLastActionsHitsStillWaiting()
    {
        using var policy = Policy(out var speech, out var progress);
        var hits = new HitLines(policy, time, _ => null);

        progress.Speaking = true;
        hits.ActionStarted();
        hits.Observe(Enemy(0xa0, -10, 40));
        hits.Observe(Enemy(0xb0, -12, 30));
        hits.Observe(Enemy(0xc0, -14, 20));
        hits.ActionStarted();
        hits.Observe(Enemy(0xa0, -20, 20));
        hits.Observe(Enemy(0xb0, -22, 8));
        Turns(policy, progress, 6);

        Assert.Equal(["First enemy, 20", "Second enemy, 22"], speech.Said.Select(said => said.Text));
    }

    private readonly StepClock policyClock = new();

    private SpeechPolicy Policy(out RecordingAnnouncer speech, out Progress progress)
    {
        speech = new RecordingAnnouncer();
        progress = new Progress();
        return new SpeechPolicy(speech, progress, () => true, policyClock);
    }

    // Each turn the line speaking ends, the policy says the next waiting one, and that one starts speaking.
    private void Turns(SpeechPolicy policy, Progress progress, int count)
    {
        for (var turn = 0; turn < count; turn++)
        {
            progress.Speaking = false;
            policyClock.Advance(PacedBackend.Settle);
            policy.Flush();
            progress.Speaking = true;
        }
    }

    // Numbered by the order the battle first hit them.
    [Fact]
    public void SeveralEnemiesAreNumberedByTheOrderFirstHit()
    {
        lines.Observe(Enemy(0xa0, -10, 50));
        lines.Observe(Enemy(0xb0, -10, 70));
        lines.Observe(Enemy(0xa0, -20, 30));

        Assert.Equal(["Enemy, 10", "Second enemy, 10", "First enemy, 20"], Said());
    }

    [Theory]
    [InlineData(BattleSide.Ally)]
    [InlineData(BattleSide.Enemy)]
    public void AHitWithNoChangeSaysNothing(BattleSide side)
    {
        lines.Observe(new BattleHit(0xa0, 0, 124, Number, side, side == BattleSide.Ally ? 0 : null, Unit: 3));
        time.Advance(LongWait);

        Assert.Empty(Said());
        Assert.Empty(cues);
    }

    // Which number-less kind is a miss, a block or a drain isn't known yet, so none of them is said.
    [Theory]
    [InlineData(4)]
    [InlineData(0x100)]
    [InlineData(0x200)]
    [InlineData(0)]
    public void AKindWithoutANumberSaysNothing(int kind)
    {
        lines.Observe(Enemy(0xa0, -10, 40, kind));

        Assert.Empty(Said());
    }

    [Fact]
    public void TheSameHitToldTwiceAtOnceIsSaidOnce()
    {
        lines.Observe(Enemy(0xa0, -10, 40));
        time.Advance(HitLines.RepeatMilliseconds - 1);
        lines.Observe(Enemy(0xa0, -10, 40));

        Assert.Equal(["Enemy, 10"], Said());
    }

    // The sound-cue hook point: called with the target's side before its line.
    [Fact]
    public void TheCueHearsEachHitsSideFirst()
    {
        lines.Observe(Ally(1, 5, -3, 50));
        lines.Observe(Enemy(0xa0, -9, 1));

        Assert.Equal([BattleSide.Ally, BattleSide.Enemy], cues);
    }

    [Fact]
    public void TheLineNeverSaysTheHpLeft()
    {
        lines.Observe(Enemy(0xa0, -52, 748));

        Assert.Equal(["Enemy, 52"], Said());
    }

    // A hit with no change is still a hit on that enemy: the status and details keys know it.
    [Fact]
    public void TheKnownEnemiesKeepTheirHpLeftAndMax()
    {
        lines.Observe(new BattleHit(0xa0, -360, 840, Number, BattleSide.Enemy, HpMax: 1200));
        lines.Observe(Enemy(0xb0, 0, 50));

        Assert.Equal(
            [new KnownEnemy("First enemy", 840, 1200, 0xa0), new KnownEnemy("Second enemy", 50, null, 0xb0)],
            lines.KnownEnemies());
    }

    [Fact]
    public void ALongQuietStartsANewBattleThatForgetsItsEnemies()
    {
        lines.Observe(Enemy(0xa0, -10, 50));
        lines.Observe(Enemy(0xb0, -10, 50));
        time.Advance(HitLines.BattleGapMilliseconds + 1);
        lines.Observe(Enemy(0xc0, -10, 30));

        Assert.Equal("Enemy, 10", Said().Last());
        Assert.Equal([new KnownEnemy("Enemy", 30, null, 0xc0)], lines.KnownEnemies());
    }

    // By ear (maintainer, 2026-11-21): "Ally 1 141" sounds like 1141, so a label never puts a digit next to the number.
    [Fact]
    public void ALabelFollowedByANumberNeverPutsTwoDigitRunsTogether()
    {
        var nameless = new HitLines(announcer, time, _ => string.Empty);
        nameless.Observe(Ally(0, 3, -141, 9));
        nameless.Observe(Enemy(0xa0, -52, 9));
        nameless.Observe(Enemy(0xb0, -60, 9));

        Assert.Equal(["First ally, 141", "Enemy, 52", "Second enemy, 60"], Said());
        Assert.All(Said(), line => Assert.DoesNotMatch(@"\d\s+\d", line));
    }

    // A hit's target as another line names it (#164): the hit lines' own label, with no number after it.
    [Fact]
    public void ALabelNamesTheTargetAsTheHitLinesDo()
    {
        lines.Observe(Enemy(0xa0, -52, 9));
        Assert.Equal("Enemy", lines.Label(Enemy(0xa0, 0, 9)));
        lines.Observe(Enemy(0xb0, -60, 9));

        Assert.Equal("Second enemy", lines.Label(Enemy(0xb0, 0, 9)));
        Assert.Equal("Enemy", lines.Label(Enemy(0xc0, 0, 9)));
        Assert.Equal("Rowan", lines.Label(Ally(0, 3, 0, 9)));
        Assert.Equal("Second ally", lines.Label(Ally(1, 5, 0, 9)));
        Assert.Equal("Ally", lines.Label(new BattleHit(0x1000, 0, 9, Number, BattleSide.Ally)));
        Assert.Equal("Target", lines.Label(new BattleHit(0x1000, 0, 9, Number)));
    }

    private sealed class Cue(List<BattleSide> cues) : IHitCue
    {
        public void Before(BattleSide side) => cues.Add(side);
    }
}
