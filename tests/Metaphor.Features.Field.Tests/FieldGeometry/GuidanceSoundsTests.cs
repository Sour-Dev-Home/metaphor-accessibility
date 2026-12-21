using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The guidance report's <c>no-sound-landmark</c> check (#2260): a released field with no placed looping
/// emitter, no crowd volume and no bed of a kind that names a source has nothing to listen for. Made-up fields, cues and
/// positions.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceSoundsTests
{
    private const string Released = "f_0001_001\nf_0002_001\n";

    private static string Model(string field, int map) =>
        $$"""{"fields": [{"field": "{{field}}", "maps": [{{map}}], "nav": {"cells": 10}, "areas": [], "volumes": [], "arrivals": [], "doors": [], "objects": []}]}""";

    private const string Descriptions = """
        {"chapters": [{"chapter": 1, "maps": [{"map": 1, "field": "f_0001_001", "description": "A."}]},
          {"chapter": 2, "maps": [{"map": 2, "field": "f_0002_001", "description": "B."}]}]}
        """;

    private static string Field(string field, string emitters = "", string crowds = "", string bed = "null") => $$"""
        {"field": "{{field}}", "unplaced": 0, "bed": {{bed}}, "emitters": [{{emitters}}], "crowds": [{{crowds}}]}
        """;

    private static string Emitter(string kind, bool loops, string at = "[1.0, 0.0, 1.0]") =>
        $$"""{"kind": "{{kind}}", "loops": {{(loops ? "true" : "false")}}, "at": {{at}}}""";

    private static string Bed(params string[] kinds) =>
        """{"key": "field", "reverb": "city", "open_air": true, "cues": [""" +
        string.Join(", ", kinds.Select(k => $$"""{"flag": null, "cue": 600, "kind": "{{k}}"}""")) + "]}";

    private const string Crowd = """{"id": 0, "at": [0.0, 0.0, 0.0], "size": [10.0, 10.0, 10.0], "rows": 1, "flags": []}""";

    private static IReadOnlyList<GuidanceLine> Lines(string ambientFields, string released = Released) =>
        [.. GuidanceReport.Build(new GuidanceInputs(
            new Dictionary<string, string>
            {
                ["f_0001_001"] = Model("f_0001_001", 1),
                ["f_0002_001"] = Model("f_0002_001", 2),
                ["f_0009_001"] = Model("f_0009_001", 9),
            },
            """{"waypoints": []}""", Descriptions, null, null,
            Ambient: $$"""{"format": 2, "fields": [{{ambientFields}}]}""", Released: released))
            .Where(l => l.Check == GuidanceReport.NoSoundLandmark)];

    [Fact]
    public void AReleasedFieldWithOnlyAPlainBedIsFlaggedInItsChapter()
    {
        var lines = Lines(Field("f_0001_001", bed: Bed("wind")) + "," + Field("f_0002_001", Emitter("fire", true)));

        var line = Assert.Single(lines);
        Assert.Equal(("f_0001_001", 1), (line.Field, line.Chapter));
        Assert.Equal("no looping emitter, crowd volume or source bed; bed wind", line.Detail);
    }

    [Theory]
    [InlineData("fire")]
    [InlineData("water")]
    [InlineData("machinery")]
    public void ALoopingPlacedEmitterOfAnyKindIsALandmark(string kind) =>
        Assert.DoesNotContain(Lines(Field("f_0001_001", Emitter(kind, true)) + "," + Field("f_0002_001", Emitter("fire", true))),
            l => l.Field == "f_0001_001");

    [Fact]
    public void AOneShotOrAnUnplacedLoopIsNoLandmark()
    {
        var lines = Lines(Field("f_0001_001", Emitter("event", false) + "," + Emitter("fire", true, "null")) + "," +
            Field("f_0002_001", Emitter("fire", true)));

        Assert.Equal("no looping emitter, crowd volume or source bed; no bed", Assert.Single(lines).Detail);
    }

    [Fact]
    public void ACrowdVolumeIsALandmark() =>
        Assert.Empty(Lines(Field("f_0001_001", crowds: Crowd) + "," + Field("f_0002_001", Emitter("fire", true))));

    [Theory]
    [InlineData("crowd")]
    [InlineData("indoor-crowd")]
    [InlineData("bell")]
    [InlineData("waterway")]
    [InlineData("sea")]
    public void ABedNamingASourceIsALandmark(string kind) =>
        Assert.Empty(Lines(Field("f_0001_001", bed: Bed("wind", kind)) + "," + Field("f_0002_001", Emitter("fire", true))));

    [Fact]
    public void AReleasedFieldMissingFromTheAmbientFileIsFlagged()
    {
        var line = Assert.Single(Lines(Field("f_0001_001", Emitter("fire", true))));

        Assert.Equal(("f_0002_001", 2, "not in the ambient file"), (line.Field, line.Chapter, line.Detail));
    }

    [Fact]
    public void AFieldNotReleasedIsNeverFlagged() =>
        Assert.DoesNotContain(Lines(Field("f_0009_001"), released: "f_0009_002\n"), l => l.Field == "f_0009_001");

    [Fact]
    public void WithNoAmbientFileTheCheckSaysNothing()
    {
        var lines = GuidanceReport.Build(new GuidanceInputs(
            new Dictionary<string, string> { ["f_0001_001"] = Model("f_0001_001", 1) },
            """{"waypoints": []}""", Descriptions, null, null, Released: Released));

        Assert.DoesNotContain(lines, l => l.Check == GuidanceReport.NoSoundLandmark);
    }

    [Fact]
    public void TheCheckIsLastOfTheFieldChecksBeforeTheQuestCheck() =>
        Assert.Equal([GuidanceReport.NoSoundLandmark, GuidanceReport.QuestReach], GuidanceReport.Checks.TakeLast(2));
}
