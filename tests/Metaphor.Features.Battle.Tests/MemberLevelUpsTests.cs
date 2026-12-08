using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>#166: each member's level-up after a won battle, from the units' levels at its start and end. Made-up
/// levels and names.</summary>
[Trait("Category", "Unit")]
public sealed class MemberLevelUpsTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Dictionary<int, int> levels = new() { [1] = 11, [2] = 10, [3] = 9 };
    private readonly MemberLevelUps levelUps;

    public MemberLevelUpsTests() => levelUps = new MemberLevelUps(
        unit => levels.TryGetValue(unit, out var level) ? level : null,
        3,
        unit => unit switch { 1 => "Will", 2 => "Strohl", _ => null },
        announcer,
        time);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Start() => levelUps.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

    private void End(int animation) => levelUps.Played(new LayoutAnimation(BattleEndLine.Layout, animation));

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            levelUps.Keys([]);
        }
    }

    [Fact]
    public void EachMemberWhoLeveledUpIsSaidInUnitOrderOnceItHolds()
    {
        Start();
        End(BattleEndLine.VictoryAnimation);
        Wait(1_000);
        levels[2] = 11;
        levels[1] = 12;
        levels[3] = 10;
        Wait(MemberLevelUps.ReadEveryMilliseconds);
        Assert.Empty(Said());
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Equal(["Will leveled up, 11 to 12", "Strohl leveled up, 10 to 11", "Level up, 9 to 10"], Said());
        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.BattleEvent, said.Kind)); // #1385
        Assert.NotNull(announcer.Said[0].Set);
        Assert.All(announcer.Said, said => Assert.Same(announcer.Said[0].Set, said.Set));
    }

    [Fact]
    public void AResultsScreenWithNoVictoryOrStartWipeStartsTheWatch()
    {
        // #1765: a boss fight played no start wipe and no "Victory"; its results opened, and Will's level rose 2 to 4
        // 87 s later, as the point screen opened (2026-12-08 by-ear logs, outside the repo; the game data block's word,
        // read as the level, is [NEEDS VERIFICATION]).
        levels[1] = 2;
        levelUps.Opened(new BattleResultNumbers(100, 200, 800, 600));
        Wait(80_000);
        levels[1] = 4;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Equal(["Will leveled up, 2 to 4"], Said());
    }

    [Fact]
    public void ALaterResultsScreenReplacesAnEarlierBattlesWatchBeforeItRunsOut()
    {
        levels[1] = 2;
        levelUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(MemberLevelUps.WaitMilliseconds - 50_000);
        levelUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(87_000);
        levels[1] = 4;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Equal(["Will leveled up, 2 to 4"], Said());
    }

    [Fact]
    public void AResultsScreenAfterVictoryKeepsTheStartWipesLevels()
    {
        Start();
        End(BattleEndLine.VictoryAnimation);
        levels[2] = 11;
        levelUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Equal(["Strohl leveled up, 10 to 11"], Said());
    }

    [Fact]
    public void ALaterLevelUpIsSaidAndAnEarlierOneNotAgain()
    {
        Start();
        End(BattleEndLine.VictoryAnimation);
        levels[1] = 12;
        Wait(MemberLevelUps.SettleMilliseconds * 3);
        levels[2] = 12;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Equal(["Will leveled up, 11 to 12", "Strohl leveled up, 10 to 12"], Said());
    }

    [Theory]
    [InlineData(BattleEndLine.EscapedAnimation)]
    [InlineData(BattleEndLine.DefeatedAnimation)]
    public void AnEscapeOrADefeatSaysNothing(int animation)
    {
        Start();
        End(animation);
        levels[1] = 12;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void AWinWithNoStartSaysNothing()
    {
        End(BattleEndLine.VictoryAnimation);
        levels[1] = 12;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void TheWatchEndsAfterItsWait()
    {
        Start();
        End(BattleEndLine.VictoryAnimation);
        time.Advance(MemberLevelUps.WaitMilliseconds + 1);
        levelUps.Keys([]);
        levels[1] = 12;
        Wait(MemberLevelUps.SettleMilliseconds * 3);

        Assert.Empty(Said());
    }
}
