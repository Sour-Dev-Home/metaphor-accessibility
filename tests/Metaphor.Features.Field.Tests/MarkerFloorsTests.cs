using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>A marker's floor (#2048): the number of its icon-point file is the slot of its floor on the map's minimap, so
/// <c>O</c> leads to that floor or says it can't, and never takes the spot below it as the objective. The floors' heights
/// are map 159's (<c>f_0153_004</c>, game build 548ddc95…); the ground, fields and points are made up.</summary>
[Trait("Category", "Unit")]
public sealed class MarkerFloorsTests
{
    private const int Map = 7;

    // The marker's ground position, and the heights of the ground on floors 1 and 2 (1100 up and 2400 up).
    private const float At = 20;
    private const float Below = 1306;
    private const float Above = 2443;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165, 0x1166, 0x3c17];
    private readonly Dictionary<string, byte[]> archive = [];
    private (int Record, float Height)[] floors = [(5, 0), (5, 1100), (5, 2400), (5, 3000)];
    private ObjectiveWaypoint[] waypoints = [];
    private WalkGraph? graph;

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new MiniMapFrameSource(
            () => (MiniMapFramesTests.Sets((Map, floors)), MiniMapFramesTests.Data((5, 1000, 2000, 10), (6, 1000, 2010, 10))),
            _ => { }, MiniMapFramesTests.Inline),
        waypoints, (a, b) => (a, b) == (1, 2) ? graph : null);

    // The kind-5 marker of the top dungeon flag 0x3c17 (row 11) at (At, At), in icon-point file number variant.
    private void Marker(int variant, int kind = 5, int index = 11)
    {
        archive[MapIconPoints.ArchivePath(1, 2, variant)] = MapIconPointsTests.File((98, 198, kind, index));
        archive[MapIconPoints.ExistingPath] = MapIconPointsTests.Existing((1, 2, variant));
    }

    // Ground at the marker at each height, one 40-unit tile of cells each.
    private void Ground(params float[] heights) => graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
        heights.Select((height, layer) => NavBytes.Layer.Open(0, 0, floor: height, layer: layer).Entry())))!);

    private static FieldPose On(float y, float x = At, float z = At) => new(x, y, z, 0);

    [Fact]
    public void UnderAMarkerOnAFloorAboveIsNotAtTheObjective()
    {
        Marker(variant: 2);
        Ground(Below);

        var answer = Guide().Find(Map, On(Below));

        Assert.Null(answer.Target);
        Assert.Equal(ObjectiveGuide.AboveText, answer.Text);
    }

    [Fact]
    public void OverAMarkerOnAFloorBelowIsNotAtTheObjective()
    {
        Marker(variant: 0);
        Ground(Below);

        Assert.Equal(ObjectiveGuide.BelowText, Guide().Find(Map, On(Below)).Text);
    }

    [Fact]
    public void GroundAtTheMarkerOnItsOwnFloorIsTheTargetFromAnyFloor()
    {
        Marker(variant: 2);
        Ground(Below, Above);

        var target = Guide().Find(Map, On(Below)).Target!;

        Assert.Equal((At, Above, At), (target.Unit.X, target.Unit.Y, target.Unit.Z));
        Assert.Equal(Above, target.Height);
        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, On(Above)).Text);
    }

    [Fact]
    public void GroundOfItsFloorPastArrivingIsTheTargetItself()
    {
        // As map 159's, 255 units from its marker: the nearest cell's middle, 200 units east.
        Marker(variant: 2);
        graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [NavBytes.Layer.Open(0, 0, size: 1, cellSize: 40, floor: Below).Entry(), NavBytes.Layer.Open(5, 0, size: 1, cellSize: 40, floor: Above, layer: 1).Entry()],
            cellSize: 40, tileCells: 1))!);

        var target = Guide().Find(Map, On(Below)).Target!;

        Assert.Equal((220f, Above, 20f), (target.Unit.X, target.Unit.Y, target.Unit.Z));
        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, On(Above, x: 220)).Text);
    }

    [Fact]
    public void WithNoNavmeshAMarkerOnAnotherFloorIsLedToButNotReached()
    {
        Marker(variant: 2);

        Assert.Equal(2400f, Guide().Find(Map, On(Below)).Target?.Height);
        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, On(Above)).Text);
    }

    // #2102: with no ground at it, as map 167's, a marker still gives the heights of its floor, from any floor.
    [Theory]
    [InlineData(2, Below, 2400, 3000)]
    [InlineData(2, Above, 2400, 3000)]
    [InlineData(0, Above, float.NegativeInfinity, 1100)]
    [InlineData(3, Below, 3000, float.PositiveInfinity)]
    public void AMarkerWithNoGroundAtItGivesItsFloor(int variant, float player, float from, float to)
    {
        Marker(variant);
        graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([NavBytes.Layer.Open(50, 0, floor: Below).Entry()]))!);

        Assert.Equal(new FloorSpan(from, to), Guide().Find(Map, On(player, x: 900)).Target?.Floor);
    }

    [Fact]
    public void WithNoNavmeshWalkingUnderAMarkerIsNotArriving()
    {
        // Pressed on the marker's floor before the navmesh loads, the height is kept for the whole walk.
        Marker(variant: 2);

        Assert.Equal(Above, Guide().Find(Map, On(Above, x: 900)).Target?.Height);
    }

    [Fact]
    public void OnAMarkersFloorWithGroundOnOthersOnlyThereIsNoPath()
    {
        Marker(variant: 2);
        Ground(Below);

        Assert.Equal(ObjectiveGuide.NoPathText, Guide().Find(Map, On(Above)).Text);
    }

    [Fact]
    public void AMarkerWithNoPathLeavesTheOtherMarkersToLeadTo()
    {
        Marker(variant: 2);
        archive[MapIconPoints.ArchivePath(1, 2, 1)] = MapIconPointsTests.File((98, 198, 5, 11));
        archive[MapIconPoints.ExistingPath] = MapIconPointsTests.Existing((1, 2, 1), (1, 2, 2));
        Ground(Below);

        Assert.Equal(Below, Guide().Find(Map, On(Below, x: 900)).Target?.Height);
    }

    [Fact]
    public void ADraftWaypointStaysWhenTheMarkerHasNoPath()
    {
        Marker(variant: 2);
        Ground(Below);
        waypoints = [new("f_0001_002", 1, 900, -900, Draft: true)];

        Assert.Equal(900f, Guide().Find(Map, On(Below)).Target?.Unit.X);
    }

    [Fact]
    public void GroundJustUnderTheLowestFloorsHeightIsThatFloors()
    {
        Marker(variant: 0);
        Ground(-60);

        Assert.Equal(-60f, Guide().Find(Map, On(Above)).Target?.Height);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OnAMapWithOneFloorAMarkerKeepsThePlayersHeight(int variant)
    {
        // Variant 1 as map 185's (f_0155_003): one floor, and a file numbered 1.
        floors = [(5, 0)];
        Marker(variant);
        Ground(Below);

        var away = Guide().Find(Map, On(Below, x: 900)).Target!;

        Assert.Equal((At, Below, At), (away.Unit.X, away.Unit.Y, away.Unit.Z));
        Assert.Null(away.Height);
        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, On(Below)).Text);
    }

    [Fact]
    public void WhereTheFloorsFramesDifferAMarkerKeepsThePlayersHeight()
    {
        // As map 114's, whose frames are two parts of the ship (#1871 row 26).
        floors = [(5, 0), (6, 1100), (5, 2400)];
        Marker(variant: 2);
        Ground(Below);

        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, On(Below)).Text);
    }
}
