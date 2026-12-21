using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>What joins a quest's people beyond the navmesh (#2428): talk volumes, people's rides into a field, and the
/// side-dungeon boss doors' quests. Made-up scripts and world model entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class QuestReachLinksTests
{
    private const byte Load = 1, LoadInt = 2, Call = 6, PrepCallK = 8, NewObj = 0x21, AppendArray = 0x22;
    private const string Root = "COMMON/field/source/script/";

    private static IReadOnlyList<SquirrelFunction> Read(params SquirrelMapCallsTests.Function[] functions) =>
        SquirrelScript.Read(DungeonMechanismsTests.Script(functions))!;

    // A boss door's function: an array of the given cells (an int, or null for a literal), then the shared call.
    private static SquirrelFunction Door(params int?[] cells)
    {
        var code = new List<SquirrelInstruction> { new(0, Load, 1, 0, 0), new(cells.Length, NewObj, 2, 0, 1) };
        code.AddRange(cells.Select(c => c is { } n ? new SquirrelInstruction(n, AppendArray, 2, 2, 255) : new(1, AppendArray, 2, 1, 255)));
        code.Add(new(10, LoadInt, 3, 0, 0));
        code.Add(new(2, PrepCallK, 5, 0, 6));
        code.Add(new(5, Call, 255, 6, 5));
        return new("door_0002", ["message/field/x.msg", "event", QuestReachLinks.BossDoorCall], code);
    }

    [Fact]
    public void AVolumeThatFindsOnePersonByNpcIdAndTalksIsATalkVolume()
    {
        var functions = Read(
            DungeonMechanismsTests.Fn("Col_talk00", ("FldNpcGetUidByNpcID", [1014L]), ("FldNpcOnTalk", [null])),
            DungeonMechanismsTests.Fn("Col_two", ("FldNpcGetUidByNpcID", [1L]), ("FldNpcGetUidByNpcID", [2L]), ("FldNpcOnTalk", [null])),
            DungeonMechanismsTests.Fn("Col_look", ("FldNpcGetUidByNpcID", [5L])));

        Assert.Equal([("Col_talk00", 1014)], QuestReachLinks.Talks(functions));
    }

    [Fact]
    public void ABossDoorsQuestsAreTheFirstCellOfEachSix()
    {
        Assert.Equal([113, 120], QuestReachLinks.BossQuests(Door(113, null, null, null, 712, null, 120, null, null, null, 713, null)));
        // Not whole quests, a quest cell not an integer, or no call: none.
        Assert.Null(QuestReachLinks.BossQuests(Door(113, null, null)));
        Assert.Null(QuestReachLinks.BossQuests(Door(null, null, null, null, 712, null)));
        Assert.Null(QuestReachLinks.BossQuests(new SquirrelFunction("door_0001", [], [new(0, Load, 1, 0, 0)])));
    }

    [Fact]
    public void TheScriptsGiveTalkVolumesRidesAndBossDoors()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            [Root + "collision/f_0013_010.cnut"] = DungeonMechanismsTests.Script(
                DungeonMechanismsTests.Fn("Col_talk00", ("FldNpcGetUidByNpcID", [1014L]), ("FldNpcOnTalk", [null])),
                DungeonMechanismsTests.Fn("Col_talk01", ("FldNpcGetUidByNpcID", [1021L]), ("FldNpcOnTalk", [null]))),
            // A ferry's ride into the club field, and a helper copied into three people's scripts, which is no one's ride.
            [Root + "npc/npc_ferry.cnut"] = DungeonMechanismsTests.Script(
                DungeonMechanismsTests.Fn("jump_club", ("Func_CallField_MapID", [10L, 4L])),
                DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
            [Root + "npc/npc_b.cnut"] = DungeonMechanismsTests.Script(DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
            [Root + "npc/npc_c.cnut"] = DungeonMechanismsTests.Script(DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
        };
        var world = JsonDocument.Parse("""
            {"field": "f_0013_010", "volumes": [{"name": "collision_001", "function": "Col_talk00"},
              {"name": "collision_003", "function": "Col_talk01"}, {"name": "collision_009", "function": null}]}
            """).RootElement;

        var (talks, landings, doors) = QuestReachLinks.Read(scripts.Keys, p => scripts.GetValueOrDefault(p),
            f => f == "f_0013_010" ? world : null, map => map == 10 ? "f_0003_003" : null,
            new HashSet<int> { 1014 }, new HashSet<string> { "f_0003_003" });

        Assert.Equal([new TalkVolume("f_0013_010", "collision_001", 1014)], talks);
        Assert.Equal([new Landing("f_0003_003", 4, "npc/npc_ferry", "jump_club", 10, "Func_CallField_MapID")], landings);
        Assert.Empty(doors);
        var json = QuestReachLinks.Write(talks, landings, [new BossDoor("f_0186_002", "door_0002", [113])], []);
        using var doc = JsonDocument.Parse("{\"quests\": []" + json + "}");
        Assert.Equal("collision_001", doc.RootElement.GetProperty("talks")[0].GetProperty("volume").GetString());
        Assert.Equal(4, doc.RootElement.GetProperty("landings")[0].GetProperty("position").GetInt32());
        Assert.Equal(10, doc.RootElement.GetProperty("landings")[0].GetProperty("map").GetInt32());
        Assert.Equal("Func_CallField_MapID", doc.RootElement.GetProperty("landings")[0].GetProperty("call").GetString());
        Assert.Equal(113, doc.RootElement.GetProperty("bossDoors")[0].GetProperty("quests")[0].GetInt32());
    }

    // A ride's person on f_0001_001 at (100, 0, 100); talk volumes 4 units and 300 units off, and a walk-in volume (kind 1)
    // on the person.
    private static readonly JsonElement BoardingWorld = JsonDocument.Parse("""
        {"field": "f_0001_001", "volumes": [
          {"name": "collision_001", "kind": 1, "at": [100.0, 0.0, 100.0]},
          {"name": "collision_002", "kind": 2, "at": [400.0, 0.0, 100.0]},
          {"name": "collision_003", "kind": 2, "at": [103.0, 5.0, 97.0], "size": [80.0, 60.0, 50.0], "turn": 0.0},
          {"name": "collision_004", "kind": 2, "at": null}]}
        """).RootElement;

    private static readonly Landing Ride = new("f_0001_002", 3, "npc/npc_boat", "go_there", 12);

    private static string Person(string script) => $$"""
        {"people": [{"field": "f_0001_001", "row": 1, "talkScript": "{{script}}", "at": [100.0, 0.0, 100.0],
          "from": null, "until": null, "chapters": null, "hidden": [], "days": null, "hiddenDays": []}]}
        """;

    private static IReadOnlyList<RideBoarding> Boardings(string placements) =>
        QuestReachLinks.Boardings(placements, f => f == "f_0001_001" ? BoardingWorld : null, [Ride]);

    [Fact]
    public void ARidesPersonIsBoardedAtTheTalkVolumeTheyStandIn() =>
        Assert.Equal([new RideBoarding("f_0001_001", "collision_003", new(103, 5, 97), "npc/npc_boat")], Boardings(Person("npc_boat")));

    [Fact]
    public void APersonWhoseScriptGivesNoRideIsNoBoarding() => Assert.Empty(Boardings(Person("npc_baker")));

    // Placed only after a flag: whether they stand there when the ride is wanted isn't known.
    [Fact]
    public void APersonPlacedOnlyByAFlagIsNoBoarding() =>
        Assert.Empty(Boardings(Person("npc_boat").Replace("\"from\": null", "\"from\": \"0x1166\"", StringComparison.Ordinal)));

    [Fact]
    public void APersonWithNoTalkVolumeWithinReachIsNoBoarding()
    {
        // Only the talk volume 300 units off is left: beyond BoardingReach.
        var far = JsonDocument.Parse("""
            {"field": "f_0001_001", "volumes": [{"name": "collision_002", "kind": 2, "at": [400.0, 0.0, 100.0]}]}
            """).RootElement;

        Assert.Empty(QuestReachLinks.Boardings(Person("npc_boat"), f => f == "f_0001_001" ? far : null, [Ride]));
        Assert.Empty(QuestReachLinks.Boardings(Person("npc_boat"), _ => null, [Ride]));
    }

    // Any gate on when they stand there leaves them out, as the "from" flag does.
    [Theory]
    [InlineData("\"until\": null", "\"until\": \"0x1166\"")]
    [InlineData("\"chapters\": null", "\"chapters\": [2]")]
    [InlineData("\"days\": null", "\"days\": [1, 5]")]
    [InlineData("\"hidden\": []", "\"hidden\": [[\"0x1166\", null]]")]
    [InlineData("\"hiddenDays\": []", "\"hiddenDays\": [[1, 5]]")]
    public void APersonWithAnyGateIsNoBoarding(string open, string gated) =>
        Assert.Empty(Boardings(Person("npc_boat").Replace(open, gated, StringComparison.Ordinal)));

    [Fact]
    public void TheBoardingsAreWrittenAfterTheLandings()
    {
        var json = QuestReachLinks.Write([], [Ride], [], Boardings(Person("npc_boat")));

        using var doc = JsonDocument.Parse("{\"quests\": []" + json + "}");
        var boarding = doc.RootElement.GetProperty("boardings")[0];
        Assert.Equal(("collision_003", "npc/npc_boat", 97f),
            (boarding.GetProperty("volume").GetString(), boarding.GetProperty("script").GetString(), boarding.GetProperty("at")[2].GetSingle()));
        Assert.Equal([new RideBoarding("f_0001_001", "collision_003", new(103, 5, 97), "npc/npc_boat")],
            FerryRides.Parse("{\"quests\": []" + json + "}").Boardings);
    }

    // A person whose talk volume's centre is off the walk data is boarded where the standing point says, given the
    // volume's box; with no point, at its centre.
    [Fact]
    public void ABoardingIsAtTheStandingPointWhenThereIsOne()
    {
        PromptBox? seen = null;
        var boardings = QuestReachLinks.Boardings(Person("npc_boat"), f => f == "f_0001_001" ? BoardingWorld : null, [Ride],
            (field, box) => (seen = box) is not null && field == "f_0001_001" ? new Vector3(130, 5, 110) : null);

        Assert.Equal([new RideBoarding("f_0001_001", "collision_003", new(130, 5, 110), "npc/npc_boat")], boardings);
        Assert.Equal(new PromptBox(new(103, 5, 97), 40, 30, 50), seen);
        Assert.Equal(new Vector3(103, 5, 97),
            Assert.Single(QuestReachLinks.Boardings(Person("npc_boat"), f => f == "f_0001_001" ? BoardingWorld : null, [Ride],
                (_, _) => null)).At);
    }

    // 32 by 32 cells of 10 units, walkable only from column 20 (x 200) on.
    private static WalkGraph Shore()
    {
        const int size = 32;
        var layer = NavBytes.Layer.Open(0, 0, size, 10);
        var areas = new byte[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                areas[x + (y * size)] = (byte)(x >= 20 ? 63 : 0);
            }
        }
        return new WalkGraph(NavMeshFile.Parse(NavBytes.File([(layer with { Areas = areas }).Entry()], cellSize: 10,
            tileCells: size))!);
    }

    [Fact]
    public void AVolumeWhoseCentreIsOffTheWalkDataIsStoodInAtItsNearestWalkableGround()
    {
        var box = new PromptBox(new(50, 0, 165), 200, 50, 50);

        var at = QuestReachLinks.StandingPoint(Shore(), box);

        Assert.NotNull(at);
        Assert.True(box.Holds(at.Value));
        Assert.Equal((205f, 165f), (at.Value.X, at.Value.Z));
    }

    [Theory]
    [InlineData(250f, 200f)] // its centre is on walkable ground
    [InlineData(50f, 50f)] // no walkable ground inside it
    public void AVolumeOnOrAwayFromTheWalkDataHasNoStandingPoint(float x, float halfX) =>
        Assert.Null(QuestReachLinks.StandingPoint(Shore(), new PromptBox(new(x, 0, 160), halfX, 50, 50)));
}
