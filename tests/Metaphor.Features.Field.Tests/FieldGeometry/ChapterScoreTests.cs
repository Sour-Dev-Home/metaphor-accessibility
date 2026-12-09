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
            {"map": 1, "field": "f_0001_001", "description": "A yard. Two pickups and one door."},
            {"map": 2, "field": "f_0002_001", "description": "A roof. No doors or pickups."}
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
          "volumes": [], "arrivals": [{"index": 0, "at": [4000, 0, 0]}],
          "doors": [{"name": "door_0001", "at": [0, 0, 0], "to": null}],
          "objects": [{"kind": "gather", "name": "gps_000", "at": [100, 5, 100]}, {"kind": "npc", "name": "npc_000", "at": [9, 9, 9]}]}]}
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
            "differ pickups f_0001_001: described 2, model 1",
            "agree doors f_0002_001: described 0, model 0",
            "agree pickups f_0002_001: described 0, model 0",
        ], Score());

    [Theory]
    [InlineData("Eight pickups and four doors.", "doors=4 pickups=8")]
    [InlineData("Nothing to pick up.", "pickups=0")]
    [InlineData("No exits, doors or pickups here.", "doors=0 pickups=0")]
    [InlineData("One door leads back out; one pickup on the west side.", "doors=1 pickups=1")]
    [InlineData("Two more doors are further north.", "")]
    public void CountsReadTheNumbersADescriptionStates(string text, string expected) =>
        Assert.Equal(expected, string.Join(" ", ChapterScore.Counts(text).Select(c => $"{c.Thing}={c.Count}")));

    [Fact]
    public void AChapterScoreWithoutANumberIsAUsageError()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--chapter-score", "one"], _ => null, TextWriter.Null, error));
        Assert.Contains("--chapter-score <chapter>", error.ToString(), StringComparison.Ordinal);
    }
}
