using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>Where O leads while a quest is followed (#2240): its step's place on this field, an exit or door toward the
/// step's field, a side dungeon's way, or the step said; the story's objective with none followed. Made-up quests, maps,
/// fields and places only (<see cref="FollowedQuestTests.Json"/>).</summary>
[Trait("Category", "Unit")]
public sealed class QuestFollowGuideTests
{
    // Map 10 is f_0001_001 (quest 1's giver), 20 f_0002_001 (its target), 30 f_0009_001 (somewhere else), 40 the side
    // dungeon's entrance f_0180_091, 41 its floor f_0180_092, 60 f_0006_001 (the clerk's).
    private static (int A, int B)? FileOf(int map) => map switch
    {
        10 => (1, 1),
        20 => (2, 1),
        30 => (9, 1),
        40 => (180, 91),
        41 => (180, 92),
        60 => (6, 1),
        _ => null,
    };

    private readonly Dictionary<int, int?> states = [];
    private readonly Dictionary<(int A, int B), List<FieldExit>> exits = [];
    private readonly Dictionary<(int A, int B), List<FieldDoor>> doors = [];

    private FollowedQuest Follow(int quest, int state)
    {
        states[quest] = state;
        var follow = new FollowedQuest(() => FollowedQuestTests.Routes, id => states.GetValueOrDefault(id), () => true);
        follow.Toggle(quest, "Made-up Quest");
        return follow;
    }

    private QuestFollowGuide Guide(FollowedQuest follow, SideDungeonGuide? side = null) => new(
        follow, FileOf, (a, b) => exits.GetValueOrDefault((a, b)), (a, b) => doors.GetValueOrDefault((a, b)),
        _ => true, side);

    private static FieldPose At(float x, float z) => new(x, 0, z, 0);

    private static (float X, float Z) Target(ObjectiveAnswer answer) => (answer.Target!.Unit.X, answer.Target.Unit.Z);

    [Fact]
    public void NoQuestFollowedLeavesTheStory()
    {
        var follow = new FollowedQuest(() => FollowedQuestTests.Routes, _ => 1, () => true);

        Assert.Null(Guide(follow).Find(10, At(0, 0)));
    }

    [Fact]
    public void NotAcceptedLeadsToTheGiverOnTheirField()
    {
        var answer = Guide(Follow(1, 1)).Find(10, At(5000, 5000))!;

        Assert.Equal((100f, 200f), Target(answer));
        Assert.Equal("the giver", answer.Target!.Unit.Name);
    }

    [Fact]
    public void AcceptedLeadsToTheTargetsProvenPlace()
    {
        var answer = Guide(Follow(1, 2)).Find(20, At(0, 0))!;

        Assert.Equal((500f, 600f), Target(answer));
    }

    [Fact]
    public void ReadyLeadsToWhoeverTakesItIn()
    {
        Assert.Equal((100f, 200f), Target(Guide(Follow(1, 3)).Find(10, At(5000, 5000))!));
        Assert.Equal((10f, 20f), Target(Guide(Follow(2, 3)).Find(60, At(5000, 5000))!));
    }

    [Fact]
    public void ElsewhereAnExitTowardTheStepsFieldLeads()
    {
        exits[(9, 1)] =
        [
            new FieldExit("collision_000", 900, 0, 900, new(77, 0)),
            new FieldExit("collision_001", 300, 0, 300, new(10, 0)),
        ];

        var answer = Guide(Follow(1, 1)).Find(30, At(0, 0))!;

        Assert.Equal((300f, 300f), Target(answer));
        Assert.Equal(FieldExits.TargetName, answer.Target!.Unit.Name);
    }

    [Fact]
    public void ElsewhereADoorTowardTheStepsFieldLeads()
    {
        doors[(9, 1)] = [new FieldDoor(new Vector3(40, 0, 50), null, 20, "door_0001")];

        Assert.Equal((40f, 50f), Target(Guide(Follow(1, 2)).Find(30, At(5000, 5000))!));
    }

    [Fact]
    public void WithNothingTowardTheStepItIsSaidNotInThisArea()
    {
        var answer = Guide(Follow(1, 1)).Find(30, At(0, 0))!;

        Assert.Null(answer.Target);
        Assert.Equal("Talk to the giver, not in this area", answer.Text);
    }

    [Fact]
    public void AStepThatLeadsNowhereIsSaid()
    {
        var answer = Guide(Follow(3, 3)).Find(10, At(0, 0))!;

        Assert.Null(answer.Target);
        Assert.StartsWith("It ends at a follower's rank-up", answer.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void InASideDungeonTheSideDungeonsGuideLeadsToTheTarget()
    {
        states[5] = 2;
        doors[(180, 91)] = [new FieldDoor(new Vector3(70, 0, 80), null, 41, "door_0001")];
        var side = new SideDungeonGuide(
            () => true, (a, b) => doors.GetValueOrDefault((a, b)), (_, _) => null, FileOf, id => states.GetValueOrDefault(id),
            () => new Dictionary<string, IReadOnlyList<int>> { ["f_0180_091"] = [5, 1] },
            () => new Dictionary<string, int>());

        var answer = Guide(Follow(1, 2), side).Find(40, At(5000, 5000))!;

        Assert.Equal((70f, 80f), Target(answer));
        Assert.Equal("the quest's target", answer.Target!.Unit.Name);
    }

    [Fact]
    public void TheObjectiveGuideTakesTheFollowedQuestsAnswerFirst()
    {
        var guide = new ObjectiveGuide(
            _ => false, () => [], FileOf,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()), [], followed: Guide(Follow(1, 1)));

        Assert.Equal((100f, 200f), Target(guide.Find(10, At(5000, 5000))));
    }

    [Fact]
    public void TheObjectiveGuideSaysTheStorysAnswerWithNoQuestFollowed()
    {
        var none = new FollowedQuest(() => FollowedQuestTests.Routes, _ => 1, () => true);
        var guide = new ObjectiveGuide(
            _ => false, () => [], FileOf,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()), [], followed: Guide(none));

        Assert.Equal(ObjectiveGuide.NoObjectiveText, guide.Find(10, At(5000, 5000)).Text);
    }
}
