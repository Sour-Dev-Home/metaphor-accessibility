using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Obstacles learned from blocked bumps (#2198), over made-up bumps and a made-up 8 × 8 tile of 10-unit cells
/// from the origin, floor 0; no game data. Cell (x, y)'s centre is (10x + 5, 10y + 5).</summary>
[Trait("Category", "Unit")]
public sealed class BumpSpotsTests
{
    private const int Size = 8;

    private static double Degrees(double degrees) => degrees * Math.PI / 180;

    private static Bump At(float x, float z, double headingDegrees = 0, float y = 0) =>
        new(x, y, z, Degrees(headingDegrees), 0);

    private static WalkGraph Graph() =>
        new(NavMeshFile.Parse(NavBytes.File([NavBytes.Layer.Open(0, 0, Size, floor: 0).Entry()], tileCells: Size, climb: 2))!);

    private static NavCell Cell(int x, int y) => new(0, x, y);

    [Theory]
    [InlineData(60, true)]
    [InlineData(61, true)]
    [InlineData(59, false)]
    [InlineData(180, true)]
    [InlineData(0, false)]
    public void ASpotNeedsTwoBumpsFromFacingsAtLeastSixtyDegreesApart(double apart, bool confirmed)
    {
        var spot = Assert.Single(BumpSpots.Merge([At(100, 100, 10), At(100, 100, 10 + apart)]));

        Assert.Equal(confirmed, spot.Confirmed);
    }

    [Fact]
    public void ManyBumpsFromTheSameSideNeverConfirm()
    {
        var spot = Assert.Single(BumpSpots.Merge(Enumerable.Range(0, 20).Select(_ => At(100, 100, 45))));

        Assert.False(spot.Confirmed);
        Assert.Empty(BumpSpots.ConfirmedCentres(spot.Bumps));
    }

    [Fact]
    public void FacingsAcrossTheWrapAroundAreMeasuredTheShortWay()
    {
        // 350° and 10° are 20° apart, not 340°.
        Assert.Equal(20, BumpSpots.Turn(Degrees(350), Degrees(10)), 6);
        Assert.Equal(20, BumpSpots.Turn(Degrees(10) + (2 * Math.PI), Degrees(350)), 6);
        Assert.False(BumpSpots.Confirmed([At(0, 0, 350), At(0, 0, 10)]));
    }

    [Fact]
    public void BumpsWithinTheAgentRadiusMergeAndOthersStayApart()
    {
        var spots = BumpSpots.Merge([At(100, 100), At(130, 100), At(300, 100), At(100, 100, y: 400)]);

        Assert.Equal(3, spots.Count);
        Assert.Equal(new Vector3(115, 0, 100), spots[0].Centre);
        Assert.Equal(2, spots[0].Bumps.Count);
        Assert.Single(spots[1].Bumps);
        Assert.Equal(400, spots[2].Centre.Y);
    }

    [Fact]
    public void ABumpJustOutsideTheRadiusStartsASpotOfItsOwn()
    {
        Assert.Single(BumpSpots.Merge([At(0, 0), At(BumpSpots.MergeRadius, 0)]));
        Assert.Equal(2, BumpSpots.Merge([At(0, 0), At(BumpSpots.MergeRadius + 1, 0)]).Count);
    }

    [Fact]
    public void ConfirmedSpotsBlockTheCellsNearThemAndNoOthers()
    {
        var graph = Graph();
        var blocked = BumpSpots.Blocking(graph, [new Vector3(45, 0, 45)], 12);

        Assert.False(blocked.IsWalkable(Cell(4, 4)));
        Assert.False(blocked.IsWalkable(Cell(3, 4)));
        Assert.True(blocked.IsWalkable(Cell(0, 0)));
        Assert.True(blocked.IsWalkable(Cell(7, 7)));
        Assert.True(graph.IsWalkable(Cell(4, 4)));
    }

    [Fact]
    public void ASpotOnAnotherFloorBlocksNothing()
    {
        var blocked = BumpSpots.Blocking(Graph(), [new Vector3(45, 500, 45)], 12);

        Assert.True(blocked.IsWalkable(Cell(4, 4)));
    }

    [Fact]
    public void NoSpotsLeaveTheGraphItself()
    {
        var graph = Graph();

        Assert.Same(graph, BumpSpots.Blocking(graph, [], BumpSpots.BlockRadius));
    }

    [Fact]
    public void ARouteGoesRoundAConfirmedSpot()
    {
        var graph = Graph();
        Assert.Contains(Cell(4, 4), PathFinder.Path(graph, Cell(0, 4), Cell(7, 4))!);

        var path = PathFinder.Path(BumpSpots.Blocking(graph, [new Vector3(45, 0, 45)], 12), Cell(0, 4), Cell(7, 4));

        Assert.NotNull(path);
        Assert.DoesNotContain(Cell(4, 4), path);
    }

    [Fact]
    public async Task TheGraphsAskedForTheirSpotsBlockThemAndReuseTheGraphWhileTheyAreUnchanged()
    {
        var plain = Task.FromResult<WalkGraph?>(Graph());
        IReadOnlyList<Vector3> spots = [];
        var graphs = new PropGraphs((_, _) => plain, (_, _) => [], (_, _) => spots);

        Assert.Same(await plain, await graphs.Load(1, 2)!);

        spots = [new Vector3(45, 0, 45)];
        var first = (await graphs.Load(1, 2)!)!;
        Assert.False(first.IsWalkable(Cell(4, 4)));
        Assert.Same(first, await graphs.Load(1, 2)!);

        spots = [new Vector3(45, 0, 45)];
        Assert.NotSame(first, await graphs.Load(1, 2)!);
    }

    [Fact]
    public async Task AGraphWithNoSpotSourceIsAsBefore()
    {
        var plain = Task.FromResult<WalkGraph?>(Graph());

        Assert.Same(await plain, await new PropGraphs((_, _) => plain, (_, _) => []).Load(1, 2)!);
    }

    [Fact]
    public void TheLogFileReadsBackWhatItWroteAndRefusesOtherShapes()
    {
        var fields = new Dictionary<string, List<Bump>> { ["f_0151_007"] = [new(1.5f, 2, 3, 0.25, 1700000000)] };

        var read = BumpLogFile.Parse(BumpLogFile.Write(fields));

        Assert.Equal(fields["f_0151_007"], read!["f_0151_007"]);
        Assert.Null(BumpLogFile.Parse("not json"));
        Assert.Null(BumpLogFile.Parse("{\"fields\": {\"f\": [{\"x\": 1}]}}"));
        Assert.Null(BumpLogFile.Parse("[]"));
        Assert.Equal("f_0151_007", BumpLogFile.FieldName(151, 7));
    }
}
