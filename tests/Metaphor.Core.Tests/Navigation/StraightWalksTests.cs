using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Straight walks over a map's cells (#2457), what the beacon aims by, and the spots blocked for an area visit
/// (#2462): a made-up 32 × 32 tile of 10-unit cells from the origin, floor 0; no game data. Cell (x, y)'s centre is
/// (10x + 5, 10y + 5).</summary>
[Trait("Category", "Unit")]
public sealed class StraightWalksTests
{
    private const int Size = 32;
    private const int Map = 7;

    private bool on = true;
    private long now;

    private static NavBytes.Layer Open() => NavBytes.Layer.Open(0, 0, Size, floor: 0);

    private static WalkGraph Graph(NavBytes.Layer layer) =>
        new(NavMeshFile.Parse(NavBytes.File([layer.Entry()], tileCells: Size, climb: 2))!);

    private static Vector3 At(int x, int y) => new((10 * x) + 5, 0, (10 * y) + 5);

    // A wall down column 16 from row 0 to row 23, open above it.
    private static NavBytes.Layer Walled()
    {
        var layer = Open();
        for (var y = 0; y < 24; y++)
        {
            layer = layer.Blocked(16, y);
        }
        return layer;
    }

    private StraightWalks Walks(WalkGraph graph) => Walks((_, _) => Task.FromResult<WalkGraph?>(graph));

    private StraightWalks Walks(Func<int, int, Task<WalkGraph?>?> load) =>
        new(id => id == Map ? (150, 1) : null, load, () => on, work => Task.FromResult(work()), () => now);

    [Fact]
    public void AcrossOpenGroundTheWalkIsClear()
    {
        Assert.True(Walks(Graph(Open())).Clear(Map, At(2, 2), At(29, 25)));
    }

    [Fact]
    public void AWallOnTheLineBlocksItButNotAWalkPastItsEnd()
    {
        var walks = Walks(Graph(Walled()));

        Assert.False(walks.Clear(Map, At(4, 10), At(28, 10)));
        Assert.True(walks.Clear(Map, At(4, 28), At(28, 28)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(4, true)]
    public void AWalkOnlyJustThroughAGapIsNoStraightWalk(int halfWidth, bool clear)
    {
        // A wall down column 16 with a gap at rows 16 ± halfWidth: the walk needs room either side of its line.
        var layer = Open();
        for (var y = 0; y < Size; y++)
        {
            if (Math.Abs(y - 16) > halfWidth)
            {
                layer = layer.Blocked(16, y);
            }
        }

        Assert.Equal(clear, Walks(Graph(layer)).Clear(Map, At(4, 16), At(28, 16)));
    }

    [Fact]
    public void AWayNarrowerThanTheSideLinesIsNoStraightWalkThoughItsCellsLineUp()
    {
        // Only row 16 walkable, one cell wide: the side lines' ends lie off the cells, within the reach the player's own
        // point is moved to the nearest cell by (WallStart), and are not moved there (#2457: four sweep walks stuck so).
        var layer = Open();
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                layer = y == 16 ? layer : layer.Blocked(x, y);
            }
        }
        var walks = Walks(Graph(layer));

        Assert.False(walks.Clear(Map, At(2, 16), At(29, 16)));
        // Across it the side lines do lie on cells, and the walk itself starts from the cell beside the player.
        Assert.True(Walks(Graph(Open())).Clear(Map, At(2, 16) + new Vector3(0, 0, 7), At(29, 16)));
    }

    // #2482: an end given over a climb (2 here) off its floor; the side lines are looked for at the floors the line runs
    // on, or open ground is no straight walk.
    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    public void AnEndOverAClimbOffItsFloorIsStillAStraightWalk(float startUp, float goalUp) => Assert.True(
        Walks(Graph(Open())).Clear(Map, At(2, 16) + new Vector3(0, startUp, 0), At(29, 16) + new Vector3(0, goalUp, 0)));

    [Fact]
    public void ALedgeOnTheLineBlocksIt()
    {
        // Column 16 stands 50 units up: past the climb, a drop either way.
        var layer = Open();
        var heights = (byte[])layer.Heights.Clone();
        for (var y = 0; y < Size; y++)
        {
            heights[16 + (y * Size)] = 50;
        }

        Assert.False(Walks(Graph(layer with { Heights = heights })).Clear(Map, At(4, 10), At(28, 10)));
    }

    [Fact]
    public void OverTheLedgesGraphAWalkAlongTheLipIsNoStraightWalkButOneOffTheMarginIs()
    {
        // The tile's −z side (z 0) a ledge facing out −z, points 100 apart as the edges files give them, through the
        // routes' own LedgeGraphs and FieldLedges.Margin: the walk along the lip lies inside the margin.
        var ledge = new LedgeLine([.. Enumerable.Range(0, 4).Select(i => new Vector3(5 + (100 * i), 0, 0))], new(0, -1));
        var plain = Task.FromResult<WalkGraph?>(Graph(Open()));
        var ledged = new LedgeGraphs((_, _) => plain, (_, _) => [ledge], (_, _) => []);
        var offRow = (int)Math.Ceiling(FieldLedges.Margin / 10) + StraightWalks.SideCells + 1;

        Assert.True(Walks((_, _) => plain).Clear(Map, At(2, 3), At(29, 3)));
        Assert.False(Walks(ledged.Load).Clear(Map, At(2, 3), At(29, 3)));
        Assert.True(Walks(ledged.Load).Clear(Map, At(2, offRow), At(29, offRow)));
    }

