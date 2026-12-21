using Metaphor.Core.Menus;

namespace Metaphor.Features.Field.Tests;

/// <summary>The look-ahead rule, the field-to-place links and the travel map objective's answer (#1593). The fort's
/// row 4 to row 5 case reads the shipped <c>data/objectives</c> files; otherwise made-up fields and numbers.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveLookAheadTests
{
    // Rows 0 to 6 start with flags 0x1165 to 0x1171, every other one; the top set flag picks the row.
    private readonly List<MainMissionRow> rows =
        [.. Enumerable.Range(0, 7).Select(row => new MainMissionRow(0x1165 + (row * 2), "R" + row))];

    private readonly Dictionary<string, byte[]> archive = [];

    private static Func<int, bool?> AtRow(int row) => flag => flag <= 0x1165 + (row * 2);

    private MapIconPointSource Points() => new(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline);

    [Fact]
    public void TheFirstLaterRowWithAFieldIsTheTarget()
    {
        IReadOnlyList<string> Fields(int row) => row == 3 ? ["f_0001_003"] : [];

        var target = ObjectiveLookAhead.Next(1, 7, Fields, withCurrent: false)!;
        Assert.Equal(3, target.Row);
        Assert.Equal(["f_0001_003"], target.Fields);
        Assert.Equal(3, ObjectiveLookAhead.Next(3, 7, Fields, withCurrent: true)!.Row);
        Assert.Null(ObjectiveLookAhead.Next(3, 7, Fields, withCurrent: false));
    }

    [Fact]
    public void TheRuleLooksNoFurtherThanItsReachOrTheTable()
    {
        IReadOnlyList<string> Fields(int row) => row == 5 ? ["f_0001_005"] : [];

        Assert.Null(ObjectiveLookAhead.Next(1, 7, Fields, withCurrent: false));
        Assert.Null(ObjectiveLookAhead.Next(2, 5, Fields, withCurrent: false));
        Assert.Equal(5, ObjectiveLookAhead.Next(2, 7, Fields, withCurrent: false)!.Row);
    }

    [Fact]
    public void TheIndexJoinsWaypointsMarkerGatesAndTheMarkersOfEveryFieldRead()
    {
        archive[MapIconPoints.ArchivePath(1, 9, 0)] = MapIconPointsTests.File((5, 5, 4, 2), (6, 6, 5, 3));
        var points = Points();
        _ = points.For(1, 9);
        var index = new ObjectiveFieldIndex(points,
            [new("f_0001_001", 2, 0, 0), new("f_0001_001", 2, 1, 1, new(0x3c0d, null))],
            [new("f_0001_002", 2, new(null, 0x3c0d))]);

        Assert.Equal(["f_0001_001", "f_0001_002", "f_0001_009"], index.Fields(2));
        Assert.Empty(index.Fields(3));
    }

    // #1871 row 23: a marker gate set off moves the guide off the game's marker, not the row off the field.
    [Fact]
    public void AFieldWhoseMarkersAreSetOffStillHoldsTheRow()
    {
        archive[MapIconPoints.ArchivePath(1, 9, 0)] = MapIconPointsTests.File((5, 5, 4, 2));
        var points = Points();
        _ = points.For(1, 9);
        var index = new ObjectiveFieldIndex(points, [], [new("f_0001_009", 2, FlagGate.Off)]);

        Assert.Equal(["f_0001_009"], index.Fields(2, _ => false));
    }

    [Fact]
    public void LinksParseOneFieldAPlace()
    {
        var links = TravelPlaceLinks.Parse("""{ "places": [ { "field": "f_0001_003", "region": 2, "place": 7 } ] }""");

        Assert.Equal(new TravelPlace(2, 7), links.PlaceOf("f_0001_003"));
        Assert.Null(links.PlaceOf("f_0001_004"));
    }

    [Theory]
    [InlineData("""{ "places": [ { "field": "f_0001_003", "region": 5, "place": 0 } ] }""",
        "places.json: f_0001_003: region must be a whole number from 0 to 4")]
    [InlineData("""{ "places": [ { "field": "f_0001_003", "region": 0, "place": 50 } ] }""",
        "places.json: f_0001_003: place must be a whole number from 0 to 49")]
    [InlineData("""{ "places": [ { "field": "f_0001_003", "region": 0, "place": 1, "name": "x" } ] }""",
        "places.json: holds name; only field, region, place are allowed there")]
    [InlineData("""{ "places": [ { "field": "f_0001_003", "region": 0, "place": 1 }, { "field": "f_0001_003", "region": 0, "place": 2 } ] }""",
        "places.json: f_0001_003 is listed twice")]
    public void ALinkOutsideTheSchemaIsRefused(string json, string problem) =>
        Assert.Equal(problem, Assert.Throws<FormatException>(() => TravelPlaceLinks.Parse(json)).Message);

    [Fact]
    public void ABrokenLinksFileLoadsEmptyAndSaysWhy()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, TravelPlaceLinks.FileName), "{");
            var problems = new List<string>();

            Assert.Equal(0, TravelPlaceLinks.Load(folder, problems.Add).Count);
            Assert.Equal(["places.json: isn't JSON"], problems);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The maintainer's 2026-12-04c session, game build 548ddc95: row 4 ("Choose a destination") has no marker,
    /// row 5's waypoints are on the fort (<c>f_0150_002</c>), and the fort is travel map region 0's place 1, the
    /// Northern Border Fort (that session's <c>map panel kind=0 index=1</c> record, then the arrival on the fort).</summary>
    [Fact]
    public void RowFourLooksAheadToTheFortsPlace()
    {
        var folder = Path.Combine(RepositoryRoot(), "data", "objectives");
        var problems = new List<string>();
        var data = ObjectiveData.Load(folder, problems.Add);
        var places = new ObjectivePlaces(AtRow(4), () => rows,
            new ObjectiveFieldIndex(Points(), data.Waypoints, data.MarkerGates), TravelPlaceLinks.Load(folder, problems.Add),
            () => "f_0001_001");

        var answer = places.Find();

        Assert.Empty(problems);
        Assert.Equal([new TravelPlace(0, 1)], answer.Places);
        Assert.True(answer.Ahead);
    }

    [Fact]
    public void TheCurrentRowsFieldWinsUnlessThePlayerIsOnIt()
    {
        var links = TravelPlaceLinks.Parse("""
            { "places": [ { "field": "f_0001_002", "region": 0, "place": 3 }, { "field": "f_0001_003", "region": 1, "place": 4 } ] }
            """);
        var index = new ObjectiveFieldIndex(Points(), [new("f_0001_002", 2, 0, 0), new("f_0001_003", 3, 0, 0)], []);
        string? here = null;
        var places = new ObjectivePlaces(AtRow(2), () => rows, index, links, () => here);

        Assert.Equal([new TravelPlace(0, 3)], places.Find().Places);
        Assert.False(places.Find().Ahead);
        here = "f_0001_002";
        Assert.Equal([new TravelPlace(1, 4)], places.Find().Places);
        Assert.True(places.Find().Ahead);
    }

    // #2240: while a quest is followed, the travel map's objective key heads for its step's fields instead.
    [Fact]
    public void AFollowedQuestsStepFieldsWinOverTheStory()
    {
        var links = TravelPlaceLinks.Parse("""
            { "places": [ { "field": "f_0001_002", "region": 0, "place": 3 }, { "field": "f_0005_001", "region": 1, "place": 9 } ] }
            """);
        var index = new ObjectiveFieldIndex(Points(), [new("f_0001_002", 2, 0, 0)], []);
        IReadOnlyList<string>? followed = ["f_0005_001", "f_0006_001"];
        var places = new ObjectivePlaces(AtRow(2), () => rows, index, links, () => null) { Followed = () => followed };

        Assert.Equal([new TravelPlace(1, 9)], places.Find().Places);
        followed = ["f_0006_001"];
        Assert.Equal(ObjectivePlaces.NoQuestPlaceText, places.Find().Text);
        followed = [];
        Assert.Equal(ObjectivePlaces.NoQuestStepText, places.Find().Text);
        followed = null;
        Assert.Equal([new TravelPlace(0, 3)], places.Find().Places);
    }

    [Fact]
    public void AFollowedQuestsStepInTheAreaTheMapWasOpenedFromIsSaid()
    {
        var links = TravelPlaceLinks.Parse("""{ "places": [ { "field": "f_0005_001", "region": 1, "place": 9 } ] }""");
        var index = new ObjectiveFieldIndex(Points(), [], []);
        var places = new ObjectivePlaces(AtRow(2), () => rows, index, links, () => "f_0005_001")
        {
            Followed = () => ["f_0005_001"],
        };

        Assert.Equal(ObjectivePlaces.QuestHereText, places.Find().Text);
    }

    [Fact]
    public void ACurrentRowsTargetWhoseGateIsShutIsLookedPast()
    {
        var links = TravelPlaceLinks.Parse("""
            { "places": [ { "field": "f_0001_002", "region": 0, "place": 3 }, { "field": "f_0001_003", "region": 1, "place": 4 } ] }
            """);
        // Row 2's waypoint waits for dungeon flag 0x3c0d, which is off.
        var index = new ObjectiveFieldIndex(Points(), [new("f_0001_002", 2, 0, 0, new(0x3c0d, null)), new("f_0001_003", 3, 0, 0)], []);

        var answer = new ObjectivePlaces(AtRow(2), () => rows, index, links, () => null).Find();

        Assert.Equal([new TravelPlace(1, 4)], answer.Places);
        Assert.True(answer.Ahead);
    }

    // #1097: a draft is a field's way out at every row, not where a row's objective is, so the travel map and the
    // look-ahead never head for it.
    [Fact]
    public void ADraftWaypointDoesNotMakeAFieldARowsTarget()
    {
        var index = new ObjectiveFieldIndex(Points(),
            [new("f_0011_004", 2, 0, 0, Draft: true), new("f_0011_004", 3, 0, 0, Draft: true), new("f_0001_003", 3, 0, 0)], []);

        Assert.Empty(index.Fields(2));
        Assert.Equal(["f_0001_003"], index.Fields(3));
    }

    [Fact]
    public void WithoutAMapOrAPlaceItSaysWhy()
    {
        var index = new ObjectiveFieldIndex(Points(), [new("f_0001_002", 2, 0, 0)], []);

        Assert.Equal(ObjectivePlaces.NoPlaceText,
            new ObjectivePlaces(AtRow(2), () => rows, index, TravelPlaceLinks.Empty, () => null).Find().Text);
        Assert.Equal(ObjectivePlaces.NoMapText,
            new ObjectivePlaces(AtRow(5), () => rows, index, TravelPlaceLinks.Empty, () => null).Find().Text);
        Assert.Equal(ObjectiveGuide.NoObjectiveText,
            new ObjectivePlaces(AtRow(2), () => null, index, TravelPlaceLinks.Empty, () => null).Find().Text);
    }

    [Fact]
    public void TheShippedLinksKeepTheSchema() =>
        Assert.True(TravelPlaceLinks.Parse(File.ReadAllText(
            Path.Combine(RepositoryRoot(), "data", "objectives", TravelPlaceLinks.FileName))).Count > 0);

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }
        return folder.FullName;
    }
}
