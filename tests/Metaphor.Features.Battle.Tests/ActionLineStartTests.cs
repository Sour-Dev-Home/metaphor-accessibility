using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>An action's skill and target are said at its move banner, the result alone after its hits (#1709, the
/// maintainer's decision of 2026-12-05). Replays the maintainer's run 3 of 2026-12-05 (game build 548ddc95…, Steam
/// 18330018): the target said, the confirm press, the move banner (<c>BattleMessageShow kind=0</c>) about 65 ms later,
/// the hit about 1.55 s after the banner, all in silence until the whole line 400 ms after the hit. Records, styles and
/// numbers are the log's; names are placeholders.</summary>
[Trait("Category", "Unit")]
public sealed class ActionLineStartTests
{
    private const long Spear = 0x13cb6f000, Sword = 0x13cb6f330, Bow = 0x13cb6f670, Package = 0x50;

    private readonly ManualTime time = new();
    private readonly TimedAnnouncer announcer;
    private readonly HitLines lines;
    private long now;

    public ActionLineStartTests()
    {
        announcer = new TimedAnnouncer(() => now);
        lines = new HitLines(announcer, time, _ => null) { ActionsOn = () => true, StyleOn = () => true, ListOn = () => true };
        lines.Actions.DamageWords = ActionLines.DamageWordLimit;
        lines.Enemies(Package, [Spear, Sword, Bow]);
    }

    // Moves the clock to the logged millisecond in 10 ms steps, so a settle fires at its own time.
    private void At(long logged)
    {
        while (now < logged)
        {
            var step = Math.Min(10, logged - now);
            now += step;
            time.Advance(step);
        }
    }

    // The target line said an enemy at its place, as TargetNames hands it on, Resolved and Aimed.
    private void Aim(int place, string name)
    {
        lines.NameEnemyAt(place, name);
        lines.Actions.Aimed(name, first: true);
    }

    // The move banner: a new action, its skill named.
    private void Banner(long logged, string move)
    {
        At(logged);
        lines.ActionStarted();
        lines.Actions.Named(move);
    }

    private static BattleHit Enemy(long record, int change, int left, int style, int kind = 1) =>
        new(record, change, left, kind, BattleSide.Enemy, HpMax: 1200, Style: style);

    private List<(long At, string Text)> Said() => [.. announcer.Said.Select(said => (said.At, said.Line.Text))];

    [Fact]
    public void RunThreesFirstActionSaysTheSkillAndTargetAtTheBannerAndTheResultAfterTheHit()
    {
        At(140040);
        Aim(0, "Spear Foe");
        Banner(141621, "Move A");
        At(143169);
        lines.Observe(Enemy(Spear, -533, 667, BattleHit.WeakStyle));
        At(144000);

        Assert.Equal(
            [(141621L, "Move A on Spear Foe"), (143169L + ActionLines.SettleMilliseconds, "533 damage, weak")], Said());
    }

    [Fact]
    public void RunThreesDefeatSaysTheResultWithoutTheSkillOrTarget()
    {
        // The same battle: the enemy package again, as earlier actions kept it within the battle gap.
        At(317000);
        lines.Enemies(Package, [Spear, Sword, Bow]);
        At(317068);
        Aim(2, "Bow Foe");
        Banner(317735, "Move A");
        At(319271);
        lines.Observe(Enemy(Bow, -451, 0, BattleHit.WeakStyle));
        At(320000);

        Assert.Equal(
            [(317735L, "Move A on Bow Foe"), (319271L + ActionLines.SettleMilliseconds, "451 damage, weak, defeated")],
            Said());
    }

    [Fact]
    public void TheStartLineIsQueuedLastingAndInItsOwnSetSoNeitherTheResultNorTheHitCutsIt()
    {
        lines.Actions.Aimed("Spear Foe", first: true);
        Banner(1000, "Move A");
        At(2500);
        lines.Observe(Enemy(Spear, -40, 960, BattleHit.PlainStyle));
        At(3000);

        var start = announcer.Said[0].Line;
        var result = announcer.Said[1].Line;
        Assert.False(start.Interrupt);
        Assert.True(start.Lasting);
        Assert.False(result.Interrupt);
        Assert.NotNull(start.Set);
        Assert.NotEqual(start.Set, result.Set);
    }

    [Fact]
    public void AMissOnTheNamedTargetSaysOnlyMissed()
    {
        Aim(1, "Sword Foe");
        Banner(1000, "Move A");
        At(2500);
        lines.Observe(Enemy(Sword, 0, 1200, BattleHit.PlainStyle, kind: BattleHit.MissKind));
        At(3000);

        Assert.Equal(["Move A on Sword Foe", "Missed."], Said().Select(said => said.Text));
    }