    [Fact]
    public void OffOrWithNoGraphItSaysNo()
    {
        var walks = Walks(Graph(Open()));
        Assert.False(walks.Clear(Map + 1, At(2, 2), At(5, 5)));
        Assert.False(walks.Clear(null, At(2, 2), At(5, 5)));
        var loading = Walks((_, _) => new TaskCompletionSource<WalkGraph?>().Task);
        Assert.False(loading.Clear(Map, At(2, 2), At(5, 5)));

        Assert.True(walks.On);

        on = false;

        Assert.False(walks.Clear(Map, At(2, 2), At(5, 5)));
        Assert.False(walks.On);
        Assert.False(new StraightRoutePlanner(new NoRoutes(), walks).StraightAim);
    }

    [Fact]
    public void ThePlannerWithItsWalksAnswersForThemAndAnotherSaysNo()
    {
        var walks = Walks(Graph(Open()));
        IRoutePlanner plain = new NoRoutes();
        var planner = new StraightRoutePlanner(plain, walks);

        Assert.True(planner.Straight(Map, At(2, 2), At(29, 25)));
        Assert.True(planner.StraightAim);
        Assert.False(plain.Straight(Map, At(2, 2), At(29, 25)));
        Assert.False(plain.StraightAim);
        Assert.Equal(RouteOutcome.NoPath, planner.Plan(Map, At(2, 2), At(29, 25), null, floorKnown: true, floor: null).Outcome);
    }

    // #2498: whether or not straight walks are on, for the route followed corner by corner too.
    [Fact]
    public void WhatThePlayerStandsOnIsToldWhateverTheSwitchSays()
    {
        on = false;
        var walks = Walks(Graph(Walled()));
        var planner = new StraightRoutePlanner(new NoRoutes(), walks);

        Assert.Equal(Footing.Cells, planner.Under(Map, At(4, 4)));
        Assert.Equal(Footing.Border, planner.Under(Map, At(16, 4)));
        Assert.Equal(Footing.Unknown, planner.Under(Map + 1, At(4, 4)));
        Assert.Equal(Footing.Unknown, planner.Under(null, At(4, 4)));
        Assert.Equal(Footing.Unknown, ((IRoutePlanner)new NoRoutes()).Under(Map, At(4, 4)));
    }

    [Fact]
    public async Task ASpotBlocksTheCellsWithinTheAgentRadiusAndAStraightWalkThroughThem()
    {
        var plain = Task.FromResult<WalkGraph?>(Graph(Open()));
        IReadOnlyList<Vector3> spots = [At(16, 16)];
        var blocked = new SpotGraphs((_, _) => plain, (_, _) => spots);

        var graph = (await blocked.Load(150, 1)!)!;

        Assert.False(graph.IsWalkable(new NavCell(0, 16, 16)));
        // The file's agent radius, 5 units in NavBytes: the spot's own cell only.
        Assert.True(graph.IsWalkable(new NavCell(0, 17, 16)));
        Assert.True(graph.IsWalkable(new NavCell(0, 16, 15)));
        Assert.False(Walks(blocked.Load).Clear(Map, At(4, 16), At(28, 16)));
    }

    [Fact]
    public void WithNoSpotsTheGraphIsTheSameAndASpotsListIsMadeOnce()
    {
        var plain = Task.FromResult<WalkGraph?>(Graph(Open()));
        IReadOnlyList<Vector3> spots = [];
        var blocked = new SpotGraphs((_, _) => plain, (_, _) => spots);

        Assert.Same(plain, blocked.Load(150, 1));

        spots = [At(16, 16)];
        var first = blocked.Load(150, 1);
        Assert.NotSame(plain, first);
        Assert.Same(first, blocked.Load(150, 1));

        spots = [At(16, 16), At(4, 4)];
        Assert.NotSame(first, blocked.Load(150, 1));
    }

    [Fact]
    public void TheGraphIsMadeOffTheGamesThreadAndAskedForAgainOnlyWhenDue()
    {
        IReadOnlyList<Vector3> spots = [];
        var plain = Task.FromResult<WalkGraph?>(Graph(Open()));
        var blocked = new SpotGraphs((_, _) => plain, (_, _) => spots);
        var asked = 0;
        Func<WalkGraph?>? waiting = null;
        var walks = new StraightWalks(_ => (150, 1), blocked.Load, () => true, work =>
        {
            asked++;
            waiting = work;
            return Task.FromResult<WalkGraph?>(null);
        }, () => now);

        // The ask goes to the runner: nothing to walk on until a graph is made there.
        Assert.False(walks.Clear(Map, At(4, 16), At(28, 16)));
        Assert.NotNull(waiting);

        var running = new StraightWalks(_ => (150, 1), blocked.Load, () => true, work => Task.FromResult(work()), () => now);
        Assert.True(running.Clear(Map, At(4, 16), At(28, 16)));

        spots = [At(16, 16)];
        now += StraightWalks.RefreshMilliseconds - 1;
        Assert.True(running.Clear(Map, At(4, 16), At(28, 16)));
        now += 1;
        Assert.False(running.Clear(Map, At(4, 16), At(28, 16)));
        Assert.Equal(1, asked);
    }

    [Fact]
    public void ARunnerThatRefusesLeavesNoWalkAndAsksAgainWhenDue()
    {
        var refuse = true;
        var plain = Task.FromResult<WalkGraph?>(Graph(Open()));
        var walks = new StraightWalks(_ => (150, 1), (_, _) => plain, () => true,
            work => refuse ? throw new InvalidOperationException("shut down") : Task.FromResult(work()), () => now);

        Assert.False(walks.Clear(Map, At(2, 2), At(29, 25)));

        refuse = false;
        now += StraightWalks.RefreshMilliseconds;

        Assert.True(walks.Clear(Map, At(2, 2), At(29, 25)));
    }

    private sealed class NoRoutes : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => RoutePlan.Failed(RouteOutcome.NoPath, "");
    }
}
