using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The guidance report's quest check (#2241): whether each quest's giver and target stand where the walk data
/// reaches, and each quest's loop in the report. Made-up fields, travel and quests only.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceQuestsTests
{
    // A town a travel destination lands in, with a giver on its floor, the clerk, and a door into a house.
    private const string Town = """
        {"fields": [{"field": "f_0001_001", "maps": [1], "nav": {"cells": 100},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]}],
          "volumes": [], "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}],
          "doors": [{"name": "HOUSE", "at": [900, 0, 900], "to": {"map": 2, "position": 0, "field": "f_0001_002"}}],
          "objects": [{"kind": "npc", "name": "npc_giver", "at": [100, 0, 100], "area": 0},
            {"kind": "npc", "name": "npc_clerk", "at": [500, 0, 1100], "area": null, "script": "npc_BARRACK"}]}]}
        """;

    // A house in two parts: the floor by the door and a loft nothing joins, where the target person stands.
    private const string House = """
        {"fields": [{"field": "f_0001_002", "maps": [2], "nav": {"cells": 150},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]},
            {"id": 1, "cells": 50, "min": [2000, 500, 0], "max": [2400, 500, 400]}],
          "gaps": [{"from": 0, "to": 1, "crossable": false, "wall": true, "rise": 500}],
          "volumes": [], "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}], "doors": [],
          "objects": [{"kind": "npc", "name": "npc_target", "at": [2100, 500, 100], "area": 1}]}]}
        """;

    // A dungeon floor no exit or travel point leads to: the travel destination lands on another floor.
    private const string Dungeon = """
        {"fields": [{"field": "f_0170_001", "maps": [170], "nav": {"cells": 100},
          "areas": [{"id": 0, "cells": 100, "min": [0, 0, 0], "max": [1000, 0, 1000]}],
          "volumes": [], "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}], "doors": [], "objects": []}]}
        """;

    private const string Travel = """
        {"region": "Grand", "destinations": [{"id": 0, "type": 0, "map": 1, "field": "f_0001_001", "released": true},
          {"id": 4, "type": 22, "map": 171, "field": "f_0170_002", "released": false}]}
        """;

    private static string Person(string field, string name, string at) =>
        $$"""{"map": 1, "field": "{{field}}", "name": "{{name}}", "script": "", "talks": [], "at": [[{{at}}]], "slots": [], "weekdays": "11111", "weather": "1111", "spawns": true}""";

    private static string Quest(int id, string kind, string givers, string follower, string accept, string target, string turnIn) =>
        $$"""
        {"id": {{id}}, "kind": "{{kind}}", "chapter": 3, "giver": {"npc": null, "follower": {{follower}}, "people": [{{givers}}]},
         "target": {{target}}, "starts": {"accept": [{{accept}}]},
         "ends": {"ready": [], "turnIn": [{{turnIn}}], "handsIn": [], "battles": [], "flags": []} }
        """;

    private static string Target(string field, string travel = "", string sites = "", string people = "") =>
        $$"""{"field": "{{field}}", "travel": [{{travel}}], "sites": [{{sites}}], "people": [{{people}}]}""";

    private static string Step(string script) => $$"""{"script": "{{script}}", "function": "f", "call": "c", "copies": 1}""";

    private static readonly string Quests = "{\"quests\": [" + string.Join(", ",
        // Giver on the town's floor; target person on the house's loft.
        Quest(1, "quest", Person("f_0001_001", "npc_giver", "100, 0, 100"), "null", "",
            Target("f_0001_001", people: Person("f_0001_002", "npc_target", "2100, 500, 100")), Step("npc/npc_QUEST_001_001")),
        // A follower gives it; its target is the dungeon floor no exit reaches, by the travel destination.
        Quest(2, "quest", "", "3", "", Target("f_0170_001", travel: """{"region": "grand", "id": 4}"""), ""),
        // A field script starts it; its target's field has no world model file.
        Quest(3, "quest", "", "null", Step("init/fini_0001_001"),
            Target("f_0099_001", sites: """{"field": "f_0099_001", "script": "door/door_0099_001", "function": "door_0001", "call": "Quest_GetStatus", "at": null, "to": null}"""), ""),
        // A bounty: the clerk found by script; its target is the town with no place in it.
        Quest(5, "bounty", "", "null", Step("npc/npc_BARRACK"), Target("f_0001_001"), Step("npc/npc_BARRACK"))) + "]}";

    private static GuidanceInputs Inputs() => new(
        new Dictionary<string, string> { ["f_0001_001"] = Town, ["f_0001_002"] = House, ["f_0170_001"] = Dungeon },
        """{"waypoints": []}""", """{"chapters": []}""", null, null,
        Released: "f_0001_001\nf_0001_002\n", Quests: Quests, Travel: new Dictionary<string, string> { ["grand"] = Travel });

    [Fact]
    public void EachQuestsGiverAndTargetHasAStatusFromTheWalkData()
    {
        var (_, quests) = GuidanceReport.Report(Inputs());

        Assert.Equal(
            ["1 reachable f_0001_001 island f_0001_002 person",
             "2 follower - cut-off f_0170_001 unknown",
             "3 script f_0001_001 no-file f_0099_001 unknown",
             "5 reachable f_0001_001 unplaced f_0001_001 clerk"],
            quests.Select(q => $"{q.Quest} {q.Giver.Status} {q.Giver.Field ?? "-"} {q.Target.Status} {q.Target.Field} {q.TurnIn}"));
        // The dungeon floor counts as a dungeon by its number; its travel row is the file's, not released.
        var two = quests.Single(q => q.Quest == 2);
        Assert.Equal((true, "grand 4", (bool?)false, false), (two.Dungeon, two.Travel, two.TravelReleased, two.Target.Released));
        Assert.False(quests.Single(q => q.Quest == 1).Dungeon);
    }

    [Fact]
    public void TheReportFlagsEachEndTheWalkDataCantReachWithItsReason()
    {
        var lines = GuidanceReport.Build(Inputs()).Where(l => l.Check == GuidanceReport.QuestReach).ToList();

        Assert.Equal(
            ["f_0001_002: quest 1 target: island, person npc_target: at (2100, 100), areas 1 (50 cells) off the main floor; joined by none found",
             "f_0170_001: quest 2 target: cut-off, its destination: no exit leads here from a travel destination's or fast-travel point's field",
             "f_0099_001: quest 3 target: no-file, its scripts' field: no world model file",
             "f_0001_001: bounty 5 target: unplaced, its destination: no position in the files"],
            lines.Select(l => $"{l.Field}: {l.Detail}"));
        Assert.All(lines, l => Assert.Equal(3, l.Chapter));
        Assert.Contains(GuidanceReport.QuestReach, GuidanceReport.Checks);
    }

    [Fact]
    public void AnEndCountsByItsBestPlaceAndEachOtherStatusHasItsReason()
    {
        var town = Town.Replace("\"objects\": [", "\"objects\": [{\"kind\": \"npc\", \"name\": \"npc_ghost\", \"at\": [200, 0, 200], \"area\": 7}, ",
            StringComparison.Ordinal);
        var unplacedPerson = """{"map": 1, "field": "f_0001_001", "name": "npc_away", "script": "", "talks": [], "at": [], "slots": [], "weekdays": "11111", "weather": "1111", "spawns": true}""";
        var quests = "{\"quests\": [" + string.Join(", ",
            // A giver over no ground; a target with an island place and a reachable one; turned in by a field script.
            Quest(6, "quest", Person("f_0001_001", "npc_far", "5000, 0, 5000"), "null", "",
                Target("f_0001_001", people: Person("f_0001_002", "npc_target", "2100, 500, 100") + ", " + Person("f_0001_001", "npc_giver", "100, 0, 100")),
                Step("init/fini_0001_001")),
            // No giver at all; a target person with no position.
            Quest(7, "quest", "", "null", "", Target("f_0001_001", people: unplacedPerson), ""),
            // A target field with no navmesh.
            Quest(8, "quest", "", "null", "", Target("f_0002_001"), ""),
            // A giver the world model puts on an area its file doesn't hold.
            Quest(9, "quest", Person("f_0001_001", "npc_ghost", "200, 0, 200"), "null", "", Target("f_0001_001"), "")) + "]}";
        var inputs = Inputs() with
        {
            Models = new Dictionary<string, string>(Inputs().Models)
            {
                ["f_0001_001"] = town,
                ["f_0002_001"] = """{"fields": [{"field": "f_0002_001", "maps": [5]}]}""",
            },
            Quests = quests,
        };

        var (lines, found) = GuidanceReport.Report(inputs);

        Assert.Equal(
            ["6 off-ground reachable script", "7 none unplaced unknown", "8 none no-ground unknown", "9 off-ground unplaced unknown"],
            found.Select(q => $"{q.Quest} {q.Giver.Status} {q.Target.Status} {q.TurnIn}"));
        Assert.Contains(lines, l => l.Detail == "quest 9 giver: off-ground, person npc_ghost: at (200, 200), on area 7, which the field's file doesn't hold");
        Assert.Contains(lines, l => l.Detail == "quest 8 target: no-ground, its destination: no navmesh");
        Assert.Contains(lines, l => l.Detail == "quest 6 giver: off-ground, person npc_far: at (5000, 5000), over no walkable area");
        // A giver with no field makes no line.
        Assert.DoesNotContain(lines, l => l.Detail.StartsWith("quest 7 giver", StringComparison.Ordinal));
    }

    [Fact]
    public void APlaceFoundFromTheScriptsPlacesTheTargetWithItsEvidence()
    {
        // #2426: no site or person places these targets; their scripts placed one at the town's arrival and a chest on
        // the house's loft, the other at the loft's chest only.
        const string Arrival = """{"field": "f_0001_001", "at": [0, 0, 0], "evidence": "arrival", "from": "arrival 0 of its destination, a fallback"}""";
        const string Chest = """{"field": "f_0001_002", "at": [2100, 500, 100], "evidence": "chest", "from": "init/fini_0001_002 init: chest row 3"}""";
        static string Placed(int id, string places) =>
            Quest(id, "quest", "", "null", "", $$"""{"field": "f_0001_001", "travel": [], "sites": [], "people": [], "places": [{{places}}]}""", "");
        var quests = "{\"quests\": [" + Placed(8, Arrival) + ", " + Placed(9, Chest) + ", " + Placed(10, Arrival + ", " + Chest) + "]}";

        var (lines, found) = GuidanceReport.Report(Inputs() with { Quests = quests });

        // An arrival alone places nothing: it is "arrival-only", not reachable, and makes no line. A real place beside it
        // counts, with its evidence; the loft alone is an island, its line naming the chest.
        Assert.Equal(["8 arrival-only f_0001_001 arrival", "9 island f_0001_002 chest", "10 island f_0001_002 chest"],
            found.Select(q => $"{q.Quest} {q.Target.Status} {q.Target.Field} {q.Target.Evidence}"));
        Assert.Equal(["f_0001_002: quest 9 target: island, chest init/fini_0001_002 init: chest row 3: at (2100, 100), areas 1 (50 cells) off the main floor; joined by none found",
            "f_0001_002: quest 10 target: island, chest init/fini_0001_002 init: chest row 3: at (2100, 100), areas 1 (50 cells) off the main floor; joined by none found"],
            lines.Where(l => l.Check == GuidanceReport.QuestReach).Select(l => $"{l.Field}: {l.Detail}"));
        using var doc = JsonDocument.Parse(GuidanceReportRun.Write(lines, found));
        var row = doc.RootElement.GetProperty("quests")[0];
        Assert.Equal("arrival", row.GetProperty("target").GetProperty("evidence").GetString());
        Assert.False(row.GetProperty("giver").TryGetProperty("evidence", out _));
        // Its own count, apart from the reachable ones.
        Assert.Equal(1, doc.RootElement.GetProperty("questTargets").GetProperty("arrival-only").GetInt32());
        Assert.False(doc.RootElement.GetProperty("questTargets").TryGetProperty("reachable", out _));
        Assert.Equal("{\"island\": 2, \"arrival-only\": 1}", GuidanceReportRun.TargetCounts(found));
    }

    [Fact]
    public void AFastTravelPointsFieldIsAWayIn()
    {
        var inputs = Inputs() with
        {
            Travel = new Dictionary<string, string>
            {
                ["grand"] = Travel,
                ["fast-travel"] = """{"points": [{"id": 0, "map": 170, "field": "f_0170_001"}]}""",
            },
        };

        var two = GuidanceReport.Report(inputs).Quests.Single(q => q.Quest == 2);

        Assert.Equal("unplaced", two.Target.Status);
    }

    [Fact]
    public void AStepOrAnActionSpotJoinsALoft()
    {
        var house = House.Replace("\"wall\": true", "\"wall\": false", StringComparison.Ordinal);
        var inputs = Inputs() with { Models = new Dictionary<string, string>(Inputs().Models) { ["f_0001_002"] = house } };

        var one = GuidanceReport.Report(inputs).Quests.Single(q => q.Quest == 1);

        Assert.Equal("joined", one.Target.Status);
        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.QuestReach && l.Detail.StartsWith("quest 1 ", StringComparison.Ordinal));
    }

    [Fact]
    public void AGiverBehindACounterIsReachedAtTheVolumeThatTalksToTheirNpcId()
    {
        // #2428: the giver stands on the loft; a volume on the floor below talks to their NpcID, as the arena's counter.
        var house = House.Replace("\"volumes\": []", "\"volumes\": [{\"name\": \"collision_001\", \"at\": [500, 0, 500], \"area\": 0}]",
            StringComparison.Ordinal);
        string Quests(string talks) => "{\"quests\": [" +
            Quest(10, "quest", Person("f_0001_002", "npc_target", "2100, 500, 100"), "null", "", Target("f_0001_001"), "")
                .Replace("\"npc\": null", "\"npc\": 77", StringComparison.Ordinal) + "], \"talks\": [" + talks + "]}";
        var inputs = Inputs() with { Models = new Dictionary<string, string>(Inputs().Models) { ["f_0001_002"] = house } };
        string Giver(string talks) => GuidanceReport.Report(inputs with { Quests = Quests(talks) }).Quests.Single().Giver.Status;

        Assert.Equal("reachable", Giver("""{"field": "f_0001_002", "volume": "collision_001", "npc": 77}"""));
        // Another person's volume, or this one's on another field, isn't theirs.
        Assert.Equal("island", Giver("""{"field": "f_0001_002", "volume": "collision_001", "npc": 78}"""));
        Assert.Equal("island", Giver("""{"field": "f_0001_001", "volume": "collision_001", "npc": 77}"""));
    }

    [Fact]
    public void APersonsRideOntoAnArrivalJoinsItsGroup()
    {
        // #2428: a ferry's ride lands on an arrival on the loft, as map 10's club.
        var house = House.Replace("\"arrivals\": [{\"index\": 0, \"at\": [0, 0, 0], \"area\": 0}]",
            "\"arrivals\": [{\"index\": 0, \"at\": [0, 0, 0], \"area\": 0}, {\"index\": 1, \"at\": [2200, 500, 200], \"area\": 1}]",
            StringComparison.Ordinal);
        var models = new Dictionary<string, string>(Inputs().Models) { ["f_0001_002"] = house };
        string Ride(int position) => Inputs().Quests![..^1] +
            $$""", "landings": [{"field": "f_0001_002", "position": {{position}}, "script": "npc/npc_ferry", "function": "jump_loft"}]}""";

        var one = GuidanceReport.Report(Inputs() with { Models = models, Quests = Ride(1) }).Quests.Single(q => q.Quest == 1);
        var elsewhere = GuidanceReport.Report(Inputs() with { Models = models, Quests = Ride(0) }).Quests.Single(q => q.Quest == 1);

        Assert.Equal("joined", one.Target.Status);
        Assert.EndsWith("joined by ride npc/npc_ferry jump_loft (arrival 1)", one.Target.Detail, StringComparison.Ordinal);
        Assert.Equal("island", elsewhere.Target.Status);
    }

    [Fact]
    public void ALiftLeadsToTheFieldsOfTheMapsItLoads()
    {
        // #2428: map 169 is reached by its lift from the floors before it, by no exit.
        const string Lift = """
            {"fields": [{"field": "f_0001_001", "maps": [1], "mechanisms": [{"kind": "lift", "name": "gimmick_002",
              "at": [0, 0, 0], "area": 0, "maps": [1, 170]}]}]}
            """;

        Assert.Equal("cut-off", GuidanceReport.Report(Inputs()).Quests.Single(q => q.Quest == 2).Target.Status);
        Assert.Equal("unplaced", GuidanceReport.Report(Inputs() with { Mechanisms = Lift }).Quests.Single(q => q.Quest == 2).Target.Status);
    }

    [Fact]
    public void APlaceAtAnArrivalStandsOnThatArrivalsArea()
    {
        // #2428: a place on quest 59's arrival point is on the main floor, though a smaller area's box holds its point too.
        var house = House.Replace("\"min\": [2000, 500, 0], \"max\": [2400, 500, 400]", "\"min\": [-100, 0, -100], \"max\": [100, 0, 100]",
            StringComparison.Ordinal);
        var quests = "{\"quests\": [" + Quest(11, "quest", "", "null", "",
            """{"field": "f_0001_002", "travel": [], "sites": [], "people": [], "places": [{"field": "f_0001_002", "at": [0, 0, 0], "evidence": "chest", "from": "init chest row 1"}]}""",
            "") + "]}";

        var found = GuidanceReport.Report(Inputs() with
        {
            Models = new Dictionary<string, string>(Inputs().Models) { ["f_0001_002"] = house },
            Quests = quests,
        }).Quests.Single();

        Assert.Equal("reachable", found.Target.Status);
    }

    [Fact]
    public void AnArrivalOnAnIslandKeepsItsFlaggedStatus()
    {
        // An arrival that stands off the main floor is still a place to look: only reachable and joined turn arrival-only.
        var quests = "{\"quests\": [" + Quest(12, "quest", "", "null", "",
            """{"field": "f_0001_002", "travel": [], "sites": [], "people": [], "places": [{"field": "f_0001_002", "at": [2100, 500, 100], "evidence": "arrival", "from": "arrival 1"}]}""",
            "") + "]}";

        var found = GuidanceReport.Report(Inputs() with { Quests = quests }).Quests.Single();

        Assert.Equal("island", found.Target.Status);
    }

    [Fact]
    public void TheReportsJsonEndsWithALinePerQuest()
    {
        var (lines, quests) = GuidanceReport.Report(Inputs());

        using var doc = JsonDocument.Parse(GuidanceReportRun.Write(lines, quests));

        var rows = doc.RootElement.GetProperty("quests").EnumerateArray().ToList();
        Assert.Equal([1, 2, 3, 5], rows.Select(r => r.GetProperty("quest").GetInt32()));
        Assert.Equal("island", rows[0].GetProperty("target").GetProperty("status").GetString());
        Assert.True(rows[0].GetProperty("target").GetProperty("released").GetBoolean());
        Assert.Equal("grand 4", rows[1].GetProperty("travel").GetString());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("giver").GetProperty("field").ValueKind);
        Assert.False(JsonDocument.Parse(GuidanceReportRun.Write(lines)).RootElement.TryGetProperty("quests", out _));
    }
}
