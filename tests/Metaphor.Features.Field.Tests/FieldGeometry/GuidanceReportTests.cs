using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The guidance report (#1869): likely guidance problems from the world model, one check per class of problem
/// chapter 1 hit. Made-up fields, then the repository's own report kept current.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceReportTests
{
    // A town with a field mission marker far from its exit to the pass, which has no marker and leads to the dungeon.
    private const string Town = """
        {"fields": [{"field": "f_0001_001", "maps": [1], "nav": {"cells": 250000},
          "areas": [{"id": 0, "cells": 240000, "min": [0, 0, 0], "max": [5000, 0, 5000]}],
          "volumes": [{"name": "e_1", "at": [5000, 0, 0], "area": 0, "to": {"map": 2, "position": 0, "field": "f_0002_001"}}],
          "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}],
          "doors": [{"name": "INN", "at": [100, 0, 100], "to": {"map": 9, "position": 0, "field": "f_0009_001"}}],
          "objects": [],
          "markers": [{"kind": 4, "index": 3, "variant": 0, "x": 0, "z": 4000, "ground": false, "areas": [], "levels": 0}]}]}
        """;

    private const string Pass = """
        {"fields": [{"field": "f_0002_001", "maps": [2], "nav": {"cells": 100},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]}],
          "volumes": [{"name": "e_1", "at": [1000, 0, 0], "area": 0, "to": {"map": 3, "position": 0, "field": "f_0153_001"}},
            {"name": "e_2", "at": [0, 0, 0], "area": 0, "to": {"map": 1, "position": 0, "field": "f_0001_001"}}],
          "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}], "doors": [], "objects": []}]}
        """;

    // A dungeon floor in two parts: the upper one, with the exit, joined only by an action spot, and a chest ledge
    // joined by nothing. Its marker is near two levels.
    private const string Dungeon = """
        {"fields": [{"field": "f_0153_001", "maps": [3], "nav": {"cells": 300},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]},
            {"id": 1, "cells": 100, "min": [0, 800, 0], "max": [1000, 800, 1000]},
            {"id": 2, "cells": 100, "min": [2000, 0, 0], "max": [2500, 0, 500]}],
          "gaps": [{"from": 0, "to": 1, "crossable": false, "wall": true, "rise": 800}],
          "crossings": [{"name": "up_1", "kind": 1, "area": 0, "landArea": 1, "at": [10, 0, 10]},
            {"name": "in_1", "kind": 3, "area": null, "landArea": 2, "at": [1500, 0, 100]}],
          "volumes": [{"name": "e_1", "at": [500, 800, 500], "area": 1, "to": {"map": 2, "position": 0, "field": "f_0002_001"}}],
          "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}], "doors": [],
          "objects": [{"kind": "chest", "name": "tbox_000", "at": [2100, 0, 100], "area": 2}],
          "markers": [{"kind": 5, "index": 1, "variant": 0, "x": 500, "z": 500, "ground": true, "areas": [0, 1], "levels": 2}]}]}
        """;

    // An inn with a waypoint far from everything and one outside its ground.
    private const string Inn = """
        {"fields": [{"field": "f_0009_001", "maps": [9], "nav": {"cells": 100},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]}],
          "volumes": [], "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}],
          "doors": [{"name": "OUT", "at": [0, 0, 0], "to": {"map": 1, "position": 0, "field": "f_0001_001"}}], "objects": []}]}
        """;

    private const string Waypoints = """
        {"waypoints": [
          {"field": "f_0009_001", "row": 4, "x": 900, "y": 0, "z": 900, "build": "548ddc95"},
          {"field": "f_0009_001", "row": 5, "x": 100, "y": 3000, "z": 0, "build": "548ddc95"}
        ]}
        """;

    private const string Descriptions = """
        {"chapters": [{"chapter": 1, "maps": [{"map": 1, "field": "f_0001_001", "description": "A town."},
            {"map": 3, "field": "f_0153_001", "description": "A dungeon."}]},
          {"chapter": 2, "maps": [{"map": 2, "field": "f_0002_001", "description": "A pass."}]}]}
        """;

    private static readonly GuidanceInputs Inputs = new(
        new Dictionary<string, string>
        {
            ["f_0001_001"] = Town,
            ["f_0002_001"] = Pass,
            ["f_0153_001"] = Dungeon,
            ["f_0009_001"] = Inn,
            ["f_0153_002"] = """{"fields": [{"field": "f_0153_002", "maps": [4]}]}""",
        },
        Waypoints, Descriptions, null, null);

    // An edges file of the given ledges: (area, band, least drop, one point).
    private static string Edges(params (int Area, string Band, float Drop, float X, float Y, float Z)[] ledges) =>
        """{"nav": {"radius": 100}, "ledges": [""" + string.Join(", ", ledges.Select(l => FormattableString.Invariant(
            $$"""{"area": {{l.Area}}, "band": "{{l.Band}}", "drop": {{l.Drop}}, "points": [[{{l.X}}, {{l.Y}}, {{l.Z}}]]}"""))) +
        "]}";

    [Fact]
    public void AMarkerOrWaypointByADeeperDropIsFlagged()
    {
        var inputs = Inputs with
        {
            Edges = new Dictionary<string, string>
            {
                // 60 from the dungeon marker, in its area 0: flagged. The same in area 2, not the marker's: not.
                ["f_0153_001"] = Edges((0, "high", 800, 560, 0, 500), (2, "open", 0, 520, 0, 500)),
                // By the inn's waypoint (900, 0, 900): a step, one 250 away, one 600 above. None flagged.
                ["f_0009_001"] = Edges((0, "step", 60, 900, 0, 950), (0, "high", 900, 900, 0, 1150), (0, "fall", 200, 900, 600, 900)),
            },
        };

        var line = Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.EdgeNear);

        Assert.Equal(("f_0153_001", "kind 5 #1 at (500, 500): 60 from a ledge, high drop of 800, area 0"), (line.Field, line.Detail));
    }

    [Fact]
    public void ChaptersComeFromTheDescriptionsTheWaypointsAndTheDungeonsFloors() =>
        Assert.Equal(
            ["f_0001_001=1", "f_0002_001=2", "f_0009_001=1", "f_0153_001=1", "f_0153_002=1"],
            GuidanceReport.Chapters(Inputs).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));

    [Fact]
    public void ADungeonFloorJoinsTheChapterOfAnotherFloorWithADungeonMarker()
    {
        var inputs = Inputs with { Descriptions = """{"chapters": [{"chapter": 3, "maps": [{"map": 3, "field": "f_0153_001"}]}]}""" };

        Assert.Equal(3, GuidanceReport.Chapters(inputs)["f_0153_002"]);
    }

    // Chapter 1 is rows 1 to 8, chapter 2 rows 9 to 18; the town is in chapter 1, its dungeon only in chapter 2's rows.
    private static GuidanceInputs ByRow() => Inputs with
    {
        Descriptions = """{"chapters": [{"chapter": 1, "maps": [{"map": 1, "field": "f_0001_001"}]}]}""",
        Waypoints = """
            {"waypoints": [{"field": "f_0153_001", "row": 12, "x": 0, "z": 0}, {"field": "f_0002_001", "row": 20, "x": 0, "z": 0}]}
            """,
        StoryTriggers = """{"triggers": [{"field": "f_0009_001", "step": "0x1175"}, {"field": "f_0001_001", "step": "0x1175"}]}""",
        RowSetters = """
            {"rows": [{"row": 8, "starts": "0x1173", "setters": []},
              {"row": 9, "starts": "0x1174", "setters": [{"field": "f_0153_002"}, {"field": null}]}]}
            """,
        ChapterRows = """{"chapters": [{"chapter": 1, "rows": [1, 8]}, {"chapter": 2, "rows": [9, 18]}]}""",
    };

    [Fact]
    public void ChapterRowsPlaceEachFieldByItsObjectiveRowsTheLowestChapterWinning() =>
        Assert.Equal(
            ["f_0001_001=1", "f_0009_001=2", "f_0153_001=2", "f_0153_002=2"],
            GuidanceReport.Chapters(ByRow()).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));

    // A field mission marker's number is its objective row (docs/findings/objective-map-icon-points-static.md), so a
    // line about it counts in that row's chapter, not the field's: Brilhaven's map 8 is chapter 6's, and its #54 and
    // #55, off the ground past the way north, are rows 54 and 55, chapter 7's (#2232). With no row known, the field's.
    [Theory]
    [InlineData("""{"chapters": [{"chapter": 1, "rows": [1, 2]}, {"chapter": 2, "rows": [3, 5]}]}""", 2)]
    [InlineData("""{"chapters": [{"chapter": 1, "rows": [1, 5]}]}""", 1)]
    [InlineData("""{"chapters": [{"chapter": 2, "rows": [6, 9]}]}""", 1)]
    public void AMarkersLineCountsInItsRowsChapter(string chapterRows, int chapter)
    {
        var line = Assert.Single(GuidanceReport.Build(Inputs with { ChapterRows = chapterRows }),
            l => l.Check == GuidanceReport.MarkerOffGround && l.Field == "f_0001_001");

        Assert.Equal(chapter, line.Chapter);
    }

    // An island whose only reason is such markers counts in their rows' chapter (map 10's steps where row 54's marker
    // stands, #2232); one with anything else on it stays in the field's.
    [Theory]
    [InlineData("[]", 2)]
    [InlineData("""[{"kind": "chest", "name": "tbox_000", "at": [4300, 0, 100], "area": 1}]""", 1)]
    public void AnIslandOfOnlyLaterRowsMarkersCountsInTheirChapter(string objects, int chapter)
    {
        var town = Town.Replace("\"max\": [5000, 0, 5000]}]", "\"max\": [5000, 0, 5000]}, {\"id\": 1, \"cells\": 50, \"min\": [4200, 0, 0], \"max\": [4600, 0, 200]}]", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000, \"ground\": false, \"areas\": []", "\"x\": 4400, \"z\": 100, \"ground\": true, \"areas\": [1]", StringComparison.Ordinal)
            .Replace("\"objects\": []", "\"objects\": " + objects, StringComparison.Ordinal);
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town },
            ChapterRows = """{"chapters": [{"chapter": 1, "rows": [1, 2]}, {"chapter": 2, "rows": [3, 5]}]}""",
        };

        var island = Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Island && l.Field == "f_0001_001");
        Assert.Equal(chapter, island.Chapter);
    }

    // A field mission marker waypoints.json turns off for its row ("off": true) is one the objective key never leads
    // to, so no line is about it: map 1's #52 stands 1,564 units past the church door, where a draft leads instead
    // (#2233). A marker gated only by a flag still leads, and so does another row's.
    [Theory]
    [InlineData("""{"field": "f_0001_001", "row": 3, "off": true}""", 0)]
    [InlineData("""{"field": "f_0001_001", "row": 4, "off": true}""", 1)]
    [InlineData("""{"field": "f_0002_001", "row": 3, "off": true}""", 1)]
    [InlineData("""{"field": "f_0001_001", "row": 3, "before": "0x3c0f"}""", 1)]
    public void AMarkerTurnedOffForItsRowMakesNoLine(string gate, int lines)
    {
        var inputs = Inputs with { Waypoints = WithMarkerGate(gate) };

        Assert.Equal(lines, GuidanceReport.Build(inputs).Count(l => l.Check == GuidanceReport.MarkerOffGround && l.Field == "f_0001_001"));
    }

    // An island whose only marker is turned off for its row has nothing the key leads to (map 10's step under row 54's
    // marker by the inn, #2233).
    [Theory]
    [InlineData("", 1)]
    [InlineData("""{"field": "f_0001_001", "row": 3, "off": true}""", 0)]
    public void AnIslandOfOnlyATurnedOffMarkerMakesNoLine(string gate, int lines)
    {
        var town = Town.Replace("\"max\": [5000, 0, 5000]}]", "\"max\": [5000, 0, 5000]}, {\"id\": 1, \"cells\": 50, \"min\": [4200, 0, 0], \"max\": [4600, 0, 200]}]", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000, \"ground\": false, \"areas\": []", "\"x\": 4400, \"z\": 100, \"ground\": true, \"areas\": [1]", StringComparison.Ordinal);
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town },
            Waypoints = WithMarkerGate(gate),
        };

        Assert.Equal(lines, GuidanceReport.Build(inputs).Count(l => l.Check == GuidanceReport.Island && l.Field == "f_0001_001"));
    }

    // The test waypoints with one marker gate.
    private static string WithMarkerGate(string gate) => Waypoints[..Waypoints.LastIndexOf(']')] + "], \"markers\": [" + gate + "]}";

    // One marker over several unjoined steps is one place to reach, so one island line: map 10's row 44 marker by the
    // third hotel stands over four (areas 14, 37, 92 and 100, #2232). A second marker on the second step still counts.
    [Theory]
    [InlineData("", 1)]
    [InlineData(""", {"kind": 4, "index": 4, "variant": 0, "x": 4900, "z": 150, "ground": true, "areas": [2], "levels": 1}""", 2)]
    public void OneMarkerOverSeveralStepsIsOneIsland(string second, int islands)
    {
        Assert.Equal(islands, IslandsOverTwoSteps(second, "[]"));
    }

    // A step with a chest on it counts for itself, so the marker's other step still makes its line (map 10's club
    // quay, after the pier with the ferry prompt, #2232).
    [Fact]
    public void AStepWithMoreThanTheMarkerHidesNoOtherStep() =>
        Assert.Equal(2, IslandsOverTwoSteps("", """[{"kind": "chest", "name": "tbox_000", "at": [4300, 0, 100], "area": 1}]"""));

    private static int IslandsOverTwoSteps(string second, string objects)
    {
        var town = Town.Replace("\"max\": [5000, 0, 5000]}]", "\"max\": [5000, 0, 5000]}, {\"id\": 1, \"cells\": 50, \"min\": [4200, 0, 0], \"max\": [4600, 0, 200]}, {\"id\": 2, \"cells\": 50, \"min\": [4700, 0, 0], \"max\": [5100, 0, 200]}]", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000, \"ground\": false, \"areas\": [], \"levels\": 0}", "\"x\": 4650, \"z\": 100, \"ground\": true, \"areas\": [1, 2], \"levels\": 1}" + second, StringComparison.Ordinal)
            .Replace("\"objects\": []", "\"objects\": " + objects, StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town } };

        return GuidanceReport.Build(inputs).Count(l => l.Check == GuidanceReport.Island && l.Field == "f_0001_001");
    }

    // A door into a later chapter's field is gone through in that chapter: map 225's lifts and crew quarters door lead
    // to chapter 7's floors, while chapter 6's scene moves the player away first (#2232). A door back to an earlier
    // chapter's field stays in the field's own.
    [Fact]
    public void ADoorIntoALaterChaptersFieldIsCheckedInThatChapter()
    {
        var inputs = Inputs with { ChapterRows = """{"chapters": [{"chapter": 1, "rows": [1, 3]}, {"chapter": 2, "rows": [4, 9]}]}""" };

        var lines = GuidanceReport.Build(inputs).Where(l => l.Check == GuidanceReport.DoorCheck).ToList();

        Assert.Equal(2, Assert.Single(lines, l => l.Field == "f_0001_001" && l.Detail.StartsWith("INN ", StringComparison.Ordinal)).Chapter);
        Assert.Equal(2, Assert.Single(lines, l => l.Field == "f_0009_001").Chapter);
    }

    // A waypoint standing by its field's own door back to the field a door comes from leads the player out through that
    // door, not in: the village inns' drafts on maps 43 and 44 stand at their doors to the village, as chapter 7's at the
    // dead-end cabins' doors (#2234). A door into a field whose every waypoint does so, and that has no marker, is one
    // the objective key never leads through, so it makes no door-check line; a waypoint further in still does, even one
    // 250 from the door, as a shopkeeper in a small room stands.
    [Theory]
    [InlineData(900, 900, 1)]
    [InlineData(250, 0, 1)]
    [InlineData(60, 50, 0)]
    public void ADoorIntoAFieldWhoseWaypointsOnlyLeadBackOutIsNotChecked(int x, int z, int lines)
    {
        var inputs = Inputs with
        {
            Waypoints = FormattableString.Invariant(
                $$"""{"waypoints": [{"field": "f_0009_001", "row": 4, "x": {{x}}, "y": 0, "z": {{z}}, "build": "548ddc95"}]}"""),
        };

        Assert.Equal(lines, GuidanceReport.Build(inputs).Count(l => l.Check == GuidanceReport.DoorCheck && l.Field == "f_0001_001" &&
            l.Detail.StartsWith("INN ", StringComparison.Ordinal)));
    }

    // A shared dungeon-clear function ([common_]D<n>_clear_*) is compiled into every field script read (26 waterway
    // scripts), so the script a setter was found in says nothing of where the player is: tbox_0157_004's copy put map
    // 206's dungeon in chapter 5 (#2231).
    [Theory]
    [InlineData("COMMON/field/source/script/tbox/tbox_0157_004.cnut:common_D6_clear_yugata", false)]
    [InlineData("COMMON/field/source/script/gem/gem_0150_002.cnut:common_D7_clear_yoru#1:+0x11a9", false)]
    [InlineData("COMMON/field/source/script/tbox/tbox_0157_004.cnut:D11_clear_yoru", false)]
    [InlineData("COMMON/field/source/script/collision/f_0153_004.cnut:e_2", true)]
    [InlineData("COMMON/scheduler/script/schedule_01_07.cnut:D6_yoru", true)]
    public void ASetterInASharedClearFunctionPlacesNoField(string id, bool placed)
    {
        var inputs = ByRow() with
        {
            RowSetters = $$"""
                {"rows": [{"row": 8, "starts": "0x1173", "setters": []},
                  {"row": 9, "starts": "0x1174", "setters": [{"id": "{{id}}", "field": "f_0009_001"}]}]}
                """,
            StoryTriggers = null,
        };

        Assert.Equal(placed, GuidanceReport.Chapters(inputs).ContainsKey("f_0009_001"));
    }

    [Fact]
    public void ATownsChainToALaterChaptersDungeonCountsInThatChapter()
    {
        var chain = Assert.Single(GuidanceReport.Build(ByRow()), l => l.Check == GuidanceReport.Chain);

        Assert.Equal(("f_0001_001", 2), (chain.Field, chain.Chapter));
    }

    [Fact]
    public void EachCheckFlagsItsClassOfProblem() =>
        Assert.Equal(
        [
            "marker-off-ground f_0001_001: kind 4 #3 at (0, 4000): no walkable ground within 160",
            "chain f_0001_001: to f_0153_001 over 2 exits (f_0001_001 > f_0002_001 > f_0153_001); no marker by the way on at f_0001_001 (e_1), f_0002_001 (e_1)",
            "door-check f_0001_001: INN to f_0009_001, which has a marker or waypoint: whether it can be shut isn't in the files",
            "no-marker f_0002_001: 2 exits to 2 fields, no marker; 0 story triggers, 0 waypoints",
            "no-marker f_0009_001: 1 exits to 1 fields, no marker; 0 story triggers, 2 waypoints",
            "waypoint-far f_0009_001: row 4 at (900, 900): nearest arrival 0 at 1273; nearest exit OUT to f_0001_001 at 1273",
            "waypoint-off-ground f_0009_001: row 5 at (100, 3000, 0) is outside every walkable area",
            "door-check f_0009_001: OUT to f_0001_001, which has a marker or waypoint: whether it can be shut isn't in the files",
            "flat-marker f_0153_001: kind 5 #1 at (500, 500) near 2 levels, areas 0 1",
            "island f_0153_001: areas 1 (100 cells): 1 exits, 1 markers; joined by action spot up_1 (kind 1, onto it)",
            "island f_0153_001: areas 2 (100 cells): 1 chest; joined by action spot in_1 (kind 3, onto it)",
        ], GuidanceReport.Build(Inputs).Select(l => l.ToString()));

    [Fact]
    public void ADoorWhoseScriptTestsTheCalendarSaysItsConditions()
    {
        // The calendar data's shape (data/calendar/time-gates.json, #2190); a field script's gate is not a door's.
        var inputs = Inputs with
        {
            TimeGates = """
                {"gates": [
                  {"script": "door/door_0001_001", "function": "INN", "at": 20, "tests": ["time == yoru", "0x10 on"], "any": false},
                  {"script": "door/door_0001_001", "function": "INN", "at": 42, "tests": ["weekday == 4", "holiday"], "any": true},
                  {"script": "npc/npc_0001_001_A", "function": "INN", "at": 9, "tests": ["time == hiru"], "any": false}
                ]}
                """,
        };

        var lines = GuidanceReport.Build(inputs).Where(l => l.Check == GuidanceReport.DoorTime).Select(l => l.ToString());

        Assert.Equal(["door-time f_0001_001: INN to f_0009_001: its script tests time == yoru and 0x10 on; weekday == 4 and/or holiday"], lines);
    }

    [Fact]
    public void AStepThatRisesWithoutAWallJoinsAnIsland()
    {
        var stairs = Dungeon.Replace("\"wall\": true, \"rise\": 800", "\"wall\": false, \"rise\": 190", StringComparison.Ordinal)
            .Replace("\"name\": \"up_1\", \"kind\": 1, \"area\": 0, \"landArea\": 1", "\"name\": \"up_1\", \"kind\": 1, \"area\": 0, \"landArea\": 0", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0153_001"] = stairs } };

        Assert.Contains("island f_0153_001: areas 1 (100 cells): 1 exits, 1 markers; joined by 1 steps or stairs, the lowest rising 190",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    [Fact]
    public void AMarkerWhoseFloorIsKnownIsNotFlat()
    {
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string>
            {
                ["f_0153_001"] = Dungeon.Replace("\"levels\": 2}", "\"levels\": 2, \"floor\": 800}", StringComparison.Ordinal),
            }
        };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.FlatMarker);
    }

    // The game's dungeon points stand about 2,000 units past the doorway they lead through, off the walkable ground
    // (maps 156, 157, 165, 167 and 171); a town has exits everywhere, so there it counts for nothing.
    [Fact]
    public void AMarkerOffTheGroundPastADungeonsExitIsNotOffGround()
    {
        var dungeon = Dungeon.Replace("\"x\": 500, \"z\": 500, \"ground\": true", "\"x\": 500, \"z\": 2500, \"ground\": false", StringComparison.Ordinal);
        var town = Town.Replace("\"x\": 0, \"z\": 4000", "\"x\": 5000, \"z\": 2000", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0153_001"] = dungeon, ["f_0001_001"] = town } };

        Assert.Equal(["f_0001_001"], GuidanceReport.Build(inputs).Where(l => l.Check == GuidanceReport.MarkerOffGround).Select(l => l.Field));
    }

    // Map 219's #60 stands 956 units past door10, a door that loads no map but whose lock the mechanisms file reads
    // (#2345), as does map 574's door_0002, which ends the dungeon by the calendar (kind end): past it, as past an exit.
    // Past a door no script of which is read, or too far past, it is still a line.
    [Theory]
    [InlineData("lock", 4900, false)]
    [InlineData("lock", 7000, true)]
    [InlineData("end", 4900, false)]
    [InlineData("end", 7000, true)]
    [InlineData("warp", 4900, true)]
    public void AMarkerOffTheGroundPastADungeonsLockedDoorIsNotOffGround(string kind, int door, bool line)
    {
        var dungeon = Dungeon.Replace("\"x\": 500, \"z\": 500, \"ground\": true", "\"x\": 500, \"z\": 4000, \"ground\": false", StringComparison.Ordinal);
        var mechanisms = $$$"""
            {"fields": [{"field": "f_0153_001", "maps": [3], "mechanisms": [
              {"kind": "{{{kind}}}", "source": "door", "name": "door10", "at": [500, 0, {{{door}}}], "area": null, "script": "door/door_0153_001",
               "function": "door10", "needs": {"flags": ["0x2e06"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []}]}],
             "setters": {}}
            """;
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string>(Inputs.Models) { ["f_0153_001"] = dungeon },
            Mechanisms = mechanisms,
        };

        Assert.Equal(line, GuidanceReport.Build(inputs).Any(l => l.Check == GuidanceReport.MarkerOffGround && l.Field == "f_0153_001"));
    }

    // Map 157: a floor of the dungeon with a field mission marker (kind 4) leads only to other floors of its own dungeon.
    [Fact]
    public void ADungeonFloorWithAFieldMissionMarkerHasNoChainWithinItsDungeon()
    {
        var floor = Town.Replace("f_0001_001", "f_0153_009", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000", "\"x\": 5000, \"z\": 2000", StringComparison.Ordinal)
            .Replace("\"field\": \"f_0002_001\"", "\"field\": \"f_0153_001\"", StringComparison.Ordinal);
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string>(Inputs.Models) { ["f_0153_009"] = floor },
            Waypoints = """{"waypoints": [{"field": "f_0153_009", "row": 1, "x": 0, "y": 0, "z": 0}]}""",
        };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain && l.Field == "f_0153_009");
    }

    [Fact]
    public void AWaypointByAnExitMarksAChainsStep()
    {
        var inputs = Inputs with { Waypoints = """
            {"waypoints": [{"field": "f_0001_001", "row": 16, "x": 4900, "y": 0, "z": 0},
              {"field": "f_0002_001", "row": 16, "x": 1000, "y": 0, "z": 100}]}
            """ };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain);
    }

    // Chapter 4's town (maps 5, 6, 7 and 152, #2230): the game's field mission markers stand 686 to 874 units past the
    // exit they lead through, beyond twice the reach, in line with the way in from where the player arrives.
    [Fact]
    public void ATownMarkerPastItsExitMarksAChainsStep()
    {
        var town = Town.Replace("\"x\": 0, \"z\": 4000", "\"x\": 5800, \"z\": 100", StringComparison.Ordinal);
        var pass = Pass.Replace("\"doors\": []", "\"doors\": [], \"markers\": [{\"kind\": 4, \"index\": 3, \"variant\": 0, \"x\": 1900, \"z\": -100, \"ground\": true, \"areas\": [0], \"levels\": 1}]", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town, ["f_0002_001"] = pass } };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain);
    }

    // The same distance on the near side, between the arrival and the exit, marks nothing: it stands before the way on.
    [Fact]
    public void ATownMarkerShortOfItsExitDoesNotMarkIt()
    {
        var town = Town.Replace("\"x\": 0, \"z\": 4000", "\"x\": 4200, \"z\": 100", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town } };

        var chain = Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain);
        Assert.Contains("f_0001_001 (e_1)", chain.Detail, StringComparison.Ordinal);
    }

    // The runner's corridor: an arrival 105 units inside the exit, a marker 775 units to its side (#2230). Off the
    // line through the exit it marks nothing, though it is farther from the arrival than the exit is.
    [Fact]
    public void ATownMarkerBesideItsExitDoesNotMarkIt()
    {
        var town = Town.Replace("\"arrivals\": [{\"index\": 0, \"at\": [0, 0, 0], \"area\": 0}]", "\"arrivals\": [{\"index\": 0, \"at\": [4900, 0, 0], \"area\": 0}]", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000", "\"x\": 5000, \"z\": 800", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town } };

        var chain = Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain);
        Assert.Contains("f_0001_001 (e_1)", chain.Detail, StringComparison.Ordinal);
    }

    // A town marker off the ground past its exit, in line with the way in (#2230), is one the route check reaches there.
    [Fact]
    public void ATownMarkerOffTheGroundPastItsExitIsNotOffGround()
    {
        var past = Town.Replace("\"x\": 0, \"z\": 4000", "\"x\": 5900, \"z\": 0", StringComparison.Ordinal);
        var away = Town.Replace("\"x\": 0, \"z\": 4000", "\"x\": 5000, \"z\": 1900", StringComparison.Ordinal);

        Assert.DoesNotContain(GuidanceReport.Build(Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = past } }),
            l => l.Check == GuidanceReport.MarkerOffGround);
        Assert.Contains(GuidanceReport.Build(Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = away } }),
            l => l.Check == GuidanceReport.MarkerOffGround);
    }

    // Map 7's #34 stands 847 units past the exit back to the square, over a 67-cell step of its own (#2230): it marks
    // the exit, so the step past it is no island worth reaching; the same marker short of the exit still counts.
    [Theory]
    [InlineData(5800, false)]
    [InlineData(4300, true)]
    public void ATownMarkerPastItsExitMakesNoIslandOfTheGroundPastIt(int x, bool island)
    {
        var town = Town.Replace("\"max\": [5000, 0, 5000]}]", "\"max\": [5000, 0, 5000]}, {\"id\": 1, \"cells\": 50, \"min\": [4200, 0, 0], \"max\": [6000, 0, 200]}]", StringComparison.Ordinal)
            .Replace("\"x\": 0, \"z\": 4000, \"ground\": false, \"areas\": []", FormattableString.Invariant($"\"x\": {x}, \"z\": 100, \"ground\": true, \"areas\": [1]"), StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town } };

        Assert.Equal(island, GuidanceReport.Build(inputs).Any(l => l.Check == GuidanceReport.Island && l.Field == "f_0001_001"));
    }

    // The town's short way is to a floor by an event's exit with nothing marked; its marked way is to another floor of
    // the same dungeon (#2110: towns 1 to 3 lead to map 157, not map 156's entry by the row 11 event).
    [Fact]
    public void AWayMarkedAtEveryStepToAnyFloorOfTheDungeonIsNoChain()
    {
        var town = Town.Replace("\"doors\": [", "\"doors\": [{\"name\": \"IN\", \"at\": [0, 0, 3900], \"to\": {\"map\": 4, \"position\": 0, \"field\": \"f_0153_002\"}}, ", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = town } };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Chain);
    }

    // Map 156: the side room is bigger than the corridor the player arrives on, which holds the way on.
    [Fact]
    public void TheMainFloorIsTheBiggestGroupAnArrivalStandsOn()
    {
        var dungeon = Dungeon.Replace("{\"id\": 1, \"cells\": 100,", "{\"id\": 1, \"cells\": 500,", StringComparison.Ordinal)
            .Replace("\"arrivals\": [{\"index\": 0, \"at\": [0, 0, 0], \"area\": 0}]",
                "\"arrivals\": [{\"index\": 0, \"at\": [0, 0, 0], \"area\": 0}, {\"index\": 1, \"at\": [10, 0, 0], \"area\": 0}]", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0153_001"] = dungeon } };

        Assert.Contains("island f_0153_001: areas 1 (500 cells): 1 exits, 1 markers; joined by action spot up_1 (kind 1, onto it)",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // #2229: map 114's corridor and engine room are joined by no walkable ground, but walk-ins move the player between
    // them (FldPlayerSetPos): each such volume names the join, from or onto the island.
    [Fact]
    public void AVolumeThatMovesThePlayerWithinTheMapJoinsAnIsland()
    {
        const string runner = """
            {"fields": [{"field": "f_0030_001", "maps": [114], "nav": {"cells": 200},
             "areas": [{"id": 0, "cells": 150, "min": [0, 0, 0], "max": [10, 0, 10]},
                       {"id": 1, "cells": 50, "min": [0, 0, 100], "max": [10, 0, 110]}],
             "gaps": [],
             "volumes": [
               {"name": "collision_011", "at": [1, 0, 1], "area": 0, "to": null, "moves": 6},
               {"name": "collision_012", "at": [1, 0, 101], "area": 1, "to": null, "moves": 4},
               {"name": "collision_035", "at": [2, 0, 102], "area": 1, "to": {"map": 114, "position": 8, "field": "f_0030_001"}}],
             "arrivals": [{"index": 4, "at": [0, 0, 0], "area": 0}, {"index": 6, "at": [0, 0, 100], "area": 1},
                          {"index": 8, "at": [5, 0, 105], "area": 1}],
             "doors": [], "objects": [{"kind": "examine", "name": "Col_Madouki", "at": [3, 0, 103], "area": 1}]}]}
            """;
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0030_001"] = runner } };

        Assert.Contains("island f_0030_001: areas 1 (50 cells, arrivals 6 8): 1 exits, 1 examine; joined by " +
            "move collision_011 (to arrival 6, onto it), move collision_012 (to arrival 4, from it)",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // #2345: map 215's decks are joined by no walkable ground, but by ladders whose foot is on the lower deck and top on
    // the upper; one with no top end, or whose row is off, joins nothing, and the flag that shuts one is named.
    [Fact]
    public void ALadderWithAnEndOnEachSideJoinsAnIsland()
    {
        const string decks = """
            {"fields": [{"field": "f_0030_001", "maps": [114], "nav": {"cells": 200},
             "areas": [{"id": 0, "cells": 150, "min": [0, 0, 0], "max": [10, 0, 10]},
                       {"id": 1, "cells": 50, "min": [0, 400, 100], "max": [10, 400, 110]}],
             "gaps": [],
             "ladders": [{"id": 10, "area": 0, "topArea": 1, "until": "0x2e04"}, {"id": 11, "area": 0, "topArea": null},
                         {"id": 12, "area": 0, "topArea": 1, "on": false}],
             "volumes": [{"name": "collision_035", "at": [2, 400, 102], "area": 1, "to": {"map": 114, "position": 8, "field": "f_0030_001"}}],
             "arrivals": [{"index": 4, "at": [0, 0, 0], "area": 0}],
             "doors": [], "objects": []}]}
            """;
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0030_001"] = decks } };

        Assert.Contains("island f_0030_001: areas 1 (50 cells): 1 exits; joined by ladder 10 (top on it, shut by 0x2e04)",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // A move into a part no move leaves (a death plane, a push-back stop, a one-off scene), or to an arrival the map
    // lacks, joins nothing: the island stays unjoined.
    [Theory]
    [InlineData("\"moves\": 6}, {\"name\": \"collision_012\", \"at\": [1, 0, 101], \"area\": 1, \"to\": null, \"moves\": 99}")]
    [InlineData("\"moves\": 6}, {\"name\": \"collision_012\", \"at\": [2, 0, 2], \"area\": 0, \"to\": null, \"moves\": 4}")]
    [InlineData("\"moves\": 4}, {\"name\": \"collision_012\", \"at\": [1, 0, 101], \"area\": 1, \"to\": null, \"moves\": 4}")]
    public void AMoveWithNoneBackJoinsNothing(string volumes)
    {
        const string runner = """
            {"fields": [{"field": "f_0030_001", "maps": [114], "nav": {"cells": 200},
             "areas": [{"id": 0, "cells": 150, "min": [0, 0, 0], "max": [10, 0, 10]},
                       {"id": 1, "cells": 50, "min": [0, 0, 100], "max": [10, 0, 110]}],
             "gaps": [],
             "volumes": [
               {"name": "collision_011", "at": [1, 0, 1], "area": 0, "to": null, MOVES,
               {"name": "collision_035", "at": [2, 0, 102], "area": 1, "to": {"map": 114, "position": 8, "field": "f_0030_001"}}],
             "arrivals": [{"index": 4, "at": [0, 0, 0], "area": 0}, {"index": 6, "at": [0, 0, 100], "area": 1},
                          {"index": 8, "at": [5, 0, 105], "area": 1}],
             "doors": [], "objects": [{"kind": "examine", "name": "Col_Madouki", "at": [3, 0, 103], "area": 1}]}]}
            """;
        var inputs = Inputs with
        {
            Models = new Dictionary<string, string> { ["f_0030_001"] = runner.Replace("MOVES", volumes, StringComparison.Ordinal) },
        };

        Assert.Contains("island f_0030_001: areas 1 (50 cells, arrivals 6 8): 1 exits, 1 examine; joined by none found",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // A marker whose floor is known counts only on the areas of that floor: here area 0's, not the island's above.
    [Fact]
    public void AMarkerOnItsKnownFloorCountsOnlyOnThatFloorsAreas() =>
        Assert.Contains("island f_0153_001: areas 1 (100 cells): 1 exits; joined by action spot up_1 (kind 1, onto it)",
            GuidanceReport.Build(Inputs with
            {
                Models = new Dictionary<string, string>
                {
                    ["f_0153_001"] = Dungeon.Replace("\"levels\": 2}", "\"levels\": 2, \"floor\": -100, \"floorTop\": 700}", StringComparison.Ordinal),
                },
            }).Select(l => l.ToString()));

    // #2035: the route search closes up to every cell a navmesh file holds; a map is large only past that.
    [Fact]
    public void AMapIsLargeOnlyPastTheRouteSearchsBound()
    {
        var big = Town.Replace("\"cells\": 250000}", $"\"cells\": {PathFinder.DefaultMaxVisited + 1}}}", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string>(Inputs.Models) { ["f_0001_001"] = big } };

        Assert.DoesNotContain(GuidanceReport.Build(Inputs), l => l.Check == GuidanceReport.Large);
        Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.Large);
    }

    // Map 168, chapter 2's largest at 730,292 cells, and every other map is under the bound.
    [Fact]
    public void EveryWorldModelMapFitsTheRouteSearchsBound()
    {
        var maps = Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "fields", "maps");
        var largest = Directory.GetFiles(maps, "f_*.json").Select(p => GuidanceFieldCells(File.ReadAllText(p))).Max();

        Assert.InRange(largest, 730_292, PathFinder.DefaultMaxVisited);
    }

    private static int GuidanceFieldCells(string json)
    {
        using var d = System.Text.Json.JsonDocument.Parse(json);
        return d.RootElement.GetProperty("fields")[0].TryGetProperty("nav", out var nav) ? nav.GetProperty("cells").GetInt32() : 0;
    }

    // Map 169: markers #21 and #22 are on the upper floor (#2048), though the ground floor lies within reach below.
    [Fact]
    public void AMarkerWithItsFloorKnownIsOnTheAreasOfThatFloor()
    {
        var upper = Dungeon.Replace("\"levels\": 2}", "\"levels\": 2, \"floor\": 700, \"floorTop\": null}", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0153_001"] = upper } };

        Assert.Contains("island f_0153_001: areas 1 (100 cells): 1 exits, 1 markers; joined by action spot up_1 (kind 1, onto it)",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // Map 169: the stair to the upper floor ends at a hole a route walks over (#2082).
    [Fact]
    public void ANarrowHoleJoinsAnIsland()
    {
        var holed = Dungeon.Replace("\"wall\": true, \"rise\": 800}", "\"wall\": false, \"rise\": 0, \"hole\": {\"from\": [0, 0, 0], \"to\": [0, 0, 50]}}", StringComparison.Ordinal);
        var inputs = Inputs with { Models = new Dictionary<string, string> { ["f_0153_001"] = holed } };

        Assert.Contains("island f_0153_001: areas 1 (100 cells): 1 exits, 1 markers; joined by action spot up_1 (kind 1, onto it), 1 narrow holes",
            GuidanceReport.Build(inputs).Select(l => l.ToString()));
    }

    // The dungeon mechanisms (#2192): a dash jump landing beside the chest ledge (map 158's in_1), a lift on the
    // upper floor, and a lock in the inn door's script with its flag's setter.
    private const string Mechanisms = """
        {"fields": [
          {"field": "f_0153_001", "maps": [3], "mechanisms": [
            {"kind": "lift", "source": ".gmk", "name": "gimmick_002", "at": [100, 800, 100], "area": 1, "script": "gimmick/gimmick_0153_001",
             "function": "gimmick_002", "needs": {"flags": [], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": [3, 4]},
            {"kind": "dash-jump", "source": ".act", "name": "in_9", "at": [1500, 0, 100], "area": 0, "land": [1852, 0, 100], "landArea": null, "flag": null},
            {"kind": "dash-jump", "source": ".act", "name": "in_far", "at": [1500, 0, 100], "area": 0, "land": [1700, 0, 100], "landArea": null, "flag": null},
            {"kind": "dash-jump", "source": ".act", "name": "in_own", "at": [1500, 0, 100], "area": 0, "land": [1900, 0, 100], "landArea": 7, "flag": null},
            {"kind": "drop", "source": ".act", "name": "down_high", "at": [1500, 0, 100], "area": 0, "land": [1900, 400, 100], "landArea": null, "flag": null}]},
          {"field": "f_0001_001", "maps": [1], "mechanisms": [
            {"kind": "lock", "source": "door", "name": "INN", "at": [100, 0, 100], "area": null, "script": "door/door_0001_001",
             "function": "INN", "needs": {"flags": ["0x2b30", "0x2b31"], "items": [20494], "quests": [3], "side": true}, "sets": [], "targets": [], "maps": []}]}],
         "setters": {"0x2b30": ["npc/npc_D04_10_01 talk01"], "0x2b31": []}}
        """;

    [Fact]
    public void AnActionSpotLandingBesideAnIslandAndALiftOnItJoinIt()
    {
        var lines = GuidanceReport.Build(Inputs with { Mechanisms = Mechanisms }).Select(l => l.ToString()).ToList();

        // in_9 lands 148 from area 2 and joins it; in_far (300) and down_high (400 above) don't.
        Assert.Contains("island f_0153_001: areas 2 (100 cells): 1 chest; joined by action spot in_1 (kind 3, onto it), " +
            "action spot in_9 (dash-jump, lands 148 from it), action spot in_own (dash-jump, lands on area 7, 100 from it)", lines);
        Assert.Contains("island f_0153_001: areas 1 (100 cells): 1 exits, 1 markers; joined by action spot up_1 (kind 1, onto it), " +
            "lift gimmick_002 to maps 3 4", lines);
    }

    // The run reads the committed mechanisms file into the report's inputs.
    [Fact]
    public void TheInputsReadTheMechanismsFile()
    {
        var root = Directory.CreateTempSubdirectory("guidance-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, WorldModel.Folder));
            File.WriteAllText(Path.Combine(root, DungeonMechanismsRun.DataPath), Mechanisms);

            Assert.Equal(Mechanisms, GuidanceReportRun.Inputs(root).Mechanisms);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ADoorCheckSaysWhatTheDoorsLockWaitsForAndWhoSetsItsFlags()
    {
        var lines = GuidanceReport.Build(Inputs with { Mechanisms = Mechanisms }).Select(l => l.ToString()).ToList();

        Assert.Contains("door-check f_0001_001: INN to f_0009_001, which has a marker or waypoint: whether it can be shut isn't " +
            "in the files; its script locks it: tests 0x2b30 (set by npc/npc_D04_10_01 talk01), 0x2b31 (no script sets it), " +
            "item 20494, quests 3, asks which side the player is on", lines);
        // A door with no lock in the mechanisms keeps its line as it was.
        Assert.Contains("door-check f_0009_001: OUT to f_0001_001, which has a marker or waypoint: whether it can be shut isn't in the files",
            lines);
    }

    // What opens a lock or runs a lift, where the mechanisms file read it (#2186).
    [Fact]
    public void ALockAndALiftSayWhatOpensThem()
    {
        var mechanisms = Mechanisms.Replace("\"maps\": [3, 4]}", "\"maps\": [3, 4], \"opensWith\": [[\"0x2b3c\"]]}", StringComparison.Ordinal)
            .Replace("\"maps\": []}]}]", "\"maps\": [], \"opensWith\": [[\"0x2b30\"], [\"item 0x500e\", \"quest 3\"]]}]}]", StringComparison.Ordinal);
        var lines = GuidanceReport.Build(Inputs with { Mechanisms = mechanisms }).Select(l => l.ToString()).ToList();

        Assert.Contains(lines, l => l.StartsWith("door-check f_0001_001: INN", StringComparison.Ordinal) &&
            l.EndsWith("asks which side the player is on; it opens with 0x2b30, or with item 0x500e and quest 3", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.EndsWith("lift gimmick_002 to maps 3 4 (it runs with 0x2b3c)", StringComparison.Ordinal));

    }

    [Fact]
    public void TheFileHoldsTheTotalsEachChaptersCountsAndALinePerFlag()
    {
        var json = GuidanceReportRun.Write(GuidanceReport.Build(Inputs));

        Assert.Contains("\"totals\": {\"no-marker\": 2, \"flat-marker\": 1, \"marker-off-ground\": 1, \"waypoint-far\": 1, " +
            "\"waypoint-off-ground\": 1, \"island\": 2, \"chain\": 1, \"door-check\": 2, \"door-time\": 0, \"large\": 0, \"edge-near\": 0, \"enemy-sight\": 0, \"walkable-no-file\": 0, \"no-sound-landmark\": 0, \"quest-reach\": 0}", json, StringComparison.Ordinal);
        Assert.Contains("{\"chapter\": 2, \"counts\": {\"no-marker\": 1, ", json, StringComparison.Ordinal);
        Assert.Contains("{\"field\": \"f_0153_001\", \"maps\": [3], \"chapter\": 1, \"check\": \"flat-marker\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ARunWithAnUnknownOptionIsAUsageError() =>
        Assert.Equal(2, GuidanceReportRun.Run(["--all"], ".", TextWriter.Null, TextWriter.Null));

    // The report is regenerated by the --all pass and by --guidance-report; this keeps the committed file in step with
    // the world model, the waypoints and the descriptions it reads.
    [Fact]
    public void TheCommittedReportIsCurrent()
    {
        var error = new StringWriter();

        var code = GuidanceReportRun.Run(["--check"], ObjectiveDataTests.RepositoryRoot(), TextWriter.Null, error);

        Assert.True(code == 0, error.ToString());
    }
}
