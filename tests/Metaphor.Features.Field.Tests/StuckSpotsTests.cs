using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The spots pushed into while guided (#2462): a blocked bump marks the spot ahead blocked for the area visit,
/// logs it and plans the route again; a known wall marks nothing. A made-up 32 × 32 tile of 10-unit cells, agent radius
/// 5 (<see cref="NavBytes"/>); cell (x, y)'s centre is (10x + 5, 10y + 5). No game data.</summary>
[Trait("Category", "Unit")]
public sealed class StuckSpotsTests
{
    private const int Size = 32;

    private readonly NavField field = new() { Map = 1 };
    private readonly List<Vector3> replanned = [];
    private readonly List<string> logged = [];
    private bool on = true;
    private bool guiding = true;
    private NavBytes.Layer layer = NavBytes.Layer.Open(0, 0, Size, floor: 0);

    // Facing +x (a heading of pi/2) from cell (10, 10).
    private static readonly FieldPose Pushing = new(105, 0, 105, Math.PI / 2);

    private static (int A, int B)? FileOf(int map) => map switch { 1 => (150, 1), 2 => (150, 2), _ => null };

    private StuckSpots Make()
    {
        var plain = Task.FromResult<WalkGraph?>(new(NavMeshFile.Parse(NavBytes.File([layer.Entry()], tileCells: Size, climb: 2))!));
        StuckSpots? stuck = null;
        var graphs = new SpotGraphs((_, _) => plain, (a, b) => stuck!.For(a, b));
        stuck = new StuckSpots(
            field, () => on, () => guiding, FileOf,
            (a, b) => graphs.Load(a, b) is { IsCompletedSuccessfully: true, Result: var graph } ? graph : null,
            replanned.Add, logged.Add);
        return stuck;
    }

    [Fact]
    public void ABumpInTheOpenMarksTheSpotAheadLogsItAndPlansAgain()
    {
        var stuck = Make();

        stuck.Bumped(1, Pushing);

        // One agent radius and a cell ahead: 15 units along +x.
        var spot = new Vector3(120, 0, 105);
        Assert.Equal([spot], stuck.For(150, 1));
        Assert.Equal([spot], replanned);
        Assert.Equal("beacon stuck map=1 file=f_0150_001 at=(105,0,105) blocked=(120,105)", Assert.Single(logged));
        Assert.Empty(stuck.For(150, 2));
    }

    [Fact]
    public void BumpingTheSameSpotAgainMarksItOnce()
    {
        var stuck = Make();

        stuck.Bumped(1, Pushing);
        stuck.Bumped(1, Pushing);

        Assert.Single(stuck.For(150, 1));
        Assert.Single(replanned);
    }

    [Fact]
    public void AKnownWallMarksNothing()
    {
        layer = layer.Blocked(12, 10);
        var stuck = Make();

        stuck.Bumped(1, Pushing);

        Assert.Empty(stuck.For(150, 1));
        Assert.Empty(replanned);
        Assert.Empty(logged);
    }

    [Fact]
    public void APersonOrADoorNearTheSpotMarksNothing()
    {
        var stuck = Make();
        field.Units = [new FieldUnit(FieldKind.Person, 150, 0, 105)];
        stuck.Bumped(1, Pushing);
        field.Units = [new FieldUnit(FieldKind.Door, 150, 0, 105)];
        stuck.Bumped(1, Pushing);

        Assert.Empty(stuck.For(150, 1));
        Assert.Empty(replanned);
    }

    [Fact]
    public void ASecondSpotWithinTheRadiusOfTheFirstIsNotMarked()
    {
        var stuck = Make();
        stuck.Bumped(1, Pushing);

        stuck.Bumped(1, Pushing with { X = 108 });

        Assert.Single(stuck.For(150, 1));
    }

    [Fact]
    public void OffOrNotGuidingMarksNothing()
    {
        var stuck = Make();
        guiding = false;
        stuck.Bumped(1, Pushing);
        guiding = true;
        on = false;
        stuck.Bumped(1, Pushing);

        Assert.Empty(replanned);
        on = true;
        Assert.Empty(stuck.For(150, 1));
    }

    [Fact]
    public void LeavingTheMapForgetsTheSpots()
    {
        var stuck = Make();
        stuck.Bumped(1, Pushing);
        stuck.Keys([]);
        Assert.Single(stuck.For(150, 1));

        field.Map = 2;
        stuck.Keys([]);
        field.Map = 1;
        stuck.Keys([]);

        Assert.Empty(stuck.For(150, 1));
    }

    [Fact]
    public void TheSettingOffHidesTheSpotsFromTheRoutes()
    {
        var stuck = Make();
        stuck.Bumped(1, Pushing);

        on = false;

        Assert.Empty(stuck.For(150, 1));
    }

    [Fact]
    public void SpotsThatLeaveNoRouteAreForgottenAndTheRoutePlannedWithoutThem()
    {
        var stuck = Make();
        stuck.Bumped(1, Pushing);
        var routes = new CutPlanner(stuck);
        var planner = new StuckRoutePlanner(routes, stuck);

        var plan = planner.Plan(1, Vector3.Zero, new Vector3(300, 0, 105));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(2, routes.Plans);
        Assert.Empty(stuck.For(150, 1));

        // Not marked again there this visit, so a narrow way isn't cut on each bump.
        stuck.Bumped(1, Pushing);
        Assert.Empty(stuck.For(150, 1));
        Assert.Equal(RouteOutcome.Found, planner.Plan(1, Vector3.Zero, new Vector3(300, 0, 105)).Outcome);
        Assert.Equal(3, routes.Plans);
    }

    [Fact]
    public void SpotsAreKeptWhenARouteWithoutThemFindsNoneEither()
    {
        // #2021: a lead part of the way is no path with or without the spots.
        var stuck = Make();
        stuck.Bumped(1, Pushing);
        var planner = new StuckRoutePlanner(new NoRoutes(), stuck);

        Assert.Equal(RouteOutcome.NoPath, planner.Plan(1, Vector3.Zero, new Vector3(300, 0, 105)).Outcome);

        Assert.Single(stuck.For(150, 1));
    }

    private sealed class NoRoutes : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => RoutePlan.Failed(RouteOutcome.NoPath, "");
    }

    // No route while the stuck spots stand, one without them.
    private sealed class CutPlanner(StuckSpots stuck) : IRoutePlanner
    {
        public int Plans { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            return stuck.For(150, 1).Count > 0 ? RoutePlan.Failed(RouteOutcome.NoPath, "") : new(RouteOutcome.Found, [target], "");
        }
    }
}
