using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>Following a quest chosen on the quest list (#2240): its places from a <c>quests.json</c>, its step by its
/// state, choosing and going back, and going back by itself when it completes. Made-up quests, fields and places only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FollowedQuestTests
{
    /// <summary>Quest 1: a giver on f_0001_001 whose script takes it in, a proven target on f_0002_001. Quest 2: a
    /// bounty, at the clerks. Quest 3: a follower's, ended by a rank-up. Quest 4: a guessed target, its destination
    /// f_0003_001 only. Quest 5: a follower's, ended by an event script.</summary>
    internal const string Json = """
        {
          "format": 1,
          "quests": [
            { "id": 1, "kind": "quest",
              "giver": { "follower": null, "people": [
                { "map": 10, "field": "f_0001_001", "name": "npc_001", "script": "npc_Q_001", "at": [[100.0, 0.0, 200.0]] } ] },
              "target": { "proof": "proven", "map": 20, "field": "f_0002_001",
                "places": [ { "field": "f_0002_001", "at": [500.0, 0.0, 600.0] } ],
                "sites": [ { "field": "f_0002_002", "at": [700.0, 0.0, 800.0] }, { "field": "f_0002_003", "at": null } ] },
              "ends": { "turnIn": [ { "script": "npc/npc_Q_001", "function": "talk03" } ] } },
            { "id": 2, "kind": "bounty",
              "giver": { "follower": null, "people": [] },
              "target": { "proof": "guessed", "map": 30, "field": "f_0004_001", "places": [], "sites": [] },
              "ends": { "turnIn": [ { "script": "npc/npc_BARRACK", "function": "talk01" } ] } },
            { "id": 3, "kind": "quest",
              "giver": { "follower": 7, "people": [] },
              "target": { "proof": "proven", "map": 40, "field": "f_0005_001", "places": [], "sites": [] },
              "ends": { "turnIn": [] } },
            { "id": 4, "kind": "quest",
              "giver": { "follower": null, "people": [] },
              "target": { "proof": "guessed", "map": 50, "field": "f_0003_001",
                "places": [ { "field": "f_0003_001", "at": [1.0, 2.0, 3.0] } ], "sites": [] },
              "ends": { "turnIn": [] } },
            { "id": 5, "kind": "quest",
              "giver": { "follower": 8, "people": [] },
              "target": { "proof": "guessed", "map": 60, "field": "f_0007_001", "places": [], "sites": [] },
              "ends": { "turnIn": [ { "script": "init/fini_0007_002", "function": "init", "call": "Quest_SetState_Completed" } ] } }
          ],
          "turnIns": [ { "quest": 3, "kind": "follower", "follower": 7, "rank": 2 } ],
          "clerks": [ { "field": "f_0006_001", "name": "npc_clerk", "at": [10.0, 0.0, 20.0], "function": "talk01" } ]
        }
        """;

    private readonly Dictionary<int, int?> states = [];
    private readonly List<Announcement> said = [];
    private bool on = true;

    internal static QuestRoutes Routes => QuestRoutes.Parse(Json);

    private FollowedQuest Follow() =>
        new(() => Routes, quest => states.GetValueOrDefault(quest), () => on, new Recording(said));

    private sealed class Recording(List<Announcement> said) : IAnnouncer
    {
        public void Announce(Announcement announcement) => said.Add(announcement);
    }

    [Fact]
    public void AQuestsPlacesAreItsGiverProvenTargetAndTurnIn()
    {
        var route = Routes.Of(1)!;

        Assert.Equal([new QuestSpot("f_0001_001", new(100, 0, 200))], route.Givers);
        Assert.Equal([new QuestSpot("f_0002_001", new(500, 0, 600)), new QuestSpot("f_0002_002", new(700, 0, 800))],
            route.Targets);
        Assert.Equal("f_0002_001", route.Destination);
        Assert.Equal(route.Givers, route.TurnIns);
        Assert.Equal(QuestClosing.Talk, route.Closing);
    }

    [Fact]
    public void ABountyIsGivenAndTakenInAtTheClerks()
    {
        var route = Routes.Of(2)!;

        Assert.True(route.Bounty);
        Assert.Equal([new QuestSpot("f_0006_001", new(10, 0, 20))], route.Givers);
        Assert.Equal(route.Givers, route.TurnIns);
    }

    [Fact]
    public void AGuessedTargetLeadsToItsDestinationOnly()
    {
        var step = FollowedQuest.StepOf(Routes.Of(4)!, FollowedQuest.AcceptedState);

        Assert.Empty(step.Spots);
        Assert.Equal(["f_0003_001"], step.Fields);
        Assert.Equal("go to the destination", step.Said);
    }

    [Theory]
    [InlineData(0, "talk to the giver")]
    [InlineData(1, "talk to the giver")]
    [InlineData(2, "go to the target")]
    [InlineData(3, "report to the giver")]
    public void TheStepFollowsTheQuestsState(int state, string expected)
    {
        Assert.Equal(expected, FollowedQuest.StepOf(Routes.Of(1)!, state).Said);
    }

    [Fact]
    public void AFollowersQuestSaysItEndsAtARankUpInsteadOfLeading()
    {
        var route = Routes.Of(3)!;

        var giving = FollowedQuest.StepOf(route, 1);
        var ready = FollowedQuest.StepOf(route, FollowedQuest.ReadyState);

        Assert.False(giving.Leads);
        Assert.Contains("follower gives it", giving.Said, StringComparison.Ordinal);
        Assert.False(ready.Leads);
        Assert.Contains("rank-up", ready.Said, StringComparison.Ordinal);
    }

    [Fact]
    public void ATurnInInAScriptNoPersonRunsIsAnEvent()
    {
        var ready = FollowedQuest.StepOf(Routes.Of(5)!, FollowedQuest.ReadyState);

        Assert.Equal(QuestClosing.Event, Routes.Of(5)!.Closing);
        Assert.False(ready.Leads);
        Assert.StartsWith("an event ends it", ready.Said, StringComparison.Ordinal);
    }

    [Fact]
    public void AFinishedQuestHasNoStepBeforeThePollDropsIt()
    {
        states[1] = 2;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");

        states[1] = FollowedQuest.CompletedState;

        Assert.Null(follow.Step());
        Assert.Null(follow.Fields());
    }

    [Fact]
    public void ChoosingSaysTheQuestNameFirstThenTheStep()
    {
        states[1] = 1;
        var follow = Follow();

        Assert.Equal("Following Made-up Quest. Next: talk to the giver", follow.Toggle(1, "Made-up Quest"));
        Assert.Equal(1, follow.Followed);
    }

    [Fact]
    public void PressingAgainOnTheQuestFollowedGoesBackToTheStory()
    {
        states[1] = 2;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");

        Assert.Equal(FollowedQuest.StoryText, follow.Toggle(1, "Made-up Quest"));
        Assert.Null(follow.Followed);
    }

    [Fact]
    public void AnotherQuestTakesThePlaceOfTheOneFollowed()
    {
        states[1] = 2;
        states[2] = 1;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");

        Assert.StartsWith("Following Other Quest. Next: talk to the bounty clerk", follow.Toggle(2, "Other Quest"), StringComparison.Ordinal);
        Assert.Equal(2, follow.Followed);
    }

    [Fact]
    public void AFinishedQuestIsNotFollowed()
    {
        states[1] = FollowedQuest.CompletedState;
        var follow = Follow();

        Assert.Equal("Made-up Quest is already done", follow.Toggle(1, "Made-up Quest"));
        Assert.Null(follow.Followed);
    }

    [Fact]
    public void WithTheSettingOffNothingIsFollowed()
    {
        states[1] = 2;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");

        on = false;

        Assert.Null(follow.Followed);
        Assert.Null(follow.Step());
    }

    [Fact]
    public void CompletingTheQuestGoesBackToTheStoryAndSaysSo()
    {
        states[1] = FollowedQuest.ReadyState;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");
        follow.Poll(10);

        states[1] = FollowedQuest.CompletedState;
        follow.Poll(10);

        Assert.Null(follow.Followed);
        Assert.Equal(FollowedQuest.DoneText, Assert.Single(said).Text);
    }

    [Fact]
    public void TheLineBackToTheStoryWaitsForFreeRoam()
    {
        var field = new RoamField { Roaming = false };
        states[1] = FollowedQuest.ReadyState;
        var follow = new FollowedQuest(
            () => Routes, quest => states.GetValueOrDefault(quest), () => true, new Recording(said), new FreeRoamGate(field));
        follow.Toggle(1, "Made-up Quest");
        follow.Poll(10);

        states[1] = FollowedQuest.CompletedState;
        follow.Poll(10);
        Assert.Null(follow.Followed);
        Assert.Empty(said);

        field.Roaming = true;
        follow.Poll(10);
        Assert.Equal(FollowedQuest.DoneText, Assert.Single(said).Text);
    }

    private sealed class RoamField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    [Fact]
    public void AQuestFinishedOnAnotherMapAfterALoadFallsBackQuietly()
    {
        states[1] = FollowedQuest.ReadyState;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");
        follow.Poll(10);

        states[1] = FollowedQuest.CompletedState;
        follow.Poll(null);

        Assert.Null(follow.Followed);
        Assert.Empty(said);
    }

    [Fact]
    public void AnUnfinishedQuestStaysFollowedAcrossALoad()
    {
        states[1] = FollowedQuest.ReadyState;
        var follow = Follow();
        follow.Toggle(1, "Made-up Quest");
        follow.Poll(10);

        states[1] = 1;
        follow.Poll(null);
        follow.Poll(11);

        Assert.Equal(1, follow.Followed);
        Assert.Equal("talk to the giver", follow.Step()!.Said);
    }
}
