using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>Quest givers and turn-ins (#2429): who gives a quest the player can take now and who takes one under way,
/// by the quest file's givers and the bounty clerk's script, joined to the loaded people by place, and said in the
/// nearby list only while <see cref="FieldFeature.QuestPeople"/> is on. Made-up quests, fields, positions and names.
/// </summary>
[Trait("Category", "Unit")]
public sealed class QuestPeopleTests
{
    private const int KeyN = 0x4E;
    private const string Field = "f_9999_001";

    // Quest 1 is given and turned in by one person, its appear flag 0x10, leave flag 0x11 and a hiding pair 0x12 and
    // 0x13; quest 2 is a bounty on the clerk's script, listed by flag 0x20; quest 3's giver never spawns; quest 4's
    // giver has no talk that accepts it.
    private const string Json = """
        {
          "format": 1,
          "quests": [
            { "id": 1, "opens": { "appears": "0x10", "leaves": "0x11", "listedBy": null, "hidden": [["0x12", "0x13"]] },
              "giver": { "people": [
                { "field": "f_9999_001", "script": "npc_QUEST_001_001", "at": [[0, 0, 1000]], "spawns": true } ] },
              "starts": { "accept": [ { "script": "npc/npc_QUEST_001_001" } ] },
              "ends": { "turnIn": [ { "script": "npc/npc_QUEST_001_001" } ] } },
            { "id": 2, "opens": { "appears": null, "leaves": null, "listedBy": "0x20", "hidden": [] },
              "giver": { "people": [] },
              "starts": { "accept": [ { "script": "npc/npc_BARRACK" } ] },
              "ends": { "turnIn": [ { "script": "npc/npc_BARRACK" } ] } },
            { "id": 3, "opens": { "appears": null, "leaves": null, "listedBy": null, "hidden": [] },
              "giver": { "people": [
                { "field": "f_9999_001", "script": "npc_QUEST_003_001", "at": [[0, 0, 3000]], "spawns": false } ] },
              "starts": { "accept": [ { "script": "npc/npc_QUEST_003_001" } ] },
              "ends": { "turnIn": [] } },
            { "id": 4, "opens": { "appears": null, "leaves": null, "listedBy": null, "hidden": [] },
              "giver": { "people": [
                { "field": "f_9999_001", "script": "npc_QUEST_004_001", "at": [[0, 0, 4000]], "spawns": true } ] },
              "starts": { "accept": [] },
              "ends": { "turnIn": [] } }
          ],
          "clerks": [ { "field": "f_9999_001", "at": [0, 0, 2000] } ]
        }
        """;

    private static readonly FieldUnit Giver = new(FieldKind.Person, 0, 0, 1050, "Testa");
    private static readonly FieldUnit Clerk = new(FieldKind.Person, 0, 0, 2000, "Gaia");
    private static readonly FieldUnit Other = new(FieldKind.Person, 0, 0, 3000, "Walker");
    private static readonly FieldUnit Silent = new(FieldKind.Person, 0, 0, 4000, "Stilla");

    private readonly Dictionary<int, int?> states = new() { [1] = 0, [2] = 0, [3] = 0, [4] = 0 };
    private readonly Dictionary<int, bool?> flags = new() { [0x10] = true, [0x11] = false, [0x12] = false, [0x13] = false, [0x20] = true };

    private QuestRole Role(FieldUnit unit, string field = Field) =>
        QuestPeople.Parse(Json).On(field, [Giver, Clerk, Other, unit], quest => states.GetValueOrDefault(quest),
            flag => flags.GetValueOrDefault(flag))(unit);

    [Fact]
    public void AGiverOfAQuestThePlayerCanTakeIsAQuestGiver() => Assert.Equal(QuestRole.Gives, Role(Giver));

    [Fact]
    public void TheClerkGivesAListedBounty() => Assert.Equal(QuestRole.Gives, Role(Clerk));

    [Fact]
    public void SomeoneWhoIsNoneIsNothing() => Assert.Equal(QuestRole.None, Role(Other with { Z = 5000 }));

    [Fact]
    public void AGiverWhoNeverSpawnsMarksNobodyAtTheirPlace() => Assert.Equal(QuestRole.None, Role(Other));

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void AQuestUnderWayIsTakenByItsTurnInPerson(int state)
    {
        states[1] = state;
        states[2] = state;

        Assert.Equal(QuestRole.Takes, Role(Giver));
        Assert.Equal(QuestRole.Takes, Role(Clerk));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void ADoneOrExpiredQuestIsNothing(int state)
    {
        states[1] = state;

        Assert.Equal(QuestRole.None, Role(Giver));
    }

    [Fact]
    public void AnUnreadStateAddsNothing()
    {
        states[1] = null;

        Assert.Equal(QuestRole.None, Role(Giver));
    }

    [Theory]
    [InlineData(0x10, false)]
    [InlineData(0x10, null)]
    [InlineData(0x11, true)]
    [InlineData(0x11, null)]
    public void AGiverOffersOnlyWhileTheAppearFlagIsOnAndTheLeaveFlagOff(int flag, bool? value)
    {
        flags[flag] = value;

        Assert.Equal(QuestRole.None, Role(Giver));
    }

    [Theory]
    [InlineData(true, false, QuestRole.None)]
    [InlineData(true, null, QuestRole.None)]
    [InlineData(null, false, QuestRole.None)]
    [InlineData(true, true, QuestRole.Gives)]
    [InlineData(false, false, QuestRole.Gives)]
    [InlineData(false, null, QuestRole.Gives)]
    public void AHidingPairHidesTheGiverWhileItsFirstFlagIsOnAndItsSecondOff(bool? first, bool? second, QuestRole role)
    {
        flags[0x12] = first;
        flags[0x13] = second;

        Assert.Equal(role, Role(Giver));
    }

    [Fact]
    public void AGiverWithNoTalkThatAcceptsTheQuestIsNothing() => Assert.Equal(QuestRole.None, Role(Silent));

    [Fact]
    public void AnUnlistedBountyIsNothing()
    {
        flags[0x20] = false;

        Assert.Equal(QuestRole.None, Role(Clerk));
    }

    [Fact]
    public void AnotherFieldMarksNobody() => Assert.Equal(QuestRole.None, Role(Giver, "f_9999_002"));

    [Fact]
    public void APersonOutOfReachOfTheSpotIsNothing()
    {
        var far = Giver with { Z = 1000 + QuestPeople.Reach + 1 };

        var role = QuestPeople.Parse(Json).On(Field, [far], _ => 0, _ => true)(far);

        Assert.Equal(QuestRole.None, role);
    }

    [Theory]
    [InlineData(QuestRole.Gives, "quest giver")]
    [InlineData(QuestRole.Takes, "takes a quest")]
    [InlineData(QuestRole.Gives | QuestRole.Takes, "quest giver, takes a quest")]
    [InlineData(QuestRole.None, null)]
    public void TheRoleIsSaidAfterTheName(QuestRole role, string? words) => Assert.Equal(words, QuestPeople.Words(role));

    [Fact]
    public void TheBuiltInFileParses()
    {
        var problems = new List<string>();

        QuestPeople.Shipped(problems.Add);

        Assert.Empty(problems);
    }

    [Fact]
    public void AFileThatBreaksTheSchemaIsRefused() =>
        Assert.Throws<FormatException>(() => QuestPeople.Parse("""{ "quests": [ { "id": 1 } ], "clerks": [] }"""));

    [Theory]
    [InlineData(true, "2 nearby. Testa, quest giver, 1 step ahead. Gaia, quest giver, 3 steps ahead")]
    [InlineData(false, "2 nearby. Testa, 1 step ahead. Gaia, 3 steps ahead")]
    public void TheNearbyListSaysTheRoleOnlyWithTheSettingOn(bool on, string expected)
    {
        var field = new NavField { Units = [Giver with { Z = 100 }, Clerk with { Z = 300 }] };
        var announcer = new RecordingAnnouncer();
        var controls = new FieldControls(
            () => FieldBindings.Default, feature => feature == FieldFeature.QuestPeople ? on : feature is not (FieldFeature.Compass or FieldFeature.ClockHours),
            field, new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, new RecordingCues(), () => 1000)
        {
            QuestRoles = _ => unit => unit.Name == "Testa" || unit.Name == "Gaia" ? QuestRole.Gives : QuestRole.None,
        };

        controls.Keys([KeyN]);
        controls.Keys([]);

        Assert.Equal(expected, announcer.Said[^1].Text);
    }
}
