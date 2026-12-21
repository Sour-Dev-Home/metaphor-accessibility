using Metaphor.Core.Menus;

namespace Metaphor.Features.Field.Tests;

/// <summary>Which quests a travel destination holds (#2242): by each quest's state, its giver, target and turn-in
/// places, joined to the travel files by the destination's name label. Made-up quests, places and labels.</summary>
[Trait("Category", "Unit")]
public sealed class TravelQuestsTests
{
    private const string Town = "Test_Town";
    private const string Cave = "Test_Cave";
    private const string Far = "Test_Far";

    private const string Region = """
        { "region": "Grand", "destinations": [
            { "name": "Test_Town", "field": "f_0001_001" }, { "name": "Test_Cave", "field": "f_0900_001" },
            { "name": "Test_Far", "field": "f_0002_001" }, { "name": "Test_Nowhere", "field": null } ] }
        """;

    // Only a name no region's map holds is taken from the intercity map.
    private const string Intercity = """
        { "region": "Intercity", "destinations": [
            { "name": "Test_Cave", "field": "f_0001_001" }, { "name": "Test_Ship", "field": "f_0002_001" } ] }
        """;

    // Quest 7: a giver in a district of the town, a target in the cave, turned in at a field script in the far town.
    // Quest 8: a bounty the clerk (in a town interior) lists by flag 0x20, its target the cave.
    private const string Quests = """
        {
          "quests": [
            { "id": 7, "opens": { "appears": "0x10", "leaves": null, "listedBy": null, "hidden": [] },
              "giver": { "people": [
                { "field": "f_0001_002", "script": "npc_QUEST_007", "at": [[0, 0, 0]], "spawns": true } ] },
              "starts": { "accept": [ { "script": "npc/npc_QUEST_007" } ] },
              "ends": { "turnIn": [ { "script": "init/fini_0002_003" } ] },
              "target": { "field": "f_0900_001" } },
            { "id": 8, "opens": { "appears": null, "leaves": null, "listedBy": "0x20", "hidden": [] },
              "giver": { "people": [] },
              "starts": { "accept": [ { "script": "npc/npc_BARRACK" } ] },
              "ends": { "turnIn": [ { "script": "npc/npc_BARRACK" } ] },
              "target": { "field": "f_0900_001" } }
          ],
          "clerks": [ { "field": "f_0011_007", "at": [0, 0, 0] } ]
        }
        """;

    private readonly Dictionary<int, int?> states = new() { [7] = 0, [8] = 0 };
    private readonly Dictionary<int, bool?> flags = new() { [0x10] = true, [0x20] = true };

    private IReadOnlyList<TravelQuest> At(string label) =>
        new TravelQuests(() => TravelQuests.Parse(Quests, [Region, Intercity]),
            quest => states.GetValueOrDefault(quest), flag => flags.GetValueOrDefault(flag)).At(label);

    [Fact]
    public void AQuestToTakeIsAtItsGiversCityAndTheClerks()
    {
        Assert.Equal([new(7, TravelQuestState.Take), new(8, TravelQuestState.Take)], At(Town));
        Assert.Empty(At(Cave));
    }

    [Fact]
    public void AnObtainedQuestIsStillToTake()
    {
        states[7] = 1;
        states[8] = 1;

        Assert.Equal([new(7, TravelQuestState.Take), new(8, TravelQuestState.Take)], At(Town));
    }

    [Fact]
    public void AQuestWhoseFlagIsOffOrUnreadIsNotOffered()
    {
        flags[0x10] = false;
        flags[0x20] = null;

        Assert.Empty(At(Town));
    }

    [Fact]
    public void AQuestUnderWayIsAtItsTarget()
    {
        states[7] = 2;
        states[8] = 2;

        Assert.Equal([new(7, TravelQuestState.InProgress), new(8, TravelQuestState.InProgress)], At(Cave));
        Assert.Empty(At(Town));
    }

    [Fact]
    public void AQuestReadyToDebriefIsAtItsTurnIn()
    {
        states[7] = 3;
        states[8] = 3;

        Assert.Equal([new(7, TravelQuestState.HandIn)], At(Far));
        Assert.Equal([new(8, TravelQuestState.HandIn)], At(Town));
        Assert.Empty(At(Cave));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(null)]
    public void ADoneExpiredOrUnreadQuestIsNowhere(int? state)
    {
        states[7] = state;
        states[8] = state;

        Assert.Empty(At(Town));
        Assert.Empty(At(Cave));
        Assert.Empty(At(Far));
    }

    [Fact]
    public void AnUnknownOrIntercityOnlyNameReadsItsOwnRows()
    {
        states[7] = 3;

        Assert.Empty(At("Test_Missing"));
        Assert.Equal([new(7, TravelQuestState.HandIn)], At("Test_Ship"));
    }

    [Theory]
    [InlineData("f_0001_002", "f_0001_001")]
    [InlineData("f_0011_007", "f_0001_001")]
    [InlineData("f_0015_007", "f_0005_001")]
    [InlineData("f_0006_002", "f_0006_002")]
    [InlineData("f_0153_002", "f_0153_002")]
    public void ACityFieldCountsForItsCity(string field, string destination) =>
        Assert.Equal(destination, TravelQuests.DestinationField(field));

    [Fact]
    public void TheBuiltInFilesParse()
    {
        var problems = new List<string>();
        var quests = new TravelQuests(() => TravelQuests.Shipped(problems.Add), _ => 2, _ => true);

        var found = quests.At("Map_Grand_SPOT_NAME_07");

        Assert.Empty(problems);
        Assert.NotEmpty(found);
    }

    [Fact]
    public void ABrokenFileIsRefused() =>
        Assert.Throws<FormatException>(() => TravelQuests.Parse("""{ "quests": [ { "id": 1 } ], "clerks": [] }""", []));
}
