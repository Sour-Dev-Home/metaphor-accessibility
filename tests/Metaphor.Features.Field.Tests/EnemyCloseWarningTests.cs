using Metaphor.Core;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy-close warning (#2144): a line with the enemy's side when an awake, live field enemy comes within
/// the range or its sight is about to reach the player, once per approach, "Clear" once every one has gone; auto-walk
/// pauses while it lasts and walks on after; only inside a stealth section.</summary>
[Trait("Category", "Unit")]
public sealed class EnemyCloseWarningTests
{
    private const int LB = 0x0400;
    private const int Y = 0x1000;
    private const int KeyH = 0x48;

    private readonly NavField field = new();
    private readonly SaidList said = new();
    private readonly List<string> notes = [];
    private bool on = true;
    private bool walking;
    private double range = EnemyCloseWarning.RangeSlider.Default;
    private long now = 1000;
    private bool inSection = true;
    private readonly EnemyCloseWarning warning;

    public EnemyCloseWarningTests() => warning = new EnemyCloseWarning(
        field, said, () => now, () => on, () => walking, map => inSection && map == field.Map, () => range,
        note: notes.Add);

    private string[] Said() => [.. said.Said.Select(line => line.Text)];

    // The player stands at the origin, the camera facing +z (heading 0): +x is left, -z behind.
    private void Read(params FieldUnit[] enemies)
    {
        field.Units = enemies;
        now += EnemyCloseWarning.CheckIntervalMilliseconds;
        warning.Check();
    }

    private static FieldUnit Enemy(float x, float z, int? hp = 500, bool stunned = false, EnemySight? sight = null) =>
        new(FieldKind.Enemy, x, 0, z, Hp: hp, Stunned: stunned, Sight: sight);

    // #2450: with clock hours on, the side is the enemy's hour.
    [Fact]
    public void WithClockHoursTheSideIsAnHour()
    {
        var clocked = new EnemyCloseWarning(
            field, said, () => now, () => on, () => walking, map => inSection && map == field.Map, () => range)
        {
            ClockHours = () => true,
        };
        field.Units = [Enemy(500, 0)];
        now += EnemyCloseWarning.CheckIntervalMilliseconds;

        clocked.Check();

        Assert.Equal(["Enemy close, 9 o'clock"], Said());
    }

    [Fact]
    public void AnEnemyComingCloseIsSaidWithItsSideThenClearWhenItLeaves()
    {
        Read(Enemy(3000, 0));
        Read(Enemy(500, 0));
        Read(Enemy(3000, 0));

        Assert.Equal(["Enemy close, left", "Clear"], Said());
        Assert.False(warning.Close);
    }

    [Fact]
    public void ItIsSaidOncePerApproachNotWhileItLingersNearTheEdge()
    {
        Read(Enemy(0, 500));
        Read(Enemy(0, (float)(range + (EnemyCloseWarning.LeaveSlack / 2))));
        Read(Enemy(0, 400));
        Read(Enemy(0, (float)(range + EnemyCloseWarning.LeaveSlack + 10)));
        Read(Enemy(0, 400));

        Assert.Equal(["Enemy close, ahead", "Clear", "Enemy close, ahead"], Said());
        Assert.True(warning.Close);
    }

    // #2144: the maintainer limited the warning to the stealth section; on any other field an enemy close says nothing.
    [Fact]
    public void OutsideAStealthSectionAnEnemyCloseSaysNothingAndHoldsNoWalk()
    {
        inSection = false;
        walking = true;

        Read(Enemy(0, 300));

        Assert.Empty(Said());
        Assert.False(warning.Close);
        Assert.Empty(notes);
    }

    // The section's end flag set while an enemy is close lets go silently, so auto-walk isn't held past it.
    [Fact]
    public void TheSectionEndingWhileAnEnemyIsCloseLetsGoSilently()
    {
        Read(Enemy(0, 300));
        inSection = false;
        Read(Enemy(0, 300));
        inSection = true;
        Read(Enemy(0, 300));

        Assert.Equal(["Enemy close, ahead", "Enemy close, ahead"], Said());
        Assert.True(warning.Close);
    }

    [Fact]
    public void AFieldWithoutAMapIdSaysNothing()
    {
        field.Map = null;

        Read(Enemy(0, 300));

        Assert.Empty(Said());
        Assert.False(warning.Close);
    }

    [Fact]
    public void ASecondEnemyWhileTheFirstIsStillCloseSaysNothingMore()
    {
        Read(Enemy(0, 500));
        Read(Enemy(0, 500), Enemy(-400, 0));

        Assert.Equal(["Enemy close, ahead"], Said());
    }

    [Fact]
    public void ADefeatedOrStunnedEnemyIsIgnored()
    {
        Read(Enemy(0, 300, hp: 0));
        Read(Enemy(0, 300, stunned: true));

        Assert.Empty(Said());
        Assert.False(warning.Close);
    }

    [Fact]
    public void AnEnemyOutOfRangeIsIgnoredAndTheRangeIsTheSetting()
    {
        Read(Enemy(0, (float)range + 100));
        Assert.Empty(Said());

        range = 1500;
        Read(Enemy(0, 1000));

        Assert.Equal(["Enemy close, ahead"], Said());
        Assert.Equal(800, EnemyCloseWarning.RangeSlider.From(ModSettings.Defaults));
    }

    [Fact]
    public void AnEnemyOnAnotherFloorIsIgnored()
    {
        Read(new FieldUnit(FieldKind.Enemy, 0, (float)EnemyCloseWarning.HeightReach + 50, 300, Hp: 500));

        Assert.Empty(Said());
    }

    [Fact]
    public void AFarEnemyWhoseSightIsAboutToReachThePlayerCounts()
    {
        // 2000 ahead, looking back at the player with a 2100 reach and a narrow sector: its edge is 100 short.
        var sight = new EnemySight(0, 0, 2000, 0, -1, 1900, 0.2f);
        Read(Enemy(0, 2000, sight: sight));

        Assert.Equal(["Enemy close, ahead"], Said());

        // Facing away, the same enemy is far from seeing the player.
        Read(Enemy(0, 9000));
        Read(Enemy(0, 2000, sight: sight with { ForwardZ = 1 }));
        Assert.Equal(["Enemy close, ahead", "Clear"], Said());
    }

    [Fact]
    public void ANewMapStartsAfreshWithoutSayingClear()
    {
        Read(Enemy(0, 400));
        field.Map = 2;
        Read();
        Read(Enemy(0, 400));

        Assert.Equal(["Enemy close, ahead", "Enemy close, ahead"], Said());
    }

    [Fact]
    public void OffOrOutOfFreeRoamItSaysNothingAndHoldsNothing()
    {
        on = false;
        Read(Enemy(0, 300));
        on = true;
        field.Roaming = false;
        Read(Enemy(0, 300));

        Assert.Empty(Said());
        Assert.False(warning.Close);
    }

    [Fact]
    public void WhileAutoWalkWalksItSaysItPausedAndWalkingOnAfter()
    {
        walking = true;
        Read(Enemy(-500, 0));
        Read(Enemy(-500, 0));
        Read(Enemy(-3000, 0));

        Assert.Equal(["Auto-walk paused, enemy close, right", "Clear, auto-walk on"], Said());
        Assert.Contains(notes, line => line.StartsWith("enemy close:", StringComparison.Ordinal));
    }

    [Fact]
    public void AutoWalkStartedWhileAnEnemyIsCloseIsSaidToBePaused()
    {
        Read(Enemy(0, 400));
        walking = true;
        Read(Enemy(0, 400));
        Read(Enemy(0, 400));

        Assert.Equal(["Enemy close, ahead", "Auto-walk paused, enemy close, ahead"], Said());
    }

    [Fact]
    public void AutoWalkStoppedWhilePausedGetsAPlainClear()
    {
        walking = true;
        Read(Enemy(0, 400));
        walking = false;
        Read(Enemy(0, 3000));

        Assert.Equal(["Auto-walk paused, enemy close, ahead", "Clear"], Said());
    }

    [Fact]
    public void AutoWalkStandsStillWhileAnEnemyIsCloseAndWalksOnWhenItLeaves()
    {
        EnemyCloseWarning? paired = null;
        var walk = new AutoWalk(
            field, () => 0, said, () => true, () => new WalkBindings(KeyH, LB, Y), () => now,
            hold: () => paired?.Close == true);
        paired = new EnemyCloseWarning(field, said, () => now, () => true, () => walk.Walking, _ => true, () => range);
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);

        field.Units = [Enemy(0, 400)];
        now += EnemyCloseWarning.CheckIntervalMilliseconds;
        paired.Check();
        var paused = walk.Sticks(0, 0, PadSticks.Rest);

        field.Units = [Enemy(0, 3000)];
        now += EnemyCloseWarning.CheckIntervalMilliseconds;
        paired.Check();
        var walked = walk.Sticks(0, 0, PadSticks.Rest);

        Assert.Equal(PadSticks.Rest, paused);
        Assert.True(walk.Walking, "paused, not stopped");
        Assert.Equal(PadSticks.Rest with { LeftY = 1 }, walked);
        Assert.Equal(["Auto-walk on", "Auto-walk paused, enemy close, ahead", "Clear, auto-walk on"], Said());
    }
}
