using Metaphor.TrailMap;

namespace Metaphor.Core.Tests.TrailMap;

/// <summary>The trail map tool's cue-to-area map (#1615): each <c>bgm</c> line's cue, how long each play lasted and
/// where it played. Made-up cues, fields and times.</summary>
[Trait("Category", "Unit")]
public sealed class MusicCuesTests
{
    private static string Line(long ms, string why, string? field, string what = "") =>
        $$"""{"ms":{{ms}},"why":"{{why}}",{{(what.Length > 0 ? $"\"what\":\"{what}\"," : "")}}"map":1,"field":{{(field is null ? "null" : $"\"{field}\"")}},"x":0,"y":0,"z":0}""";

    private static IReadOnlyList<MusicCue> Learn(params string[] lines) => MusicCues.Learn(TrailLine.Parse(lines));

    [Fact]
    public void EachCueGetsItsPlaysAndTheFieldsWhereItPlayed()
    {
        var cues = Learn(
            Line(0, "start", null),
            Line(1000, "bgm", "f_town", "12"),
            Line(11000, "map", "f_field"),
            Line(31000, "bgm", "f_field", "40"),
            Line(36000, "map", "f_town"),
            Line(41000, "bgm", "f_town", "12"),
            Line(46000, "move", "f_town"));

        Assert.Equal(["12", "40"], cues.Select(cue => cue.Cue));
        var town = cues[0];
        Assert.Equal([30000L, 5000L], town.Plays);
        Assert.Equal(35000, town.Total);
        Assert.Equal([new("f_field", 20000L), new("f_town", 15000L)], town.Areas);
        Assert.Equal([new KeyValuePair<string, long>("f_field", 5000), new("f_town", 5000)], cues[1].Areas);
    }

    [Fact]
    public void ARestartEndsThePlayAtTheLastLineBeforeIt()
    {
        var cues = Learn(
            Line(1000, "bgm", "f_town", "12"),
            Line(4000, "move", "f_town"),
            Line(500, "start", null),
            Line(9000, "move", "f_town"));

        var cue = Assert.Single(cues);
        Assert.Equal([3000L], cue.Plays);
        Assert.Equal([new KeyValuePair<string, long>("f_town", 3000)], cue.Areas);
    }

    [Fact]
    public void ATrailWithoutBgmLinesHasNoCues() =>
        Assert.Empty(Learn(Line(0, "start", null), Line(5000, "move", "f_town")));

    [Fact]
    public void TheReportListsEachCueAsARow()
    {
        var report = MusicCues.Write(TrailLine.Parse([
            Line(0, "bgm", "f_town", "12"), Line(65000, "map", "f_field"), Line(70000, "bgm", "f_field", "40"),
            Line(75000, "move", "f_field")]));

        Assert.Contains("| 12 | 1:10 | 1:10 | f_town (1:05), f_field (0:05) |", report, StringComparison.Ordinal);
        Assert.Contains("| 40 | 0:05 | 0:05 | f_field (0:05) |", report, StringComparison.Ordinal);
    }
}
