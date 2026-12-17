namespace Metaphor.Features.Field.Tests;

/// <summary>At night in the inns the objective is inside, not past the front door the game keeps shut (#2109): the
/// shipped drafts of rows 10, 15, 24 and 28, and of rows 16 and 17 at night (#2111), from the game's files (build 548ddc95,
/// docs/findings/objective-town-steps-chapter-1-static.md). No ear has checked them.</summary>
public class ObjectiveInnNightTests
{
    private const int Inn = 20;
    private const int CliffInn = 29;
    private const int GuestRoom = 452;

    private static readonly (float X, float Y, float Z) FrontDoor = (0.8f, 0, 681.1f);
    private static readonly (float X, float Y, float Z) PastTheBedroomDoor = (1632, 43, -735);
    private static readonly (float X, float Y, float Z) WayToTheBar = (1245.3f, 43, -550);
    private static readonly (float X, float Y, float Z) Maria = (170.2f, 1.3f, -355.6f);
    private static readonly (float X, float Y, float Z) WayToTheCorridor = (300, 5, 345.3f);
    private static readonly (float X, float Y, float Z) AlongTheCorridor = (1700, 43, -632.8f);
    private static readonly (float X, float Y, float Z) InsideTheBedroomDoor = (1638.4f, 43, -500);
    private static readonly (float X, float Y, float Z) Bed = (1604.6f, 69, -140);
    private static readonly (float X, float Y, float Z) InTheBar = (0, 0, 393);

    // Spots over the bar and its side rooms, the corridor and the bedroom, the map's arrivals among them.
    public static TheoryData<float, float> BarSpots => new()
    {
        { 0, 393 }, { 103.6f, 348.8f }, { 0, -410.6f }, { 0, -666 }, { -220, -600 }, { 150, -700 }, { -200, 300 },
        { -220, 580 }, { 400, -800 }, { -400, -600 },
    };

    public static TheoryData<float, float> CorridorSpots => new()
    {
        { 1245.5f, -632.8f }, { 1500, -620 }, { 1585, -640 }, { 1632.9f, -633.8f },
    };

    public static TheoryData<float, float> BedroomSpots => new()
    {
        { 1631.6f, -406.6f }, { 1631.6f, -382.3f }, { 1633, -490 }, { 1770, -480 }, { 1633, -440 },
    };

    [Theory]
    [MemberData(nameof(BedroomSpots))]
    public void OnRowTenOLeadsOutOfTheBedroom(float x, float z) =>
        Assert.Equal(PastTheBedroomDoor, Target(Shipped(10), Inn, (x, 43, z)));

    [Theory]
    [MemberData(nameof(CorridorSpots))]
    public void OnRowTenOLeadsFromTheCorridorToTheBar(float x, float z) =>
        Assert.Equal(WayToTheBar, Target(Shipped(10), Inn, (x, 43, z)));

    [Theory]
    [MemberData(nameof(BarSpots))]
    public void OnRowTenOLeadsToMariaFromAllOfTheBar(float x, float z) =>
        Assert.Equal(Maria, Target(Shipped(10), Inn, (x, 0, z)));

    [Theory]
    [MemberData(nameof(BarSpots))]
    public void OnRowsFifteenAndTwentyFourOLeadsFromTheBarToTheCorridor(float x, float z)
    {
        Assert.Equal(WayToTheCorridor, Target(Shipped(15), Inn, (x, 0, z)));
        Assert.Equal(WayToTheCorridor, Target(Shipped(24), Inn, (x, 0, z)));
    }

    [Theory]
    [MemberData(nameof(CorridorSpots))]
    public void OnRowsFifteenAndTwentyFourOLeadsFromTheCorridorToTheBedroom(float x, float z)
    {
        // Along the corridor first, then in at the door (x 1638.4), not through the wall beside it.
        var expected = x < 1590 ? AlongTheCorridor : InsideTheBedroomDoor;
        Assert.Equal(expected, Target(Shipped(15), Inn, (x, 43, z)));
        Assert.Equal(expected, Target(Shipped(24), Inn, (x, 43, z)));
    }

    [Theory]
    [MemberData(nameof(BedroomSpots))]
    public void OnRowsFifteenAndTwentyFourOLeadsToTheBedInTheBedroom(float x, float z)
    {
        Assert.Equal(Bed, Target(Shipped(15), Inn, (x, 43, z)));
        Assert.Equal(Bed, Target(Shipped(24), Inn, (x, 43, z)));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    public void OnTheNecromancersRowsOLeadsToTheBedAtNightOnly(int row)
    {
        var night = Shipped(row, night: true);

        Assert.Equal(WayToTheCorridor, Target(night, Inn, InTheBar));
        Assert.Equal(AlongTheCorridor, Target(night, Inn, (1245.5f, 43, -632.8f)));
        Assert.Equal(InsideTheBedroomDoor, Target(night, Inn, (1632.9f, 43, -633.8f)));
        Assert.Equal(Bed, Target(night, Inn, (1631.6f, 43, -406.6f)));
        Assert.Equal(FrontDoor, Target(Shipped(row), Inn, InTheBar));
    }

    [Fact]
    public void MariaAndTheBedAreArrivedAt()
    {
        Assert.Equal(ObjectiveGuide.ArrivedText, Shipped(10).Find(Inn, At(Maria)).Text);
        Assert.Equal(ObjectiveGuide.ArrivedText, Shipped(15).Find(Inn, At(Bed)).Text);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(11)]
    [InlineData(14)]
    [InlineData(16)]
    [InlineData(23)]
    [InlineData(25)]
    [InlineData(30)]
    public void OnTheOtherRowsTheInnStillLeadsToItsFrontDoor(int row) =>
        Assert.Equal(FrontDoor, Target(Shipped(row), Inn, InTheBar));

    [Fact]
    public void OnRowTwentyEightOLeadsToTheGuestRoomAndItsBed()
    {
        var guide = Shipped(28);

        Assert.Equal((-520f, 0f, 670f), Target(guide, CliffInn, (-115.7f, 0, 0)));
        Assert.Equal((-155.6f, 22.8f, -184.6f), Target(guide, GuestRoom, (85.9f, 0.9f, 206.4f)));
    }

    private static FieldPose At((float X, float Y, float Z) spot) => new(spot.X, spot.Y, spot.Z, 0);

    private static (float X, float Y, float Z)? Target(ObjectiveGuide guide, int map, (float X, float Y, float Z) at) =>
        guide.Find(map, At(at)).Target is { } target ? (target.Unit.X, target.Unit.Y, target.Unit.Z) : null;

    // The shipped waypoints with objective row `row` current.
    private static ObjectiveGuide Shipped(int row, bool night = false)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        List<MainMissionRow> rows = [.. Enumerable.Range(0, 40).Select(index => new MainMissionRow(MainMissionFlags.First + index, $"A{index}"))];
        return new(
            flag => flag <= MainMissionFlags.First + row || (night && flag == CalendarFlags.Night), () => rows,
            map => map switch { Inn => (11, 1), CliffInn => (12, 2), GuestRoom => (12, 1), _ => null },
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }
}
