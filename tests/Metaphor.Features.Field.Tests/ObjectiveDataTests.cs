namespace Metaphor.Features.Field.Tests;

/// <summary>The objective guidance's own data (#652): <c>data/objectives/map-to-world.json</c>, each field's fitted
/// conversion, and <c>waypoints.json</c>, the hand-written waypoints. Made-up fields and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveDataTests
{
    [Fact]
    public void AConversionIsAnOriginPlusAScalePerAxis()
    {
        var fitted = ObjectiveData.ParseConversions("""
            { "maps": [ { "field": "f_0001_001", "originX": -100, "originZ": 50.5, "scaleX": 2, "scaleZ": -0.5 } ] }
            """);

        Assert.Equal((1900f, 0.5f), fitted.ToWorld(new(1, "f_0001_001", null), 1000, 100));
        Assert.Null(fitted.ToWorld(new(1, "f_0001_002", null), 1000, 100));
    }

    [Fact]
    public void AWaypointIsAFieldARowAndAWorldPosition()
    {
        var waypoints = ObjectiveData.ParseWaypoints("""
            { "waypoints": [ { "field": "f_0001_001", "row": 1, "x": -2269.4, "z": 8609.8 } ] }
            """);

        Assert.Equal([new ObjectiveWaypoint("f_0001_001", 1, -2269.4f, 8609.8f)], waypoints);
    }

    // #1582: a height, so a route over several floors knows which one a point is on, and the game build it was logged on.
    [Fact]
    public void AWaypointMayGiveItsHeightAndTheBuildItWasLoggedOn()
    {
        var waypoints = ObjectiveData.ParseWaypoints("""
            { "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 1, "y": 2194.9, "z": 3, "build": "548ddc95" } ] }
            """);

        Assert.Equal([new ObjectiveWaypoint("f_0001_001", 1, 1, 3, Y: 2194.9f, Build: "548ddc95")], waypoints);
    }

    // #2109
    [Fact]
    public void AWaypointMayServeOneRoomOfItsField()
    {
        var waypoint = Assert.Single(ObjectiveData.ParseWaypoints("""
            { "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 1, "z": 3, "within": [-5, -6.5, 7, 8] } ] }
            """));

        Assert.Equal(new WaypointRoom(-5, -6.5f, 7, 8), waypoint.Room);
    }

    // #1097: a draft, mined from the game's data for a walk to verify, may cover a run of rows (a shop's way out is the
    // same at every row).
    [Fact]
    public void ADraftWaypointIsMarkedAndMayCoverARunOfRows()
    {
        var waypoints = ObjectiveData.ParseWaypoints("""
            { "waypoints": [ { "field": "f_0011_004", "row": 2, "lastRow": 4, "x": 1, "z": 2, "draft": true } ] }
            """);

        Assert.Equal([2, 3, 4], waypoints.Select(waypoint => waypoint.Row));
        Assert.All(waypoints, waypoint => Assert.True(waypoint.Draft));
        Assert.All(waypoints, waypoint => Assert.Equal((1f, 2f), (waypoint.X, waypoint.Z)));
        Assert.False(ObjectiveData.ParseWaypoints("""
            { "waypoints": [ { "field": "f_0011_004", "row": 2, "x": 1, "z": 2, "draft": false } ] }
            """).Single().Draft);
    }

    // #1097: a hand-placed waypoint always wins; the drafts on its field and row are left out, wherever they are in the
    // file, and the drafts on the other rows stay.
    [Fact]
    public void AHandPlacedWaypointReplacesTheDraftsOnItsFieldAndRow()
    {
        var waypoints = ObjectiveData.ParseWaypoints("""
            { "waypoints": [
              { "field": "f_0150_006", "row": 4, "lastRow": 6, "x": 1, "z": 1, "draft": true },
              { "field": "f_0150_006", "row": 5, "x": 2, "z": 2 },
              { "field": "f_0150_007", "row": 5, "x": 3, "z": 3, "draft": true } ] }
            """);

        Assert.Equal(
            [("f_0150_006", 4, 1f, true), ("f_0150_006", 6, 1f, true), ("f_0150_006", 5, 2f, false), ("f_0150_007", 5, 3f, true)],
            waypoints.Select(w => (w.Field, w.Row, w.X, w.Draft)));
    }

    [Theory]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "draft": "yes" } ] }""",
        "waypoints.json: f_0001_001: draft must be true or false")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 3, "lastRow": 2, "x": 0, "z": 0 } ] }""",
        "waypoints.json: f_0001_001: lastRow must be a whole number from row to row + 1000")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 3, "lastRow": 1004, "x": 0, "z": 0 } ] }""",
        "waypoints.json: f_0001_001: lastRow must be a whole number from row to row + 1000")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 3, "lastRow": 4.5, "x": 0, "z": 0 } ] }""",
        "waypoints.json: f_0001_001: lastRow must be a whole number from row to row + 1000")]
    public void ADraftOrRowRunOutsideTheSchemaIsRefused(string json, string problem)
    {
        var refused = Assert.Throws<FormatException>(() => ObjectiveData.ParseWaypoints(json));

        Assert.StartsWith(problem, refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json", "map-to-world.json: isn't JSON")]
    [InlineData("""{ "fields": [] }""", "map-to-world.json: must hold one object with maps, a list")]
    [InlineData("""{ "maps": [], "extra": 1 }""", "map-to-world.json: holds extra")]
    [InlineData("""{ "maps": [ 1 ] }""", "map-to-world.json: each of maps must be an object")]
    [InlineData("""{ "maps": [ { "field": "map1", "originX": 0, "originZ": 0, "scaleX": 1, "scaleZ": 1 } ] }""",
        "map-to-world.json: each row needs field")]
    [InlineData("""{ "maps": [ { "field": "f_0001_001", "originX": "0", "originZ": 0, "scaleX": 1, "scaleZ": 1 } ] }""",
        "map-to-world.json: f_0001_001: originX must be a number")]
    [InlineData("""{ "maps": [ { "field": "f_0001_001", "originX": 0, "originZ": 0, "scaleX": 0, "scaleZ": 1 } ] }""",
        "map-to-world.json: f_0001_001: scaleX must be a number other than 0")]
    [InlineData("""{ "maps": [ { "field": "f_0001_001", "originX": 0, "originZ": 0, "scaleX": 1 } ] }""",
        "map-to-world.json: f_0001_001: scaleZ must be a number")]
    [InlineData("""{ "maps": [ { "field": "f_0001_001", "originX": 0, "originZ": 0, "scaleX": 1, "scaleZ": 1, "turn": 1 } ] }""",
        "map-to-world.json: holds turn")]
    public void AConversionOutsideTheSchemaIsRefused(string json, string problem)
    {
        var refused = Assert.Throws<FormatException>(() => ObjectiveData.ParseConversions(json));

        Assert.StartsWith(problem, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldConvertedTwiceIsRefused()
    {
        var refused = Assert.Throws<FormatException>(() => ObjectiveData.ParseConversions("""
            { "maps": [
              { "field": "f_0001_001", "originX": 0, "originZ": 0, "scaleX": 1, "scaleZ": 1 },
              { "field": "f_0001_001", "originX": 0, "originZ": 0, "scaleX": 1, "scaleZ": 1 } ] }
            """));

        Assert.Equal("map-to-world.json: f_0001_001 is there twice", refused.Message);
    }

    [Theory]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "x": 0, "z": 0 } ] }""",
        "waypoints.json: a waypoint on f_0001_001 needs row")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": -1, "x": 0, "z": 0 } ] }""",
        "waypoints.json: a waypoint on f_0001_001 needs row")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0 } ] }""",
        "waypoints.json: f_0001_001: z must be a number")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "height": 0 } ] }""",
        "waypoints.json: holds height")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "y": "0" } ] }""",
        "waypoints.json: f_0001_001: y must be a number")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "build": 548 } ] }""",
        "waypoints.json: f_0001_001: build must be")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "build": "v1.0" } ] }""",
        "waypoints.json: f_0001_001: build must be")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "after": 15375 } ] }""",
        "waypoints.json: f_0001_001: after must be a dungeon mission flag")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "before": "0x1166" } ] }""",
        "waypoints.json: f_0001_001: before must be a dungeon mission flag")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "after": "0x3c99" } ] }""",
        "waypoints.json: f_0001_001: after must be a dungeon mission flag")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "after": "0x3c10", "before": "0x3c10" } ] }""",
        "waypoints.json: f_0001_001: after and before must differ")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": "3", "x": 0, "z": 0 } ] }""",
        "waypoints.json: a waypoint on f_0001_001 needs row")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "within": [0, 0, 5] } ] }""",
        "waypoints.json: f_0001_001: within must be [least x, least z, greatest x, greatest z]")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "within": [5, 0, 5, 9] } ] }""",
        "waypoints.json: f_0001_001: within must be [least x, least z, greatest x, greatest z]")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 1, "x": 0, "z": 0, "within": [0, 0, "5", 9] } ] }""",
        "waypoints.json: f_0001_001: within must be [least x, least z, greatest x, greatest z]")]
    [InlineData("""{ "waypoints": [], "markers": [ { "field": "f_0001_001", "row": 1 } ] }""",
        "waypoints.json: f_0001_001: a marker gate needs after, before or off")]
    [InlineData("""{ "waypoints": [], "markers": [ { "field": "f_0001_001", "row": 1, "before": "0x3c0f", "x": 0 } ] }""",
        "waypoints.json: holds x")]
    [InlineData("""{ "waypoints": [], "markers": {} }""", "waypoints.json: must hold one object with markers, a list")]
    public void AWaypointOutsideTheSchemaIsRefused(string json, string problem)
    {
        var refused = Assert.Throws<FormatException>(() => ObjectiveData.ParseWaypoints(json));

        Assert.StartsWith(problem, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AWaypointAndAFieldsMarkersMayBeGatedByDungeonFlags()
    {
        const string json = """
            { "waypoints": [ { "field": "f_0150_002", "row": 5, "x": 1, "z": 2, "after": "0x3c0f", "before": "0x3C10" } ],
              "markers": [ { "field": "f_0150_002", "row": 5, "before": "0x3c0f" } ] }
            """;

        Assert.Equal([new ObjectiveWaypoint("f_0150_002", 5, 1, 2, new(0x3c0f, 0x3c10))], ObjectiveData.ParseWaypoints(json));
        Assert.Equal([new MarkerGate("f_0150_002", 5, new(null, 0x3c0f))], ObjectiveData.ParseMarkerGates(json));
        Assert.Empty(ObjectiveData.ParseMarkerGates("""{ "waypoints": [] }"""));
    }

    // #1871 row 23 (docs/findings/objective-row-23-bounty-clerk-static.md): the capital's districts lead to the barracks
    // door, the game's off-ground marker set off, and both barracks lead to the ground's end at their clerk.
    [Fact]
    public void TheBountyRowLeadsThroughTheBarracksDoorToTheClerk()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "objectives", ObjectiveData.WaypointsFile));
        string[] fields = ["f_0001_001", "f_0001_002", "f_0001_003", "f_0002_001", "f_0011_007"];
        var row = ObjectiveData.ParseWaypoints(json).Where(waypoint => waypoint.Row == 23 && fields.Contains(waypoint.Field))
            .ToList();

        Assert.Equal(fields, row.Select(waypoint => waypoint.Field).Order(StringComparer.Ordinal));
        Assert.All(row, waypoint => Assert.True(waypoint.Draft));
        Assert.Equal((677.3f, 27.5f), row.Where(waypoint => waypoint.Field == "f_0011_007").Select(w => (w.X, w.Z)).Single());
        Assert.Contains(new MarkerGate("f_0001_003", 23, FlagGate.Off), ObjectiveData.ParseMarkerGates(json));
    }

    // #1871 row 23: "off" leaves the game's markers for a row on a field out whatever the flags.
    [Fact]
    public void AMarkerGateMayBeSetOff()
    {
        const string json = """{ "waypoints": [], "markers": [ { "field": "f_0001_003", "row": 23, "off": true } ] }""";

        var gate = Assert.Single(ObjectiveData.ParseMarkerGates(json));

        Assert.Equal(new MarkerGate("f_0001_003", 23, FlagGate.Off), gate);
        Assert.False(gate.Gate.IsOpen(_ => true));
        Assert.False(gate.Gate.IsOpen(_ => null));
        Assert.Throws<FormatException>(() => ObjectiveData.ParseMarkerGates(
            """{ "waypoints": [], "markers": [ { "field": "f_0001_003", "row": 23, "off": false } ] }"""));
        Assert.Throws<FormatException>(() => ObjectiveData.ParseMarkerGates(
            """{ "waypoints": [], "markers": [ { "field": "f_0001_003", "row": 23, "off": true, "before": "0x3c0f" } ] }"""));
    }

    [Fact]
    public void LoadReadsBothFilesAndLeavesOutABadOne()
    {
        var folder = Directory.CreateTempSubdirectory("objectives ").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, ObjectiveData.ConversionsFile), "{");
            File.WriteAllText(Path.Combine(folder, ObjectiveData.WaypointsFile),
                """
                { "waypoints": [ { "field": "f_0001_002", "row": 3, "x": 1, "z": 2 } ],
                  "markers": [ { "field": "f_0001_002", "row": 3, "after": "0x3c0c" } ] }
                """);
            var problems = new List<string>();

            var data = ObjectiveData.Load(folder, problems.Add);

            Assert.Equal(0, data.Conversions.Count);
            Assert.Single(data.Waypoints);
            Assert.Single(data.MarkerGates);
            Assert.Equal(["map-to-world.json: isn't JSON"], problems);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AMissingFolderIsEmptyAndQuiet()
    {
        var problems = new List<string>();

        var data = ObjectiveData.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), problems.Add);

        Assert.Equal(0, data.Conversions.Count);
        Assert.Empty(data.Waypoints);
        Assert.Empty(problems);
    }

    /// <summary>The check on the shipped files: both keep the schema.</summary>
    [Fact]
    public void TheRepositorysFilesKeepTheSchema()
    {
        var folder = Path.Combine(RepositoryRoot(), "data", "objectives");

        Assert.NotNull(ObjectiveData.ParseConversions(File.ReadAllText(Path.Combine(folder, ObjectiveData.ConversionsFile))));
        Assert.NotNull(ObjectiveData.ParseWaypoints(File.ReadAllText(Path.Combine(folder, ObjectiveData.WaypointsFile))));
    }

    /// <summary>The burning fort (<c>f_0150_002</c>, row 5, #1582): the game's door marker until dungeon flag
    /// <c>0x3c0f</c>, then the route up the stairs to the door until <c>0x3c10</c>, then the route on to the
    /// objective, all logged with <c>F9</c> on 2026-12-08 (game build 548ddc95).</summary>
    [Fact]
    public void TheFortsRowFiveTargetsAreGatedInStoryOrder()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "objectives", ObjectiveData.WaypointsFile));

        Assert.Contains(new MarkerGate("f_0150_002", 5, new(null, 0x3c0f)), ObjectiveData.ParseMarkerGates(json));
        var fort = ObjectiveData.ParseWaypoints(json).Where(waypoint => waypoint is { Field: "f_0150_002", Row: 5 })
            .Select(waypoint => waypoint.Gate).ToList();
        Assert.Equal([.. Enumerable.Repeat(new FlagGate(0x3c0f, 0x3c10), 4), .. Enumerable.Repeat(new FlagGate(0x3c10, null), 3)],
            fort);
    }

    /// <summary>Every shipped waypoint names the game build it was logged on (AGENTS.md rule 2).</summary>
    [Fact]
    public void EveryShippedWaypointNamesItsBuild()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "objectives", ObjectiveData.WaypointsFile));

        Assert.All(ObjectiveData.ParseWaypoints(json), waypoint => Assert.NotNull(waypoint.Build));
    }

    internal static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }
        return folder.FullName;
    }
}
