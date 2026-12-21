using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes go through the walk-in volumes that move the player to an arrival of their own map (#2438): the side
/// dungeons' stairs and warps, each with one back (docs/findings/optional-side-dungeons-static.md). A made-up mesh of
/// 20-unit cells, two square areas of 16 cells with 320 units of nothing between them, and made-up volumes.</summary>
[Trait("Category", "Unit")]
public sealed class MoveRouteTests
{
    private static readonly Vector3 Lower = new(50, 0, 50);
    private static readonly Vector3 Upper = new(800, 0, 250);
    private static readonly Vector3 Down = new(300, 0, 160);
    private static readonly Vector3 Landing = new(660, 0, 160);
    private static readonly Vector3 Up = new(700, 0, 300);
    private static readonly Vector3 Back = new(250, 0, 300);

    [Fact]
    public void AStairWithOneBackIsWalkedIntoAndLandsAtItsArrival()
    {
        var plan = Planner(Field()).Plan(1, Lower, Upper);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        var crossing = Assert.Single(plan.Crossings);
        Assert.Equal((CrossingKind.Move, 50f), (crossing.Kind, crossing.Reach));
        Assert.Equal([Down, Landing], plan.Corners.Skip(crossing.Corner).Take(2));
    }

    [Fact]
    public void TheOneBackIsWalkedTheOtherWay() =>
        Assert.Equal([Up, Back], Planner(Field()).Plan(1, Upper, Lower) is var plan
            ? plan.Corners.Skip(Assert.Single(plan.Crossings).Corner).Take(2) : []);

    // Without a say on moves (the setting off) none is used.
    [Fact]
    public void MovesAreUsedOnlyWhenAllowed() =>
        Assert.Equal(RouteOutcome.NoPath, Planner(Field(), moves: false).Plan(1, Lower, Upper).Outcome);

    // A move with none back (a death plane, a push-back stop), one that needs a press (kind 2), one within an area and
    // one to an arrival the field lacks join nothing.
    [Theory]
    [InlineData(1, 2, 0, 1)]
    [InlineData(2, 1, 0, 1)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(1, 1, 0, 7)]
    public void AMoveWithoutOneBackOrThatNeedsAPressIsNoWay(int downKind, int upKind, int upArrivalArea, int downTo)
    {
        var json = Field(downKind, upKind, upArrivalArea, downTo);

        Assert.Equal(RouteOutcome.NoPath, Planner(json).Plan(1, Lower, Upper).Outcome);
    }

    // A move whose volume waits for a story flag ("requires") is used only once the flag is set, as a crossing's.
    [Theory]
    [InlineData(false, RouteOutcome.NoPath)]
    [InlineData(true, RouteOutcome.Found)]
    public void AMoveThatWaitsForAFlagIsUsedOnceItIsSet(bool set, RouteOutcome outcome)
    {
        var json = Field().Replace("\"moves\":1}", "\"moves\":1,\"requires\":\"0x1234\"}", StringComparison.Ordinal);
        var planner = new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()),
            crossings: (_, _) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(json)))["x"],
            usable: flag => flag is null || (set && flag == 0x1234), moves: () => true);

        Assert.Equal(outcome, planner.Plan(1, Lower, Upper).Outcome);
    }

    [Fact]
    public void ThePairedMovesNameTheirVolumesAndArrivals()
    {
        using var document = System.Text.Json.JsonDocument.Parse(Field());

        Assert.Equal([("down", 1), ("up", 0)], FieldLinks.PairedMoves(document.RootElement.GetProperty("fields")[0]));
    }

    // A volume back that stands far from where the move lands (a death plane back to the start) doesn't pair it: here
    // "up" is moved 600 units off "down"'s landing, so only "up", whose landing "down" stands beside, still counts.
    [Fact]
    public void AMoveCountsOnlyWithAVolumeBackBesideWhereItLands()
    {
        using var document = System.Text.Json.JsonDocument.Parse(Field().Replace(
            $"[{Up.X},0,{Up.Z}]", $"[{Up.X},0,{Up.Z + 600}]", StringComparison.Ordinal));

        Assert.Equal([("up", 0)], FieldLinks.PairedMoves(document.RootElement.GetProperty("fields")[0]));
    }

    private static NavRoutePlanner Planner(string json, bool moves = true) =>
        new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()),
            crossings: (_, _) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(json)))["x"], moves: () => moves);

    // Volume "down" in area 0 moves the player to arrival 1 in area 1; "up" in area 1 back to arrival 0 in area 0.
    private static string Field(int downKind = 1, int upKind = 1, int upArrivalArea = 0, int downTo = 1) =>
        $$"""
        {"fields":[{"field":"x",
          "arrivals":[{"index":0,"at":[{{Back.X}},0,{{Back.Z}}],"area":{{upArrivalArea}}},{"index":1,"at":[{{Landing.X}},0,{{Landing.Z}}],"area":1}],
          "volumes":[
            {"name":"down","kind":{{downKind}},"at":[{{Down.X}},0,{{Down.Z}}],"size":[100,100,100],"turn":0,"area":0,"to":null,"moves":{{downTo}}},
            {"name":"up","kind":{{upKind}},"at":[{{Up.X}},0,{{Up.Z}}],"size":[100,300,100],"turn":0,"area":1,"to":null,"moves":0}]}]}
        """;

    private static WalkGraph Mesh() => new(NavMeshFile.Parse(NavBytes.File(
        [NavBytes.Layer.Open(0, 0, 16, 20).Entry(), NavBytes.Layer.Open(2, 0, 16, 20).Entry()], cellSize: 20, tileCells: 16, climb: 50))!);
}
