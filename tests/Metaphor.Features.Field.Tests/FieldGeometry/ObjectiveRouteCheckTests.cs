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

    // #1097: a draft says how a field might be left, not that the story leads through it at that row.
    [Fact]
    public void ADraftWaypointDoesNotMakeARowLeadThroughItsField()
    {
        var triggers = new StoryTriggers(0x1166, 0x116a, []);
        IReadOnlyList<ObjectiveWaypoint> waypoints = [new("f_0011_004", 1, 0, 0, Draft: true), new("f_0003_001", 1, 0, 0)];

        Assert.Equal(["f_0003_001"], ObjectiveRouteCheck.FieldsFor(Rows, 1, triggers,
            new Dictionary<string, IReadOnlyList<MapIconPoint>>(), waypoints));
    }

    [Fact]
    public void TheReportNamesADraftWaypoint()
    {
        var lines = ObjectiveRouteCheck.RenderByField([
            new(1, 0x1166, "f_0011_004", 23, null, TargetSource.Draft, "(293,74)", 2, 2)]).ReplaceLineEndings("\n").Split('\n');

        Assert.Contains("| 1 | `f_0011_004` (23) | none | draft waypoint | (293,74) | yes (2/2) |", lines);
    }

    // Row 7's shape in story-triggers.json (#1821): f_0151_003's w_2 sets step 0x1171, the mine's triggers wait on 0x1172,
    // f_0151_006's door sets 0x1172, and the rest area's entry waits on row 8's 0x1173.
    private static readonly MainMissionRow[] MineRows = [new(0x1165, "A"), new(0x1170, "B"), new(0x1173, "C")];

    private static StoryTriggers Mine(bool door = true) => new(0x1170, 0x1173, [
        new("collision/f_0151_003:w_2", "f_0151_003", StoryTriggerKind.Collision, "w_2", [], [0x2a02], [0x2a02, 0x1171], 0x1171),
        new("collision/f_0151_004:e_1", "f_0151_004", StoryTriggerKind.Collision, "e_1", [], [0x2a0c], [0x2a0c], 0x1172),
        .. door ? [new StoryTrigger("door/f_0151_006:door_0001", "f_0151_006", StoryTriggerKind.Door, "door_0001", [], [0x2a03],
            [0x2a03, 0x1172], 0x1172)] : Array.Empty<StoryTrigger>(),
        new("init/f_3020_001:init", "f_3020_001", StoryTriggerKind.Entry, "init", [], [0x2920], [0x2920], 0x1173)]);

    [Fact]
    public void AFieldIsCheckedWithTheStepsATriggerSetsBeforeItsOwnTriggersStep()
    {
        Assert.Empty(ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(), "f_0151_003"));
        Assert.Equal([0x1171], ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(), "f_0151_004"));
        Assert.Equal([0x1171], ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(), "f_0151_006"));
        Assert.Equal([0x1171, 0x1172], ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(), "f_3020_001"));
        Assert.Empty(ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(), "f_0151_001"));
    }

    // Chapter 1's field mission rows 0 to 8, as the finding's table lists their flags (row 0 is before the story).
    private static readonly int[] ChapterOneFlags = [0x1165, 0x1166, 0x1168, 0x116a, 0x116c, 0x116e, 0x116f, 0x1170, 0x1173];

    // The route check's row 7 lines (#1821) rest on the shipped table: the mine's fields are checked with 0x1171 on, and
    // with it on the story guess has a trigger on each of them.
    [Fact]
    public void TheShippedTableSetsTheMinesStepBeforeItsTriggers()
    {
        var table = StoryTriggers.Load(Path.Combine(RepoRoot(), "data", "objectives"), _ => { });
        MainMissionRow[] rows = [.. ChapterOneFlags.Select(flag => new MainMissionRow(flag, "r"))];
        var steps = ObjectiveRouteCheck.StepsBefore(rows, 7, table, "f_0151_004");
        var flags = ObjectiveRouteCheck.FlagsAt(rows, 7, steps: steps);

        Assert.Equal([0x1171], steps);
        Assert.Equal(["f_0151_004", "f_0151_006", "f_0151_007", "f_0151_008"],
            table.Next(flag => flags.Contains(flag)).Select(t => t.Field).Distinct().Order());
        Assert.Equal([0x1171, 0x1172], ObjectiveRouteCheck.StepsBefore(rows, 7, table, "f_3020_001"));
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("no repository root");
    }

    [Fact]
    public void AStepNoTriggerSetsStaysOff() =>
        Assert.Equal([0x1171], ObjectiveRouteCheck.StepsBefore(MineRows, 1, Mine(door: false), "f_3020_001"));

    [Fact]
    public void ASetStepKeepsTheRowAndLetsTheNextStepsTriggersLead()
    {
        var flags = ObjectiveRouteCheck.FlagsAt(MineRows, 1, steps: [0x1171]);

        Assert.Equal([0x1170, 0x1171], flags.Order());
        Assert.Equal(1, MainMissionFlags.CurrentIndex(flag => flags.Contains(flag), MineRows));
        Assert.Equal(["f_0151_004", "f_0151_006"], Mine().Next(flag => flags.Contains(flag)).Select(t => t.Field));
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
            new(6, 0x116f, "", -1, null, TargetSource.None, "no field leads through this row", 0, 0),
            new(7, 0x1170, "f_0151_004", 142, null, TargetSource.Story, "(-1,2)", 5, 5, [0x1171])]);

        Assert.Contains("| 1 | `0x1166` | `f_0150_001` (137) | none | story guess | (9409,-19199) | yes (2/2) |", report, StringComparison.Ordinal);
        Assert.Contains("| 5 | `0x116e` | `f_0150_002` (138) | 3 | **none** | \"No objective marker in this area\" | **no** (0/8) |", report, StringComparison.Ordinal);
        Assert.Contains("| marker | (-23245,2496) | some (1/3) |", report, StringComparison.Ordinal);
        Assert.Contains("| 6 | `0x116f` | none | none | **none** | no field leads through this row | no arrival |", report, StringComparison.Ordinal);
        Assert.Contains("| 7 | `0x1170` +`0x1171` | `f_0151_004` (142) | none | story guess |", report, StringComparison.Ordinal);
        Assert.EndsWith("5 lines; 2 with no target, 1 with a target some arrival can't route to.\n",
            report.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    // #1097: a field checked at every row reads as one line per run of rows with the same answer.
    [Fact]
    public void TheFieldReportMergesRowsWithTheSameAnswer()
    {
        var report = ObjectiveRouteCheck.RenderByField([
            new(1, 0x1166, "f_0150_005", 150, null, TargetSource.Exit, "(1,2)", 2, 2),
            new(2, 0x1168, "f_0150_005", 150, null, TargetSource.Exit, "(1,2)", 2, 2),
            new(3, 0x116a, "f_0150_005", 150, null, TargetSource.Exit, "(1,2)", 2, 2),
            new(4, 0x116c, "f_0150_005", 150, null, TargetSource.None, "\"No marker here; explore to continue\"", 2, 0),
            new(5, 0x116e, "f_0150_005", 150, null, TargetSource.Exit, "(1,2)", 2, 2),
            new(7, 0x1170, "f_0150_005", 150, null, TargetSource.Exit, "(1,2)", 2, 2),
            new(1, 0x1166, "f_0150_005", 150, 2, TargetSource.Marker, "(3,4)", 2, 1),
            new(6, 0x116f, "", -1, null, TargetSource.None, "no field leads through this row", 0, 0)]);

        var lines = report.ReplaceLineEndings("\n").Split('\n');
        Assert.Contains("| 1-3 | `f_0150_005` (150) | none | exit fallback | (1,2) | yes (2/2) |", lines);
        Assert.Contains("| 4 | `f_0150_005` (150) | none | **none** | \"No marker here; explore to continue\" | **no** (0/2) |", lines);
        Assert.Contains("| 5 | `f_0150_005` (150) | none | exit fallback | (1,2) | yes (2/2) |", lines);
        // Row 6 wasn't checked: 5 and 7 stay apart though their answers match.
        Assert.Contains("| 7 | `f_0150_005` (150) | none | exit fallback | (1,2) | yes (2/2) |", lines);
        Assert.Contains("| 1 | `f_0150_005` (150) | 2 | marker | (3,4) | some (1/2) |", lines);
        Assert.DoesNotContain(lines, line => line.Contains("no field leads", StringComparison.Ordinal));
        Assert.Contains("5 lines; 1 with no target.", lines);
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

    // #1097: fields named with the route check are the fields it checks, not a usage error. An empty archive beside a
    // made-up exe gets past the usage check, to fail on reading.
    [Fact]
    public void FieldsWithTheRouteCheckAreNotAUsageError()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(folder.FullName, "base.cpk"), []);
            var exe = Path.Combine(folder.FullName, "METAPHOR.exe");
            var error = new StringWriter();

            var code = Run(["base.cpk", "f_0150_005", "--objective-routes", "1-7"]);
            var without = Run(["base.cpk", "--no-waypoints", "f_0150_005"]);

            Assert.NotEqual(2, code);
            Assert.DoesNotContain("usage:", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, without);

            int Run(string[] args)
            {
                try
                {
                    return FieldGeometryCommand.Run(args, name => name == "METAPHOR_GAME_EXE" ? exe : null,
                        TextWriter.Null, args.Contains("--no-waypoints") ? TextWriter.Null : error);
                }
                catch (InvalidDataException)
                {
                    return 1;
                }
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // A bad range, or waypoints without the route check, is refused.
    [Fact]
    public void TheRouteCheckRefusesABadRangeAndWaypointsWithoutIt()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", "--objective-routes", "7-1"], _ => null, TextWriter.Null,
            error));
        Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", "f_0150_002", "--no-waypoints"], _ => null, TextWriter.Null,
            TextWriter.Null));
        Assert.Contains("--objective-routes", error.ToString(), StringComparison.Ordinal);
    }
}
