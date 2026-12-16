using System.Diagnostics;
using Metaphor.Core.Navigation;
using Xunit.Abstractions;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The wall-clock cost of area labelling and routing at f_0150_001's size (#652), on <see cref="BigField"/>.
/// Both run off the game's thread: the labels in the navmesh's load (<see cref="NavMeshSource"/>), the plan in the
/// beacon's task. Category Timing runs only in the slow stage (<c>scripts/check.sh slow</c>), which reports and does not
/// gate a merge; the fast suite bounds the same press by cells searched, in
/// <see cref="AreaLabelsTests.APressTowardAnotherAreaSearchesLessThanOneFloodOfThePlayersArea"/>.</summary>
[Trait("Category", "Timing")]
public sealed class NavAreasTimingTests(ITestOutputHelper output)
{
    [Fact]
    public void LabellingAndTheWorstPressAtTheFieldsSize()
    {
        var mesh = BigField.Build();
        output.WriteLine($"graph: {mesh.Tiles} tiles, {mesh.Cells} walkable cells, {mesh.MainCells} in the big area");

        var (labelMs, labelBytes) = Time(() => AreaLabels.For(mesh.Graph));
        output.WriteLine($"labels: {labelMs:F1} ms, {labelBytes / 1e6:F1} MB allocated");

        var planner = BigField.Planner(mesh);
        var plan = planner.Plan(BigField.Map, BigField.MainStartAt, mesh.OtherGoalAt);
        var (planMs, planBytes) = Time(() => plan = planner.Plan(BigField.Map, BigField.MainStartAt, mesh.OtherGoalAt));
        output.WriteLine($"worst press (goal across the gap): {planMs:F1} ms, {planBytes / 1e6:F1} MB, " +
            $"{BigField.Searched(plan)} cells searched");

        var (pathMs, pathBytes) = Time(() => PathFinder.Path(mesh.Graph, mesh.MainStart, mesh.OtherGoal));
        output.WriteLine($"one search toward the other area (the labels tell them apart, #2035): {pathMs:F1} ms, " +
            $"{pathBytes / 1e6:F1} MB");

        // The bounds leave room for a Debug build on a busy machine; both run on the thread pool.
        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.InRange(labelMs, 0, 5000);
        Assert.InRange(planMs, 0, 3000);
    }

    private static (double Ms, long Bytes) Time(Action run)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        run();
        return (clock.Elapsed.TotalMilliseconds, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }
}
