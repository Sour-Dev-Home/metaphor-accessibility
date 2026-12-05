using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Each cell's area, worked out once per graph (#652), and the route press it bounds. A small
/// <see cref="BigField"/>; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class AreaLabelsTests
{
    private static readonly BigField Mesh = BigField.Build(mainColumns: 4, rows: 4, otherColumns: 3, otherRows: 2);

    [Fact]
    public void TwoAreasAMissingTileColumnApartAreTwo()
    {
        var areas = AreaLabels.For(Mesh.Graph);

        Assert.Equal(2, areas.Count);
        Assert.NotEqual(areas.Of(Mesh.MainStart), areas.Of(Mesh.OtherGoal));
        Assert.Equal(-1, areas.Of(new NavCell(-1, 0, 0)));
        Assert.Equal(-1, areas.Of(new NavCell(0, 16, 0)));
    }

    [Fact]
    public void ALinkedStepHigherThanTheClimbSplitsAnArea()
    {
        var low = NavBytes.Layer.Open(0, 0);
        var high = NavBytes.Layer.Open(1, 0) with { Heights = Enumerable.Repeat((byte)10, 16).ToArray() };
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([low.Entry(), high.Entry()], climb: 2))!);

        var areas = AreaLabels.For(graph);

        Assert.Equal(2, areas.Count);
        Assert.NotEqual(areas.Of(new NavCell(0, 3, 0)), areas.Of(new NavCell(1, 0, 0)));
        Assert.Equal(areas.Of(new NavCell(0, 0, 0)), areas.Of(new NavCell(0, 3, 3)));
    }

    // Labelling is once per graph: every press after the first reuses it.
    [Fact]
    public void PressesReuseTheGraphsLabels()
    {
        var mesh = BigField.Build(mainColumns: 2, rows: 2, otherColumns: 1, otherRows: 1);
        var areas = AreaLabels.For(mesh.Graph);
        var planner = BigField.Planner(mesh);

        var first = planner.Plan(BigField.Map, BigField.MainStartAt, mesh.OtherGoalAt);
        var second = planner.Plan(BigField.Map, BigField.MainStartAt, mesh.OtherGoalAt);

        Assert.Equal(RouteOutcome.Found, first.Outcome);
        Assert.Equal(first.Corners, second.Corners);
        Assert.Same(areas, AreaLabels.For(mesh.Graph));
    }

    // The worst press: every goal cell is across the gap. Each was searched until the player's whole area was closed,
    // twelve times (four seconds a press at f_0150_001's size); now none is, and only the two legs are walked.
    [Fact]
    public void APressTowardAnotherAreaSearchesLessThanOneFloodOfThePlayersArea()
    {
        var plan = BigField.Planner(Mesh).Plan(BigField.Map, BigField.MainStartAt, Mesh.OtherGoalAt);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" gaps=", plan.Detail, StringComparison.Ordinal);
        Assert.InRange(BigField.Searched(plan), 1, Mesh.MainCells - 1);
    }
}