    [Fact]
    public void AHitOnAnotherEnemyThanTheOneNamedKeepsItsName()
    {
        Aim(0, "Spear Foe");
        Banner(1000, "Move A");
        At(2500);
        lines.Observe(Enemy(Bow, -533, 667, BattleHit.PlainStyle));
        At(3000);

        Assert.Equal(["Move A on Spear Foe", "Third enemy, 533 damage"], Said().Select(said => said.Text));
    }

    [Fact]
    public void SeveralHitsOnTheNamedTargetSayOnlyTheNumbersAndItsBar()
    {
        Aim(0, "Spear Foe");
        Banner(1000, "Move A");
        At(2500);
        lines.Observe(Enemy(Spear, -300, 900, BattleHit.PlainStyle));
        lines.Observe(Enemy(Spear, -300, 600, BattleHit.PlainStyle));
        At(3000);

        Assert.Equal(["Move A on Spear Foe", "300, 300 damage. About 4 eighths left."], Said().Select(said => said.Text));
    }

    [Fact]
    public void TheSameBannerAgainBeforeAnyHitSaysNothingMore()
    {
        Aim(0, "Spear Foe");
        Banner(1000, "Move A");
        // Shown again within BattleBanners.RepeatMilliseconds: no ActionStarted, only the name.
        At(1100);
        lines.Actions.Named("Move A");
        At(2500);
        lines.Observe(Enemy(Spear, -40, 960, BattleHit.PlainStyle));
        At(3000);

        Assert.Equal(["Move A on Spear Foe", "40 damage"], Said().Select(said => said.Text));
    }

    [Fact]
    public void ABannerBeforeTheLastActionSettledSaysThatResultFirstWithItsOwnTarget()
    {
        Aim(0, "Spear Foe");
        Banner(1000, "Move A");
        At(2500);
        lines.Observe(Enemy(Spear, -40, 960, BattleHit.PlainStyle));
        At(2600);
        // Not through ActionStarted, as a banner shown again within BattleBanners.RepeatMilliseconds is.
        lines.Actions.Named("Move B");

        Assert.Equal(["Move A on Spear Foe", "40 damage", "Move B"], Said().Select(said => said.Text));
    }

    [Fact]
    public void ASkillOnAllEnemiesNamesThemAllAtTheStartAndKeepsTheResultsPerTarget()
    {
        lines.Actions.Aimed("Spear Foe", first: true);
        lines.Actions.Aimed("Bow Foe", first: false);
        lines.Actions.Aimed("all enemies", first: true);
        Banner(1000, "Move B");
        At(2500);
        lines.Observe(Enemy(Spear, -98, 1102, BattleHit.WeakStyle));
        lines.Observe(Enemy(Sword, -170, 1030, BattleHit.PlainStyle));
        lines.Observe(Enemy(Bow, -148, 1052, BattleHit.PlainStyle));
        At(3000);

        var said = Said().Select(said => said.Text).ToList();
        Assert.Equal(2, said.Count);
        Assert.Equal("Move B on all enemies", said[0]);
        Assert.StartsWith("98, 170, 148 damage. First enemy weak. ", said[1], StringComparison.Ordinal);
        Assert.DoesNotContain("Move B", said[1], StringComparison.Ordinal);
    }

    [Fact]
    public void SeveralTargetsAimedAreListed()
    {
        lines.Actions.Aimed("Spear Foe", first: true);
        lines.Actions.Aimed("Bow Foe", first: false);
        Banner(1000, "Move B");

        Assert.Equal(["Move B on Spear Foe and Bow Foe"], Said().Select(said => said.Text));
    }

    [Fact]
    public void AnEnemyActionSaysItsSkillAtTheStartAndItsTargetWithTheResult()
    {
        // The player's target from their turn is not the enemy's.
        lines.Actions.Aimed("Spear Foe", first: true);
        lines.Actions.TurnStarted(battlesFirst: false);
        Banner(1000, "Enemy Move");
        At(2500);
        lines.Observe(new BattleHit(0x1001, -45, 400, 1, BattleSide.Ally, 1, 546, 2));
        At(3000);

        Assert.Equal(["Enemy Move", "Second ally, 45 damage"], Said().Select(said => said.Text));
    }

    [Fact]
    public void ATargetAimedBeforeAMembersPanelShowedIsNotTheNextActions()
    {
        lines.Actions.Aimed("Spear Foe", first: true);
        lines.Actions.MemberTurn();
        Banner(1000, "Move C");

        Assert.Equal(["Move C"], Said().Select(said => said.Text));
    }

    [Fact]
    public void ATargetIsSaidForOneActionOnly()
    {
        lines.Actions.Aimed("Spear Foe", first: true);
        Banner(1000, "Move A");
        Banner(5000, "Move B");

        Assert.Equal(["Move A on Spear Foe", "Move B"], Said().Select(said => said.Text));
    }

    private sealed class TimedAnnouncer(Func<long> now) : IAnnouncer
    {
        public List<(long At, Announcement Line)> Said { get; } = [];

        public void Announce(Announcement announcement) => Said.Add((now(), announcement));
    }
}
