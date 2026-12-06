using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The hit that defeats the last enemy says its action line at once (#1668): in the maintainer's 2026-12-05
/// session (game build 548ddc95…, Steam 18330018) the last enemy's defeating hit landed at 1408122 ms and its line waited
/// for the victory layout at 1411166 ms. HP and order replay that hit (1034 damage, 888 max, weak, third of three);
/// the other enemies' numbers and the move's name are made up.</summary>
[Trait("Category", "Unit")]
public sealed class BattleWinningHitTests
{
    private const int Number = 1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly HitLines lines;

    public BattleWinningHitTests() => lines = Lines(list: true);

    private HitLines Lines(bool list) =>
        new(announcer, time, _ => null)
        {
            ActionsOn = () => true,
            StyleOn = () => true,
            ListOn = () => list,
        };

    // Lines said before this count were the setup's.
    private int setup;

    private List<string> Said() => [.. announcer.Said.Skip(setup).Select(said => said.Text)];

    private static BattleHit Enemy(long target, int change, int left, int style = BattleHit.PlainStyle) =>
        new(target, change, left, Number, BattleSide.Enemy, HpMax: 888, Style: style);

    // The first two enemies defeated earlier in the battle, each by its own action.
    private void FirstTwoDefeated(HitLines hits)
    {
        hits.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        hits.ActionStarted();
        hits.Observe(Enemy(0xa0, -900, 0));
        hits.ActionStarted();
        hits.Observe(Enemy(0xb0, -900, 0));
        hits.ActionStarted();
        setup = announcer.Said.Count;
    }

    [Fact]
    public void TheLastEnemysDefeatingHitSaysItsLineAtOnce()
    {
        FirstTwoDefeated(lines);
        lines.Actions.Named("Zap");

        lines.Observe(Enemy(0xc0, -1034, 0, BattleHit.WeakStyle));

        Assert.Equal(["Zap", "Third enemy, 1034, weak, defeated"], Said());
    }

    [Fact]
    public void TheVictoryAfterItSaysTheLineOnlyOnce()
    {
        FirstTwoDefeated(lines);
        lines.Actions.Named("Zap");
        lines.Observe(Enemy(0xc0, -1034, 0, BattleHit.WeakStyle));

        lines.BattleOver();

        Assert.Equal(["Zap", "Third enemy, 1034, weak, defeated"], Said());
    }

    [Fact]
    public void ADefeatWithAnEnemyStandingWaitsForTheActionsEnd()
    {
        // Hits of one action land about 130 to 170 ms apart (1290648 to 1291049 ms), so a defeat before the last
        // target's hit must not split the line.
        lines.Enemies(0x50, [0xa0, 0xb0, 0xc0]);
        lines.ActionStarted();
        lines.Actions.Named("Sweep");
        lines.Observe(Enemy(0xa0, -900, 0));

        Assert.Equal(["Sweep"], Said());

        lines.Observe(Enemy(0xb0, -100, 788));
        lines.Actions.Ended();

        Assert.Equal(2, Said().Count); // The name, then the one line.
    }

    [Fact]
    public void AnAreaHitThatDefeatsEveryEnemySaysOneLine()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        lines.ActionStarted();
        lines.Actions.Named("Sweep");
        lines.Observe(Enemy(0xa0, -900, 0));
        lines.Observe(Enemy(0xb0, -900, 0));

        Assert.Equal(["Sweep", "900, 900. All defeated."], Said());
    }

    [Fact]
    public void AnEnemyNotYetHitCountsAsStanding()
    {
        lines.Enemies(0x50, [0xa0, 0xb0]);
        lines.ActionStarted();
        lines.Actions.Named("Zap");

        lines.Observe(Enemy(0xa0, -900, 0));

        Assert.Equal(["Zap"], Said());
    }

    [Fact]
    public void ALaterHitOnAnEnemyAlreadyAtZeroKeepsOneLine()
    {
        FirstTwoDefeated(lines);
        lines.Actions.Named("Zap");
        lines.Observe(Enemy(0xc0, -1034, 0));

        // An overkill popup, if the game shows one, isn't another win: it waits for the action's end.
        lines.Observe(Enemy(0xc0, -50, 0));

        Assert.Equal(["Zap", "Third enemy, 1034, defeated"], Said());
    }

    [Fact]
    public void ANextBattleWithNoListYetWaitsAsBefore()
    {
        FirstTwoDefeated(lines);
        lines.Observe(Enemy(0xc0, -1034, 0));
        lines.BattleOver();
        setup = announcer.Said.Count;
        lines.ActionStarted();
        lines.Actions.Named("Zap");

        lines.Observe(Enemy(0xd0, -900, 0));

        Assert.Equal(["Zap"], Said());
    }

    [Fact]
    public void WithoutTheEnemyListTheLineWaitsAsBefore()
    {
        // Only the enemies hit are known then, so one defeat can't tell the battle is won.
        var unlisted = Lines(list: false);
        unlisted.ActionStarted();
        unlisted.Actions.Named("Zap");

        unlisted.Observe(Enemy(0xc0, -1034, 0, BattleHit.WeakStyle));

        Assert.Equal(["Zap"], Said());
    }
}
