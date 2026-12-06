using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The first action lines of a session say "damage" after the number, then the short form, and the first one
/// asks for a one-time tip (#1577: on 2026-12-04 "Opening Volley: Enemy, 25" left the maintainer unsure what 25 was).
/// Hits are made up; the line shapes are the 2026-12-04 session's.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLineDamageWordTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly HitLines lines;
    private int tips;

    public ActionLineDamageWordTests() => lines = new HitLines(announcer, time, _ => null)
    {
        ActionsOn = () => true,
    };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Attack(string name, params int[] damage)
    {
        lines.ActionStarted();
        lines.Actions.Named(name);
        foreach (var change in damage)
        {
            lines.Observe(new BattleHit(0x50, -change, 500, 1, BattleSide.Enemy));
        }
        lines.Actions.Ended();
    }

    [Fact]
    public void TheFirstLinesSayDamageAfterTheNumberThenTheShortForm()
    {
        lines.Actions.DamageWords = 2;

        Attack("Opening Volley", 25);
        Attack("Opening Volley", 30);
        Attack("Opening Volley", 35);

        Assert.Equal(
            [
                "Opening Volley", "Enemy, 25 damage", "Opening Volley", "Enemy, 30 damage", "Opening Volley",
                "Enemy, 35",
            ],
            Said());
    }

    [Fact]
    public void NoWordIsSaidWhenTheCountIsZero()
    {
        Attack("Opening Volley", 25);

        Assert.DoesNotContain("damage", Said()[1], StringComparison.Ordinal);
    }

    [Fact]
    public void SeveralHitsOnOneTargetSayDamageOnceAfterTheLastNumber()
    {
        lines.Actions.DamageWords = 1;

        Attack("Raging Edge", 50, 60);

        Assert.Equal("Enemy 50, 60 damage.", Said()[1]);
    }

    [Fact]
    public void TheTipIsAskedForAfterEachLineWithDamageAndTheStoreSaysItOnce()
    {
        lines.Actions.Tip = () => tips += announcer.Said.Count;

        Attack("Opening Volley", 25);

        Assert.Equal(2, tips); // Asked once, with the name and the line both said.
    }

    [Fact]
    public void ALineWithoutDamageAsksForNoTip()
    {
        lines.Actions.Tip = () => tips++;
        lines.ActionStarted();
        lines.Actions.Named("Guard");
        lines.Actions.Ended();

        Assert.Equal(0, tips);
    }

    [Fact]
    public void SeveralTargetsSayDamageOnceAfterTheLastNumber()
    {
        lines.Actions.DamageWords = 1;
        lines.Enemies(0x50, [0xa0, 0xb0]);
        lines.ActionStarted();
        lines.Actions.Named("Slam Shatter");
        lines.Observe(new BattleHit(0xa0, -25, 500, 1, BattleSide.Enemy));
        lines.Observe(new BattleHit(0xb0, -30, 500, 1, BattleSide.Enemy));
        lines.Actions.Ended();

        Assert.Equal("25, 30 damage.", Said()[1]);
    }

    [Fact]
    public void AMixedHealAndDamageActionKeepsTheHealNumberWithoutTheWord()
    {
        lines.Actions.DamageWords = 1;
        lines.ActionStarted();
        lines.Actions.Named("Drain");
        lines.Observe(new BattleHit(0x1000, -40, 100, 1, BattleSide.Ally, 0, null, 1));
        lines.Observe(new BattleHit(0x1001, 20, 120, 1, BattleSide.Ally, 1, null, 2));
        lines.Actions.Ended();

        Assert.DoesNotContain("damage", Said()[1], StringComparison.Ordinal);
    }
}
