using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes keep a step back from ledges (#2218), over made-up meshes of 20-unit cells from the origin, floor 0;
/// no game data. Cell (x, y)'s centre is (20x + 10, 20y + 10); the ledges are made-up lines along a tile's side.
/// </summary>
[Trait("Category", "Unit")]
public sealed class LedgeMarginTests
{
    private const int Size = 16;

    // The tile's −z side (z 0), facing out −z, with points 100 apart along it, as the edges files give them.
    private static readonly LedgeLine South = Line(z: 0, outZ: -1);

    private static readonly Vector3 West = new(10, 0, 30);
    private static readonly Vector3 East = new(310, 0, 30);

    [Fact]
    public void TheCellsAlongALedgeAreLeftOutAndTheRestKept()
    {
        var graph = Tile();

        var kept = FieldLedges.Blocking(graph, [South], []);

        Assert.All(Enumerable.Range(0, Size), x =>
        {
            Assert.False(kept.IsWalkable(new(0, x, 0)));
            Assert.False(kept.IsWalkable(new(0, x, 2)));
            Assert.True(kept.IsWalkable(new(0, x, 3)));
        });
        // The tile's other sides have no ledge: their cells stay.
        Assert.True(kept.IsWalkable(new(0, 0, 8)));
        Assert.True(kept.IsWalkable(new(0, 15, 15)));
    }

    [Fact]
    public void ARouteThatHuggedTheEdgeNowKeepsOffIt()
    {
        var before = Planner(Tile(), []).Plan(1, West, East);
        var after = Planner(Tile(), [South]).Plan(1, West, East);

        Assert.Equal(RouteOutcome.Found, before.Outcome);
        Assert.All(before.Corners, corner => Assert.True(corner.Z < FieldLedges.Margin));
        Assert.Equal(RouteOutcome.Found, after.Outcome);
        Assert.EndsWith(" ledges", after.Detail, StringComparison.Ordinal);
        // The target itself lies by the edge; every corner on the way there is a step back from it.
        Assert.All(after.Corners.SkipLast(1), corner => Assert.True(corner.Z >= FieldLedges.Margin, $"corner at z {corner.Z}"));
        Assert.Equal(East, after.Corners[^1]);
    }

    [Fact]
    public void ANarrowLedgePathWithNoWiderWayIsWalkedAsBefore()
    {
        // Rows 0 to 2 only, a ledge on each side: the margin leaves none of it.
        var strip = Mesh(Strip());
        var north = Line(z: 60, outZ: 1);

        var before = Planner(strip, []).Plan(1, West, East);
        var after = Planner(strip, [South, north]).Plan(1, West, East);

        Assert.False(FieldLedges.Blocking(strip, [South, north], []).IsWalkable(new(0, 8, 1)));
        Assert.Equal(RouteOutcome.Found, after.Outcome);
        Assert.Equal(before.Corners, after.Corners);
        Assert.EndsWith(" ledges-none", after.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AnIntendedDropIsStillTaken()
    {
        // Two floors 32 cells apart; the first's east side (x 320) is a ledge, with the game's drop spot past it.
        var spot = new Vector3(400, 0, 170);
        var landing = new Vector3(890, 0, 170);
        var mesh = Mesh(NavBytes.Layer.Open(3, 0, Size, 20));
        var links = Links($$"""{"at":[{{spot.X}},0,{{spot.Z}}],"size":[300,300,300],"land":[{{landing.X}},0,{{landing.Z}}],"kind":2,"flag":null}""");
        var east = new LedgeLine([.. Enumerable.Range(0, 4).Select(i => new Vector3(320, 0, 10 + (100 * i)))], new(1, 0));
        var target = new Vector3(1000, 0, 170);

        var blocked = FieldLedges.Blocking(mesh, [east], FieldLedges.Intended(links));
        var plan = Planner(mesh, [east], links).Plan(1, new(50, 0, 170), target);

        Assert.True(blocked.IsWalkable(new(0, 15, 8)));
        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal([CrossingKind.JumpDown], plan.Crossings.Select(c => c.Kind));
        Assert.Equal(spot, plan.Corners[plan.Crossings[0].Corner]);
        Assert.EndsWith(" ledges", plan.Detail, StringComparison.Ordinal);
    }

    // A drop spot further past the edge than the margin's reach from it, as the sandworm's are (270 to 441 units): the
    // route reaches it from the cell it snaps to, which the margin leaves open, so the route keeps off the rest.
    [Fact]
    public void ADropFarPastTheEdgeIsStillReachedOffTheMargin()
    {
        var spot = new Vector3(600, 0, 170);
        var mesh = Mesh(NavBytes.Layer.Open(3, 0, Size, 20));
        var links = Links($$"""{"at":[{{spot.X}},0,{{spot.Z}}],"size":[300,300,300],"land":[1000,0,170],"kind":2,"flag":null}""");
        var east = new LedgeLine([.. Enumerable.Range(0, 4).Select(i => new Vector3(320, 0, 10 + (100 * i)))], new(1, 0));

        var plan = Planner(mesh, [east], links).Plan(1, new(50, 0, 170), new(1100, 0, 170));

        Assert.True(FieldLedges.Blocking(mesh, [east], FieldLedges.Intended(links)).IsWalkable(new(0, 15, 8)));
        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(spot, plan.Corners[plan.Crossings.Single().Corner]);
        Assert.EndsWith(" ledges", plan.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AGraphStillLoadingIsHandedOnUntilItHasLoaded()
    {
        var reading = new TaskCompletionSource<WalkGraph?>();
        var graphs = new LedgeGraphs((_, _) => reading.Task, (_, _) => [South], (_, _) => []);

        Assert.Same(reading.Task, graphs.Load(0, 1));
        reading.SetResult(Tile());
        Assert.False((await graphs.Load(0, 1)!)!.IsWalkable(new(0, 4, 0)));
        Assert.Same(graphs.Load(0, 1), graphs.Load(0, 1));
    }

    [Fact]
    public void AWayOffTheLedgesIsKeptWhenThePlainPlanFindsNone() =>
        Assert.Equal("around ledges", new LedgeRoutePlanner(Fixed(100, "around"),
            new Planned(RoutePlan.Failed(RouteOutcome.NoPath, "plain")), () => true).Plan(1, default, default).Detail);

    [Fact]
    public void WithoutTheIntendedPlacesTheMarginWouldCloseTheWayToTheDrop()
    {
        var mesh = Mesh(NavBytes.Layer.Open(3, 0, Size, 20));
        var east = new LedgeLine([.. Enumerable.Range(0, 4).Select(i => new Vector3(320, 0, 10 + (100 * i)))], new(1, 0));

        Assert.False(FieldLedges.Blocking(mesh, [east], []).IsWalkable(new(0, 15, 8)));
    }

    [Fact]
    public void AFloorBelowTheLedgeKeepsItsCells()
    {
        // A second layer of the same tile 300 units down: the margin spreads over linked cells only.
        var mesh = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [NavBytes.Layer.Open(0, 0, Size, 20).Entry(), NavBytes.Layer.Open(0, 0, Size, 20, floor: -300, layer: 1).Entry()],
            cellSize: 20, tileCells: Size, climb: 50))!);

        var kept = FieldLedges.Blocking(mesh, [South], []);

        Assert.NotNull(kept.CellAt(new(10, -300, 10), 10));
        Assert.Null(kept.CellAt(new(10, 0, 10), 10));
    }

    [Fact]
    public void OnlyFallHighAndOpenLedgesAreRead()
    {
        const string Json = """
            {"field":"f_0001_001","ledges":[
              {"band":"step","out":[0,-1],"points":[[1,2,3]]},
              {"band":"fall","out":[0,-1],"points":[[1,2,3],[4,5,6]]},
              {"band":"high","out":[1,0],"points":[[7,8,9]]},
              {"band":"open","out":[1,0],"points":[]},
              {"band":"open","points":[[1,2,3]]}]}
            """;

        var (field, ledges) = FieldLedges.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)));

        Assert.Equal("f_0001_001", field);
        Assert.Equal([2, 1], ledges.Select(l => l.Points.Count));
        Assert.Equal(new Vector2(1, 0), ledges[1].Out);
        Assert.Equal([LedgeBand.Fall, LedgeBand.High], ledges.Select(l => l.Band));
    }

    [Fact]
    public void TheReleasedFieldsShipTheirLedges()
    {
        Assert.NotEmpty(FieldLedges.For(150, 2));
        Assert.Empty(FieldLedges.For(9999, 999));
    }

    [Theory]
    [InlineData(false, "plain")]
    [InlineData(true, "around ledges")]
    public void TheSettingPicksThePlanner(bool on, string detail) =>
        Assert.Equal(detail, new LedgeRoutePlanner(Fixed(100, "around"), Fixed(100, "plain"), () => on).Plan(1, default, default).Detail);

    [Fact]
    public void AMuchLongerWayOffTheLedgesIsNotTaken() =>
        Assert.Equal("plain ledges-longer", new LedgeRoutePlanner(Fixed(400, "around"), Fixed(100, "plain"), () => true)
            .Plan(1, default, default).Detail);

    [Fact]
    public void AWayOverOtherCrossingsOrGapsIsNotTaken()
    {
        var jump = Found(100, "around crossings=(1,1)->(2,2)") with { Crossings = [new(0, 100, CrossingKind.JumpDown)] };

        Assert.Equal("plain ledges-other", new LedgeRoutePlanner(new Planned(jump), Fixed(100, "plain"), () => true)
            .Plan(1, default, default).Detail);
        Assert.Equal("plain ledges-other", new LedgeRoutePlanner(Fixed(100, "around gaps=(1,1)"), Fixed(100, "plain"), () => true)
            .Plan(1, default, default).Detail);
    }

    [Fact]
    public void ALoadingGraphIsSaidAsLoading()
    {
        var loading = RoutePlan.Failed(RouteOutcome.Loading, "loading");

        Assert.Same(loading, new LedgeRoutePlanner(new Planned(loading), Fixed(100, "plain"), () => true).Plan(1, default, default));
    }

    private static LedgeLine Line(float z, float outZ) =>
        new([.. Enumerable.Range(0, 4).Select(i => new Vector3(10 + (100 * i), 0, z))], new(0, outZ));

    private static WalkGraph Tile() => Mesh();

    private static NavBytes.Layer Strip()
    {
        var strip = NavBytes.Layer.Open(0, 0, Size, 20);
        for (var y = 3; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                strip = strip.Blocked(x, y);
            }
        }
        return strip;
    }

    // The first tile, or the one given, then any more.
    private static WalkGraph Mesh(params NavBytes.Layer[] layers) => new(NavMeshFile.Parse(NavBytes.File(
        layers.Length > 0 && layers[0].Tx == 0
            ? [.. layers.Select(layer => layer.Entry())]
            : [NavBytes.Layer.Open(0, 0, Size, 20).Entry(), .. layers.Select(layer => layer.Entry())],
        cellSize: 20, tileCells: Size, climb: 50))!);

    private static LedgeRoutePlanner Planner(WalkGraph mesh, IReadOnlyList<LedgeLine> ledges, FieldLinks? links = null)
    {
        NavRoutePlanner Over(Func<int, int, Task<WalkGraph?>?> load) =>
            new(map => (0, map), load, crossings: (_, _) => links);
        var cells = Task.FromResult<WalkGraph?>(mesh);
        var graphs = new LedgeGraphs((_, _) => cells, (_, _) => ledges, (_, _) => FieldLedges.Intended(links));
        return new(Over(graphs.Load), Over((_, _) => cells), () => true);
    }

    private static FieldLinks Links(string rows) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
        $$"""{"fields":[{"field":"x","gaps":[],"crossings":[{{rows}}]}]}""")))["x"];

    // A found plan whose corners run straight along x for length units.
    private static Planned Fixed(float length, string detail) => new(Found(length, detail));

    private static RoutePlan Found(float length, string detail) =>
        new(RouteOutcome.Found, [Vector3.Zero, new(length, 0, 0)], detail);

    private sealed class Planned(RoutePlan plan) : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => plan;

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor) => plan;
    }
}
