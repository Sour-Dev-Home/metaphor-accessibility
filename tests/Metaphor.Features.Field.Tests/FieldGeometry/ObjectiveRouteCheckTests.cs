using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The objective route check (#652): which flags a row sets, which fields it leads through, which dungeon
/// states a field is checked in, and the report. Made-up rows, triggers and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveRouteCheckTests
{
    // Row 0 is before the story; rows 1 to 3 start at 0x1166, 0x1168 and 0x116a.
    private static readonly MainMissionRow[] Rows = [new(0x1165, "A"), new(0x1166, "B"), new(0x1168, "C"), new(0x116a, "D")];

    private static StoryTrigger Trigger(string field, int step) =>
        new($"collision/{field}:c", field, StoryTriggerKind.Collision, "c", [], [], [step], step);

    [Fact]
    public void ARowSetsEveryFlagUpToItsOwnAndTheDungeonFlagsUpToItsRow()
    {
        var flags = ObjectiveRouteCheck.FlagsAt(Rows, 2, dungeon: 1);

        Assert.Equal([0x1166, 0x1167, 0x1168, 0x3c0c, 0x3c0d], flags.Order());
        Assert.Equal(2, MainMissionFlags.CurrentIndex(flag => flags.Contains(flag), Rows));
        Assert.Equal(1, DungeonMissionFlags.CurrentRow(flag => flags.Contains(flag)));
        Assert.Equal([0x1166], ObjectiveRouteCheck.FlagsAt(Rows, 1));
    }

    [Fact]
    public void ARowLeadsThroughItsNextTriggersFieldsItsMarkersAndItsWaypoints()
    {
        var triggers = new StoryTriggers(0x1166, 0x116a, [
            Trigger("f_0001_001", 0x1166), Trigger("f_0001_002", 0x1167), Trigger("f_0001_003", 0x1168),
            Trigger("f_0001_004", 0x1169)]);
        var markers = new Dictionary<string, IReadOnlyList<MapIconPoint>>
        {
            ["f_0002_001"] = [new(1, 1, MapIconPoints.MissionKind, 1)],
            ["f_0002_002"] = [new(1, 1, MapIconPoints.MissionKind, 2), new(1, 1, DungeonMissionFlags.Kind, 1)],
        };
        IReadOnlyList<ObjectiveWaypoint> waypoints = [new("f_0003_001", 1, 0, 0), new("f_0001_002", 1, 0, 0)];

        Assert.Equal(["f_0001_002", "f_0001_003", "f_0002_001", "f_0003_001"],
            ObjectiveRouteCheck.FieldsFor(Rows, 1, triggers, markers, waypoints));
        Assert.Equal(["f_0001_004", "f_0002_002"], ObjectiveRouteCheck.FieldsFor(Rows, 2, triggers, markers, []));
    }

    [Fact]
    public void OnlyAStoryDungeonsFieldIsCheckedInEachOfItsDungeonRows()
    {
        IReadOnlyList<MapIconPoint> points =
            [new(1, 1, DungeonMissionFlags.Kind, 4), new(1, 1, DungeonMissionFlags.Kind, 2), new(1, 1, 5, 4), new(1, 1, 4, 9)];

        Assert.Equal([null, 2, 4], ObjectiveRouteCheck.DungeonStates(150, points));
        Assert.Equal([null], ObjectiveRouteCheck.DungeonStates(1, points));
    }

    [Fact]
    public void TheReportTabulatesEachLineAndCountsTheGaps()
    {
        var report = ObjectiveRouteCheck.Render([
            new(1, 0x1166, "f_0150_001", 137, null, TargetSource.Story, "(9409,-19199)", 2, 2),
            new(5, 0x116e, "f_0150_002", 138, 3, TargetSource.None, "\"No objective marker in this area\"", 8, 0),
            new(7, 0x1170, "f_0151_003", 141, 6, TargetSource.Marker, "(-23245,2496)", 3, 1),
            new(6, 0x116f, "", -1, null, TargetSource.None, "no field leads through this row", 0, 0)]);

        Assert.Contains("| 1 | `0x1166` | `f_0150_001` (137) | none | story guess | (9409,-19199) | yes (2/2) |", report, StringComparison.Ordinal);
        Assert.Contains("| 5 | `0x116e` | `f_0150_002` (138) | 3 | **none** | \"No objective marker in this area\" | **no** (0/8) |", report, StringComparison.Ordinal);
        Assert.Contains("| marker | (-23245,2496) | some (1/3) |", report, StringComparison.Ordinal);
        Assert.Contains("| 6 | `0x116f` | none | none | **none** | no field leads through this row | no arrival |", report, StringComparison.Ordinal);
        Assert.EndsWith("4 lines; 2 with no target, 1 with a target some arrival can't route to.\n",
            report.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1-7", 1, 7)]
    [InlineData("3-3", 3, 3)]
    public void ARowRangeReads(string text, int first, int last) =>
        Assert.Equal((first, last), FieldGeometryCommand.ParseRows(text));

    [Theory]
    [InlineData("7-1")]
    [InlineData("0-3")]
    [InlineData("1")]
    [InlineData("a-b")]
    [InlineData("-1-3")]
    public void OtherRangesAreRefused(string text) => Assert.Null(FieldGeometryCommand.ParseRows(text));

    [Fact]
    public void FieldsAndTheRouteCheckDontMix()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", "f_0150_002", "--objective-routes", "1-7"],
            _ => null, TextWriter.Null, error));
        Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", "--objective-routes", "7-1"], _ => null, TextWriter.Null,
            TextWriter.Null));
        Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", "f_0150_002", "--no-waypoints"], _ => null, TextWriter.Null,
            TextWriter.Null));
        Assert.Contains("--objective-routes", error.ToString(), StringComparison.Ordinal);
    }
}
