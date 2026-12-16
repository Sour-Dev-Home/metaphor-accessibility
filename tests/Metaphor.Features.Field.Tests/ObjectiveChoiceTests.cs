using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The objective key where the story guess must choose between places (#2040): the press plans no route itself,
/// says something at once, and an answer nobody waits for any more is never said. The guide, the key and the beacon wired
/// together over a background the test runs by hand; made-up flags, fields and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveChoiceTests
{
    private const int Map = 7;
    private const int KeyO = 0x4F;
    private const string Objective = "Guiding to the objective";
    private const string Exit = "Guiding to the exit that leads on";

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly Standing field = new();
    private readonly Walls planner = new();
    private readonly List<Action> waiting = [];
    private readonly List<FieldDoor> doors = [];
    private readonly Dictionary<string, IReadOnlyList<Vector3>> volumes = [];
    private readonly ObjectiveGuide objective;
    private FieldControls controls;
    private long now = 1000;

    public ObjectiveChoiceTests()
    {
        var table = new StoryTriggers(0x1165, 0x1170,
        [
            new("near", "f_0001_002", StoryTriggerKind.Collision, "near", [0x1166], [], [0x1167], 0x1167),
            new("far", "f_0001_002", StoryTriggerKind.Collision, "far", [0x1166], [], [0x1167], 0x1167),
            new("door", "f_0001_002", StoryTriggerKind.Door, "door", [0x1166], [], [0x1167], 0x1167),
        ]);
        // The one nearer in a straight line is behind a wall, so a route picks the far one.
        volumes["near"] = [new(500, 0, 0)];
        volumes["far"] = [new(0, 0, 3000)];
        objective = new ObjectiveGuide(
            flag => flag is 0x1165 or 0x1166, () => [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")],
            map => map is Map or 8 ? (1, 2) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty, [],
            story: new StoryTriggerGuess(table, (_, _) => volumes, () => true, planner, (_, _) => doors), run: Later);
        controls = new FieldControls(FieldBindings.Default, field, new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, cues, () => now,
            objective: objective);
    }

    // With guidance carrying on by itself (#2073).
    private void CarryingOn() => controls = new FieldControls(
        () => FieldBindings.Default, feature => feature is not FieldFeature.Compass, field,
        new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, cues, () => now, objective: objective);

    private Task<BeaconTarget> Later(Func<BeaconTarget> work)
    {
        var done = new TaskCompletionSource<BeaconTarget>();
        waiting.Add(() =>
        {
            try
            {
                done.SetResult(work());
            }
            catch (InvalidOperationException e)
            {
                done.SetException(e);
            }
        });
        return done.Task;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private void Press()
    {
        controls.Keys([KeyO]);
        controls.Keys([]);
    }

    private void Plan()
    {
        waiting.ForEach(work => work());
        waiting.Clear();
    }

    private void Wait(long milliseconds = Beacon.PollMilliseconds)
    {
        now += milliseconds;
        controls.Keys([]);
    }

    private void ADoorToAnotherMap(float z) => doors.Add(new(new(0, 0, z), null, 99, "door"));

    [Fact]
    public void ThePressPlansNoRouteAndNamesTheTargetAtOnceWhenEveryPlaceIsCalledTheSame()
    {
        Press();

        Assert.Equal(0, planner.Plans);
        Assert.Equal([Objective], Said());
        Assert.True(controls.Guiding);
        Assert.Empty(cues.Held);

        Plan();
        Wait();

        Assert.Equal(2, planner.Plans);
        Assert.Equal([Objective], Said());
        // Straight ahead is the far one, the only place a route reaches.
        Assert.Equal(Beacon.AheadHertz, Assert.Single(cues.Held).Hertz, 6);
    }

    [Fact]
    public void WhereTheNameDependsOnThePickItSaysItIsLookingThenWhatItFound()
    {
        ADoorToAnotherMap(1000);
        Press();

        Assert.Equal(0, planner.Plans);
        Assert.Equal([BeaconChoice.FindingText], Said());

        Plan();
        Wait();

        Assert.Equal([BeaconChoice.FindingText, Exit], Said());
        // Queued: the player may have asked for something else since the press.
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.Single(cues.Held);
    }

    [Fact]
    public void AtThePlacePickedItSaysSoAndGuidesNowhere()
    {
        volumes["far"] = [new(0, 0, 50)];
        Press();
        Plan();
        Wait();

        Assert.Equal([BeaconChoice.FindingText, ObjectiveGuide.ArrivedText], Said());
        Assert.False(controls.Guiding);
        Assert.Empty(cues.Held);
    }

    [Fact]
    public void AtTheDoorPickedItSaysTheExitNotTheObjective()
    {
        ADoorToAnotherMap(50);
        Press();
        Plan();
        Wait();

        Assert.Equal([BeaconChoice.FindingText, ObjectiveGuide.AtExitText], Said());
        Assert.False(controls.Guiding);
    }

    // The map can change while the routes are planned, with free roam still read as open.
    [Fact]
    public void WithGuidanceCarryingOnAMapChangeWhilePickingPicksAgainOnTheNewMap()
    {
        CarryingOn();
        Press();
        field.Map = 8;
        Wait();
        Plan();
        Wait();
        Assert.Equal(0, planner.Plans);
        Assert.Equal([Objective], Said());
        Assert.Empty(cues.Held);

        Wait(Beacon.FreeRoamSettleMilliseconds);
        Plan();
        Wait();

        Assert.Equal(8, planner.Map);
        Assert.Equal([Objective, Objective + " again"], Said());
        Assert.NotNull(controls.GuideBearing);
    }

    // The exit picked is reached; a battle beside it picks the same one, and nothing starts again.
    [Fact]
    public void AnExitReachedThenPickedAgainOnTheSameMapStaysQuiet()
    {
        CarryingOn();
        ADoorToAnotherMap(1000);
        Press();
        Plan();
        Wait();
        field.Pose = new FieldPose(0, 0, 950, 0);
        Wait();
        string[] reached = [BeaconChoice.FindingText, Exit, "Reached the exit that leads on"];
        Assert.Equal(reached, Said());
        var sounded = cues.Held.Count;

        field.Pose = new FieldPose(0, 0, 0, 0);
        field.Roaming = false;
        Wait();
        field.Roaming = true;
        Wait();
        Wait(Beacon.FreeRoamSettleMilliseconds);
        Plan();
        Wait();
        Wait(30_000);

        Assert.Equal(reached, Said());
        Assert.Equal(sounded, cues.Held.Count);
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void ASecondPressDropsTheAnswerAndPlansNoMore()
    {
        ADoorToAnotherMap(1000);
        Press();
        Press();
        Plan();
        Wait(5000);

        Assert.Equal([BeaconChoice.FindingText, Beacon.OffText], Said());
        Assert.False(controls.Guiding);
        Assert.Equal(0, planner.Plans);
    }

    [Fact]
    public void AThirdPressGetsItsOwnAnswerNotTheDroppedOne()
    {
        Press();
        var first = waiting[0];
        Press();
        Press();
        first();
        Wait();

        Assert.Empty(cues.Held);

        waiting[1]();
        Wait();

        Assert.Single(cues.Held);
        Assert.Equal([Objective, Beacon.OffText, Objective], Said());
    }

    [Fact]
    public void OnAnotherMapTheAnswerIsDroppedAndGuidanceSaysItIsOff()
    {
        Press();
        field.Map = 8;
        Plan();
        Wait();

        Assert.False(controls.Guiding);
        Assert.Empty(cues.Held);
        Assert.StartsWith(Beacon.OffText, Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void OutOfFreeRoamTheAnswerIsDroppedAndSaidOffOnceItIsBack()
    {
        ADoorToAnotherMap(1000);
        Press();
        field.Roaming = false;
        Wait();
        Plan();
        Wait(5000);

        Assert.Equal([BeaconChoice.FindingText], Said());

        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds);
        Wait(Beacon.FreeRoamSettleMilliseconds);

        Assert.Equal(2, Said().Count());
        Assert.StartsWith(Beacon.OffText, Said().Last(), StringComparison.Ordinal);
        Assert.Empty(cues.Held);
    }

    [Fact]
    public void AnEventSceneDropsTheAnswer()
    {
        ADoorToAnotherMap(1000);
        Press();
        controls.Observe(new("message/event/e03_004_001.msg", 1, ""));
        Plan();
        Wait();

        Assert.Equal([BeaconChoice.FindingText], Said());
        Assert.False(controls.Guiding);
    }

    // A menu opened right after the key, while the way is still being planned (#2073).
    [Theory]
    [InlineData(false, Objective + " again")]
    [InlineData(true, Exit + " again")]
    public void WithGuidanceCarryingOnAMenuWhilePickingPicksAgain(bool door, string again)
    {
        CarryingOn();
        if (door)
        {
            ADoorToAnotherMap(1000);
        }
        Press();
        var first = door ? BeaconChoice.FindingText : Objective;
        field.Roaming = false;
        Wait();
        Wait(3000);
        Plan();
        Assert.Equal(0, planner.Plans);
        // Auto-walk asked for meanwhile waits for it, rather than turning it off.
        Assert.True(controls.WalkStart().Guiding);
        Assert.Equal([first], Said());

        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds);
        Plan();
        Wait();

        Assert.Equal([first, again], Said());
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.Single(cues.Held);
        Assert.NotNull(controls.GuideBearing);
    }

    // Guidance has begun to come back by itself, and the routes are still being compared.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithGuidanceCarryingOnAPressDuringItsOwnPickKeepsItOn(bool door)
    {
        CarryingOn();
        if (door)
        {
            ADoorToAnotherMap(1000);
        }
        Press();
        Plan();
        Wait();
        field.Roaming = false;
        Wait();
        field.Roaming = true;
        Wait();
        Wait(Beacon.FreeRoamSettleMilliseconds);
        Assert.Single(waiting);
        var before = Said().ToList();
        if (!door)
        {
            // The name is known, so the line came first: guidance is back, and a press is the cancel.
            Assert.Equal(Objective + " again", before[^1]);
            Press();
            Assert.False(controls.Guiding);
            return;
        }
        Press();
        Wait(2000);
        Press();
        Assert.Equal([.. before, BeaconChoice.FindingText, BeaconChoice.FindingText], Said());
        Assert.Single(waiting);
        Plan();
        Wait();

        Assert.Equal(before.Count + 2, Said().Count());
        Assert.NotNull(controls.GuideBearing);
    }

    // The routes aren't compared yet, so the press hears that, and the beep alone follows.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithGuidanceCarryingOnAPressWhileItComesBackPicksOnceAndSaysOneLine(bool door)
    {
        CarryingOn();
        if (door)
        {
            ADoorToAnotherMap(1000);
        }
        Press();
        Plan();
        Wait();
        var before = Said().ToList();
        var plans = planner.Plans;
        field.Roaming = false;
        Wait();
        field.Roaming = true;
        Wait();
        Press();
        Assert.Equal([.. before, BeaconChoice.FindingText], Said());
        Assert.Single(waiting);
        Plan();
        var compared = planner.Plans - plans;
        Wait(Beacon.FreeRoamSettleMilliseconds);
        Wait();
        Wait();
        Assert.Empty(waiting);

        Assert.Equal([.. before, BeaconChoice.FindingText], Said());
        Assert.Equal(plans + compared, planner.Plans);
        Assert.NotNull(controls.GuideBearing);
    }

    [Fact]
    public void AnotherTargetReplacesTheAnswer()
    {
        Press();
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, -2000, "Testa"), null));
        Plan();
        Wait();

        Assert.Equal([Objective, "Guiding to Testa"], Said());
        Assert.All(cues.Held, tone => Assert.Equal(Beacon.BehindHertz, tone.Hertz, 6));
    }

    [Fact]
    public void APlanThatFailsSaysGuidanceIsOff()
    {
        planner.Throws = true;
        Press();
        Plan();
        Wait();

        Assert.False(controls.Guiding);
        Assert.StartsWith(Beacon.OffText, Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void AutoWalkWaitsForTheAnswerRatherThanTurningGuidanceOff()
    {
        Press();

        Assert.Equal(new WalkStart(true, "Walking to the objective"), controls.WalkStart());
        Assert.True(controls.Guiding);
        Assert.Null(controls.GuideBearing);

        Plan();
        Wait();

        Assert.NotNull(controls.GuideBearing);
    }

    // Found except to a target at X 500, behind a wall.
    private sealed class Walls : IRoutePlanner
    {
        public int Plans { get; private set; }

        public bool Throws { get; set; }

        public int? Map { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            Map = mapId;
            return Throws ? throw new InvalidOperationException("stand-in failure")
                : target.X == 500 ? RoutePlan.Failed(RouteOutcome.NoPath, "") : new(RouteOutcome.Found, [target], "");
        }
    }

    private sealed class Standing : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int Map { get; set; } = ObjectiveChoiceTests.Map;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public string? PlayerLocks() => null;

        public FieldPose Pose { get; set; } = new(0, 0, 0, 0);

        public FieldPose? ReadPose() => Pose;
    }
}
