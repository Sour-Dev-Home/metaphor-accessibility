using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes climb the ladder table's ladders between their two ends (#2224,
/// docs/findings/ladders-join-the-warship-decks-static.md): map 215's upper deck reaches its lower deck, and
/// <c>door3</c>, only by one. A made-up mesh of 20-unit cells, two square areas of 16 cells with 320 units of nothing
/// between them; no game data but the shipped decks' rows.</summary>
[Trait("Category", "Unit")]
public sealed class LadderRouteTests
{
    private const int Shut = 0x2e04;
    private const int Waits = 0x2d5a;
    private static readonly Vector3 Lower = new(50, 0, 50);
    private static readonly Vector3 Upper = new(800, 0, 250);
    private static readonly Vector3 Bottom = new(400, 0, 170);
    private static readonly Vector3 Top = new(560, 0, 170);

    [Fact]
    public void AnOpenLadderIsClimbedFromItsBottomToItsTop()
    {
        var plan = Planner(Ladder()).Plan(1, Lower, Upper);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        var crossing = Assert.Single(plan.Crossings);
        Assert.Equal((CrossingKind.Ladder, FieldLinks.LadderReach), (crossing.Kind, crossing.Reach));
        Assert.Equal([Bottom, Top], plan.Corners.Skip(crossing.Corner).Take(2));
    }

    [Fact]
    public void ALadderGoesBothWays()
    {
        var plan = Planner(Ladder()).Plan(1, Upper, Lower);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal([Top, Bottom], plan.Corners.Skip(Assert.Single(plan.Crossings).Corner).Take(2));
    }

    // 0x2e04 shuts map 215's three: on, or not yet read off, the ladder is no way.
    [Theory]
    [InlineData(true, RouteOutcome.Found)]
    [InlineData(false, RouteOutcome.NoPath)]
    public void ALadderIsAWayOnlyWhileItsShuttingFlagReadsOff(bool off, RouteOutcome outcome) =>
        Assert.Equal(outcome, Planner(Ladder(until: "\"0x2e04\""), ladders: shut => off && shut == Shut).Plan(1, Lower, Upper).Outcome);

    // Without a say on ladders (the setting off) none is used.
    [Fact]
    public void LaddersAreUsedOnlyWhenAllowed() =>
        Assert.Equal(RouteOutcome.NoPath, Planner(Ladder(), ladders: _ => false).Plan(1, Lower, Upper).Outcome);

    // f_0155_005's ladder 3 waits for 0x2d5a.
    [Theory]
    [InlineData(true, RouteOutcome.Found)]
    [InlineData(false, RouteOutcome.NoPath)]
    public void ALadderThatWaitsForAFlagIsAWayOnlyOnceItIsSet(bool set, RouteOutcome outcome) =>
        Assert.Equal(outcome, Planner(Ladder(flag: "\"0x2d5a\""), usable: flag => flag is not { } id || (set && id == Waits))
            .Plan(1, Lower, Upper).Outcome);

    // A row that is off, or a ladder whose ends no volume marks (f_0030_001's), joins nothing.
    [Theory]
    [InlineData("false", true)]
    [InlineData("true", false)]
    public void ALadderOffOrWithoutEndsIsNoWay(string on, bool ends) =>
        Assert.Equal(RouteOutcome.NoPath, Planner(Ladder(on: on, ends: ends)).Plan(1, Lower, Upper).Outcome);

    // The shipped decks: three ladders each on maps 215 and 217, both ways, shut by 0x2e04 and 0x2e05, whose flags the
    // crossing flags poll.
    [Theory]
    [InlineData(5, Shut)]
    [InlineData(7, 0x2e05)]
    public void TheWarshipsDecksShipTheirLadders(int b, int shut)
    {
        var ladders = FieldLinks.For(156, b)!.Ladders;

        Assert.Equal(6, ladders.Count);
        Assert.All(ladders, ladder => Assert.Equal((CrossingKind.Ladder, (int?)null, (int?)shut), (ladder.Kind, ladder.Flag, ladder.Shut)));
        Assert.Contains(shut, FieldLinks.CrossingFlags);
    }

    private static NavRoutePlanner Planner(string ladder, Func<int?, bool>? usable = null, Func<int?, bool>? ladders = null) =>
        new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()),
            crossings: (_, _) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
                $$"""{"fields":[{"field":"x","ladders":[{{ladder}}]}]}""")))["x"], usable: usable, ladders: ladders ?? (shut => shut is null));

    private static string Ladder(string flag = "null", string until = "null", string on = "true", bool ends = true) =>
        $$"""{"id":10,"at":[{{Bottom.X}},0,{{Bottom.Z}}],"bottom":{{(ends ? $"[{Bottom.X},0,{Bottom.Z}]" : "null")}},"top":{{(ends ? $"[{Top.X},0,{Top.Z}]" : "null")}},"area":0,"topArea":1,"flag":{{flag}},"until":{{until}},"on":{{on}}}""";

    private static WalkGraph Mesh() => new(NavMeshFile.Parse(NavBytes.File(
        [NavBytes.Layer.Open(0, 0, 16, 20).Entry(), NavBytes.Layer.Open(2, 0, 16, 20).Entry()], cellSize: 20, tileCells: 16, climb: 50))!);
}
