using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The chapter score (#1869 item 4, docs/findings/world-model-chapter1-score-static.md): waypoints near a
/// model feature, and the pickup and door counts the area descriptions state. Made-up files only.</summary>
[Trait("Category", "Unit")]
public sealed class ChapterScoreTests
{
    private const string Descriptions = """
        {"chapters": [
          {"chapter": 1, "maps": [
            {"map": 1, "field": "f_0001_001", "description": "A yard. Two pickups and one door. One exit."},
            {"map": 2, "field": "f_0002_001", "description": "A roof. No exits, doors or pickups."}
          ]},
          {"chapter": 2, "maps": [{"map": 3, "field": "f_0003_001", "description": "Nine pickups."}]}
        ]}
        """;

    private const string Waypoints = """
        {"waypoints": [
          {"field": "f_0001_001", "row": 1, "x": 10, "z": 10, "build": "548ddc95"},
          {"field": "f_0001_001", "row": 2, "x": 5000, "z": 0, "build": "548ddc95", "draft": true},
          {"field": "f_0009_001", "row": 3, "x": 0, "z": 0, "build": "548ddc95"}
        ]}
        """;

    private const string Yard = """
        {"fields": [{"field": "f_0001_001",
          "volumes": [{"name": "e_1", "at": [9000, 0, 9000], "to": {"map": 2, "position": 0}}, {"name": "r_1", "at": [9000, 0, -9000], "to": null}],
          "arrivals": [{"index": 0, "at": [4000, 0, 0]}],
          "doors": [{"name": "door_0001", "at": [0, 0, 0], "to": null}],
          "objects": [{"kind": "gather", "name": "gps_000", "at": [100, 5, 100]}, {"kind": "npc", "name": "npc_000", "at": [9, 500, 9]}]}]}
        """;

    private const string Roof = """{"fields": [{"field": "f_0002_001", "volumes": [], "arrivals": [], "doors": [], "objects": []}]}""";

    private static IReadOnlyList<string> Score() =>
        [.. ChapterScore.Run(1, Descriptions, Waypoints, name => name switch
        {
            "f_0001_001" => Yard,
            "f_0002_001" => Roof,
            _ => null,
        }).Select(l => l.ToString())];

    [Fact]
    public void AWaypointAgreesWithinReachOfAFeatureAndACountWhenTheModelHasTheSame() =>
        Assert.Equal(
        [
            "agree f9 f_0001_001: (10, 10) nearest npc npc_000 at 1.4",
            "differ draft f_0001_001: (5000, 0) nearest arrival 0 at 1000",
            "differ f9 f_0009_001: no model file",
            "agree doors f_0001_001: described 1, model 1",
            "agree exits f_0001_001: described 1, model 1",
            "differ pickups f_0001_001: described 2, model 1",
            "agree doors f_0002_001: described 0, model 0",
            "agree exits f_0002_001: described 0, model 0",
            "agree pickups f_0002_001: described 0, model 0",
        ], Score());

    [Theory]
    [InlineData("Eight pickups and four doors.", "doors=4 pickups=8")]
    [InlineData("Nothing to pick up.", "pickups=0")]
    [InlineData("No exits, doors or pickups here.", "doors=0 exits=0 pickups=0")]
    [InlineData("Eight crossing points spread over the road.", "exits=8")]
    [InlineData("The only exit is at the east end.", "exits=1")]
    [InlineData("This is not the only exit; the only exits are doors.", "")]
    [InlineData("One exit east and two doors.", "doors=2 exits=1")]
    [InlineData("One door leads back out; one pickup on the west side.", "doors=1 pickups=1")]
    [InlineData("Two more doors are further north.", "")]
    [InlineData("Twenty-two pickups line the walls.", "")]
    public void CountsReadTheNumbersADescriptionStates(string text, string expected) =>
        Assert.Equal(expected, string.Join(" ", ChapterScore.Counts(text).Select(c => $"{c.Thing}={c.Count}")));

    [Theory]
    [InlineData(299, "agree")]
    [InlineData(301, "differ")]
    public void AWaypointAgreesOnlyWithinReach(float x, string verdict)
    {
        var waypoints = $$"""{"waypoints": [{"field": "f_0002_001", "row": 1, "x": {{x}}, "z": 0, "build": "548ddc95"}]}""";
        const string flat = """{"fields": [{"field": "f_0002_001", "doors": [{"name": "d", "at": [0, 0, 0], "to": null}]}]}""";

        var line = Assert.Single(ChapterScore.Run(9, Descriptions, waypoints, _ => flat));

        Assert.StartsWith(verdict + " f9", line.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheRunPrintsEachLineThenTheScores()
    {
        var root = Directory.CreateTempSubdirectory("chapter-score").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields", "maps"));
            Directory.CreateDirectory(Path.Combine(root, "data", "objectives"));
            File.WriteAllText(Path.Combine(root, "data", "fields", "area-descriptions.json"), Descriptions);
            File.WriteAllText(Path.Combine(root, "data", "objectives", "waypoints.json"), Waypoints);
            File.WriteAllText(Path.Combine(root, "data", "fields", "maps", "f_0001_001.json"), Yard);
            File.WriteAllText(Path.Combine(root, "data", "fields", "maps", "f_0002_001.json"), Roof);
            var output = new StringWriter();

            Assert.Equal(0, ChapterScore.RunFiles(["1"], root, output, TextWriter.Null));

            var lines = output.ToString().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
            Assert.Equal(Score(), lines.Take(9));
            Assert.Equal(["score doors: 2 of 2", "score draft: 0 of 1", "score exits: 2 of 2", "score f9: 1 of 2",
                "score pickups: 1 of 2"],
                lines.Skip(9));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AChapterScoreWithoutANumberIsAUsageError()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--chapter-score", "one"], _ => null, TextWriter.Null, error));
        Assert.Contains("--chapter-score <chapter>", error.ToString(), StringComparison.Ordinal);
    }
}
