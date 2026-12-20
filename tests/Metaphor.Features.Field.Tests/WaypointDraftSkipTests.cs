namespace Metaphor.Features.Field.Tests;

/// <summary>#2354: loading <c>waypoints.json</c> in the game leaves out a draft the schema refuses, said in the dev log,
/// rather than every waypoint; anything else wrong still leaves out the file, and the strict parse the shipped-file
/// tests use still refuses the draft. Made-up fields and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class WaypointDraftSkipTests
{
    // The schema refuses 0x2e06 as a gate: it is in neither of its flag lists (the draft #2352 left out).
    private const string BadDraft =
        """{ "field": "f_0001_003", "row": 7, "x": 5, "z": 6, "after": "0x2e06", "draft": true }""";

    private static readonly string FileWithABadDraft = $$"""
        { "waypoints": [
          { "field": "f_0001_001", "row": 7, "x": 1, "z": 2 },
          {{BadDraft}},
          { "field": "f_0001_002", "row": 7, "x": 3, "z": 4, "draft": true } ],
          "markers": [ { "field": "f_0001_001", "row": 7, "after": "0x3c0c" } ] }
        """;

    [Fact]
    public void LoadLeavesOutABadDraftAndKeepsTheRest()
    {
        var (data, problems) = Load(FileWithABadDraft);

        Assert.Equal(["f_0001_001", "f_0001_002"], data.Waypoints.Select(waypoint => waypoint.Field));
        Assert.Single(data.MarkerGates);
        var problem = Assert.Single(problems);
        Assert.StartsWith("waypoints.json: f_0001_003: after must be a dungeon mission flag", problem);
        Assert.EndsWith("; draft left out", problem);
    }

    [Fact]
    public void LoadLeavesOutADraftWithAKeyTheSchemaDoesNotKnow()
    {
        var (data, problems) = Load("""
            { "waypoints": [
              { "field": "f_0001_001", "row": 7, "x": 1, "z": 2, "draft": true, "height": 3 },
              { "field": "f_0001_002", "row": 7, "x": 3, "z": 4, "draft": true } ] }
            """);

        Assert.Equal(["f_0001_002"], data.Waypoints.Select(waypoint => waypoint.Field));
        var problem = Assert.Single(problems);
        Assert.StartsWith("waypoints.json: holds height", problem);
        Assert.EndsWith("; draft left out", problem);
    }

    // Structural errors, and a refused row that isn't a draft, still leave out the whole file.
    [Theory]
    [InlineData("{", "waypoints.json: isn't JSON")]
    [InlineData("""{ "waypoints": {} }""", "waypoints.json: ")]
    [InlineData("""{ "waypoints": [], "extra": [] }""", "waypoints.json: ")]
    [InlineData("""{ "waypoints": [ 1 ] }""", "waypoints.json: ")]
    [InlineData("""{ "waypoints": [], "markers": [ { "field": "f_0001_001", "row": 7 } ] }""",
        "waypoints.json: f_0001_001: a marker gate needs after, before or off")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 7, "x": 1, "z": 2, "after": "0x2e06" } ] }""",
        "waypoints.json: f_0001_001: after must be a dungeon mission flag")]
    [InlineData("""{ "waypoints": [ { "field": "f_0001_001", "row": 7, "x": 1, "z": 2, "draft": "yes" } ] }""",
        "waypoints.json: f_0001_001: draft must be true or false")]
    public void LoadStillLeavesOutTheFileForAnythingElse(string json, string said)
    {
        var (data, problems) = Load(json);

        Assert.Empty(data.Waypoints);
        Assert.Empty(data.MarkerGates);
        Assert.StartsWith(said, Assert.Single(problems));
    }

    // The tests on the shipped file (ObjectiveDataTests.TheRepositorysFilesKeepTheSchema) parse strictly, so a bad
    // draft committed to data/objectives/waypoints.json still fails CI.
    [Fact]
    public void TheStrictParseStillRefusesABadDraft()
    {
        var refused = Assert.Throws<FormatException>(() => ObjectiveData.ParseWaypoints(FileWithABadDraft));

        Assert.StartsWith("waypoints.json: f_0001_003: after must be a dungeon mission flag", refused.Message);
        Assert.Throws<FormatException>(() => ObjectiveData.ParseMarkerGates(FileWithABadDraft));
    }

    private static (ObjectiveData Data, List<string> Problems) Load(string json)
    {
        var folder = Directory.CreateTempSubdirectory("waypoints ").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, ObjectiveData.WaypointsFile), json);
            var problems = new List<string>();
            return (ObjectiveData.Load(folder, problems.Add), problems);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
