using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>Guidance carrying on by itself after the game took control (#2073): the keys, the objective, the nearby list,
/// the beacon and auto-walk wired together. Made-up maps, flags and names.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceResumeTests
{
    private const int KeyO = 0x4F;
    private const int KeyK = 0x4B;
    private const int KeyY = 0x59;
    private const int KeyH = 0x48;
    private const string Start = "Guiding to the objective";
    private const string Again = "Guiding to the objective again";
    private const string Off = "Guidance off. Press O for the next step";

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly Ground field = new();
    private readonly Planner planner = new();
    private readonly HashSet<int> flags = [0x1166];
    private readonly HashSet<FieldFeature> off = [FieldFeature.Compass];
    private readonly List<ObjectiveWaypoint> waypoints =
    [
        new("f_0001_002", 1, 0, 3000), new("f_0001_003", 1, 3000, 0), new("f_0001_002", 2, -3000, 0),
    ];
    private readonly TaskCompletionSource<FieldIconPoints?> markers = new();
    private bool loading;
    private bool running;
    private readonly FieldControls controls;
    private readonly AutoWalk walk;
    private long now = 100_000;

    public GuidanceResumeTests()
    {
        var objective = new ObjectiveGuide(
            flag => flags.Contains(flag), () => [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")],
            map => map is 7 or 8 or 9 ? (1, map - 5) : null,
            new MapIconPointSource(_ => null, _ => { }, work => loading ? markers.Task : Task.FromResult(work())),
            FittedMapToWorld.Empty, waypoints);
        var reads = new TimedRunQuietGate(field, () => running);
        controls = new FieldControls(
            () => FieldBindings.Default, feature => !off.Contains(feature), reads,
            new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, cues, () => now, objective: objective,
            routes: planner, routeRun: plan => Task.FromResult(plan()));
        walk = new AutoWalk(
            reads, () => controls.GuideBearing, announcer, () => true, () => new WalkBindings(KeyH, 0, 0), () => now,
            start: controls.WalkStart, guiding: () => controls.Guiding, interruptions: () => controls.Interruptions);
        Wait();
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Wait(long milliseconds = Beacon.PollMilliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += Beacon.PollMilliseconds;
            controls.Keys([]);
        }
    }

    private void Press(int key)
    {
        controls.Keys([key]);
        controls.Keys([]);
        Wait();
    }

    // The game takes control for a while and gives it back, and free roam holds.
    private void Interrupted(long milliseconds = 30_000, Action? meanwhile = null)
    {
        field.Roaming = false;
        Wait(milliseconds);
        meanwhile?.Invoke();
        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
    }

    private void Scene() => controls.Observe(new MessageFileCompiled("EN/message/event/e00_000_001.msg", 1, "src"));

    private static FieldUnit Chest(float x = 0, float z = 2000, bool opened = false) =>
        new(FieldKind.Chest, x, 0, z, Id: "chest-1", Opened: opened);

    // A battle and a menu look the same to the field: free roam ends and comes back.
    [Theory]
    [InlineData(60_000)]
    [InlineData(3000)]
    public void AfterABattleOrAMenuItSaysSoQueuedAndPlansFromWhereThePlayerStands(long milliseconds)
    {
        Press(KeyO);
        Assert.Equal(1, planner.Plans);

        Interrupted(milliseconds, () => field.Pose = new FieldPose(500, 0, 100, 0));

        Assert.Equal([Start, Again], Said());
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.True(controls.Guiding);
        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(2, planner.Plans);
        Assert.Equal(new Vector3(500, 0, 100), planner.From);
    }

    [Fact]
    public void NothingIsSaidBeforeFreeRoamHasHeld()
    {
        Press(KeyO);
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait(Beacon.FreeRoamSettleMilliseconds - Beacon.PollMilliseconds);

        Assert.Equal([Start], Said());
    }

    [Fact]
    public void AfterASceneItCarriesOnToTheObjectiveTheStoryHasNow()
    {
        Press(KeyO);
        Scene();
        Interrupted(meanwhile: () => flags.Add(0x1167));

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(-3000, 0, 0), planner.To);
    }

    // The scene's file compiles while free roam still reads open: nothing is said over its start.
    [Fact]
    public void ASceneAboutToStartIsNotTalkedOver()
    {
        Press(KeyO);
        Scene();
        Assert.Null(controls.GuideBearing);
        Wait(Beacon.FreeRoamSettleMilliseconds - Beacon.PollMilliseconds);
        Assert.Equal([Start], Said());
        Interrupted();

        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void OnAnotherMapTheObjectiveIsFoundAgainThere()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    // The map can change with free roam still read as open: never the old map's target.
    [Fact]
    public void AMapThatChangesInFreeRoamIsAnInterruptionToo()
    {
        Press(KeyO);
        field.Map = 8;
        Wait();
        Assert.Null(controls.GuideBearing);
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.PollMilliseconds);

        Assert.Equal([Start, Again], Said());
        Assert.Equal(new Vector3(3000, 0, 0), planner.To);
    }

    [Fact]
    public void OnAMapWithNoObjectiveItSaysGuidanceIsOff()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Map = 9);
        Assert.Equal([Start], Said());
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, Off], Said());
        Assert.False(announcer.Said[^1].Interrupt);
        Assert.False(controls.Guiding);
    }

    // A battle, scene or rest area on a map of its own, and back.
    [Fact]
    public void BackOnTheSameMapAPickedThingCarriesOn()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => { field.Map = 9; Wait(1000); field.Map = 7; });

        Assert.Equal("Guiding to Chest again", Said().Last());
        Assert.True(controls.Guiding);
    }

    [Fact]
    public void OnAnotherMapAPickedThingEnds()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Map = 8);

        Assert.Equal(Off, Said().Last());
        Assert.False(controls.Guiding);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APickedThingThatIsOpenedOrGoneEnds(bool opened)
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units = opened ? [Chest(opened: true)] : []);
        Wait(opened ? 0 : Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal(Off, Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void APickedPersonWhoMovedIsFollowedToWhereTheyAre()
    {
        field.Units = [new(FieldKind.Person, 0, 0, 2000, "Testa", Id: "npc-1-1"), new(FieldKind.Person, 100, 0, 2100, Id: "npc-1-2")];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units =
            [new(FieldKind.Person, 900, 0, 900, "Testa", Id: "npc-1-1"), new(FieldKind.Person, 0, 0, 2000, Id: "npc-1-2")]);

        Assert.Equal("Guiding to Testa again", Said().Last());
        Assert.Equal(new Vector3(900, 0, 900), planner.To);
    }

    [Fact]
    public void TheMapCursorsSpotCarriesOn()
    {
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "the map cursor"), null));
        Wait();
        Interrupted();

        Assert.Equal("Guiding to the map cursor again", Said().Last());
    }

    [Fact]
    public void TurnedOffBeforeTheInterruptionItStaysOff()
    {
        Press(KeyO);
        Press(KeyO);
        Scene();
        Interrupted();

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    // The key works as soon as free roam is back, before the guidance carries on.
    [Fact]
    public void TurnedOffDuringTheInterruptionItStaysOff()
    {
        Press(KeyO);
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Press(KeyO);
        Wait(10_000);

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void TurnedOffInTheSettingsDuringTheInterruptionItStaysOff()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => off.Add(FieldFeature.ObjectiveGuidance));

        Assert.Equal([Start, "Guidance off"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void AReachedTargetDoesNotStartAgain()
    {
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 2950, 0);
        Wait();
        Interrupted();

        Assert.Equal([Start, "Reached the objective"], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void SeveralShortInterruptionsInARowSayItOnceAndABattleLaterSaysItAgain()
    {
        Press(KeyO);
        for (var i = 0; i < 5; i++)
        {
            Interrupted(4000);
            Wait(3000);
        }
        Assert.Equal([Start, Again], Said());
        Assert.NotNull(controls.GuideBearing);

        Interrupted(60_000);
        Assert.Equal([Start, Again, Again], Said());
    }

    // A press while free roam still settles starts guidance for the first time, so there is no "again".
    [Fact]
    public void AStartRightAfterAnInterruptionIsNotSaidAgain()
    {
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "Testa"), null));
        Wait();
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait();
        controls.GuideTo(new(new(FieldKind.Person, 0, 0, 2000, "Testa"), null));
        Wait(5000);

        Assert.Equal(["Guiding to Testa", "Guiding to Testa"], Said());
        Assert.NotNull(controls.GuideBearing);
    }

    [Fact]
    public void WhileTheNewMapsMarkersLoadItWaitsThenCarriesOn()
    {
        waypoints.RemoveAt(1);
        Press(KeyO);
        loading = true;
        Interrupted(meanwhile: () => field.Map = 8);
        Assert.Equal([Start], Said());
        Assert.True(controls.Guiding);

        waypoints.Add(new("f_0001_003", 1, 3000, 0));
        Wait(Beacon.FindRetryMilliseconds);
        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void ATargetThatStaysUnreadEndsAndSaysSo()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Pose = null);
        Assert.Equal([Start], Said());
        Wait(Beacon.FindLimitMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, Off], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void TheTimedRunKeepsItQuietUntilItEnds()
    {
        Press(KeyO);
        Scene();
        running = true;
        Interrupted();
        var sounded = cues.Held.Count;
        Wait(60_000);
        Assert.Equal([Start], Said());
        Assert.Equal(sounded, cues.Held.Count);

        running = false;
        Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
        Assert.Equal([Start, Again], Said());
    }

    // No stick read comes during the interruption, so only the guidance knows of it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoWalkDoesNotMoveThePlayerAgainByItself(bool scene)
    {
        Press(KeyO);
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);
        Assert.NotEqual(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));

        if (scene)
        {
            Scene();
            Wait(Beacon.FreeRoamSettleMilliseconds + (2 * Beacon.PollMilliseconds));
        }
        else
        {
            Interrupted();
        }

        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));
        Assert.False(walk.Walking);
    }

    // Free roam comes back for a moment between two lines, and the player starts the walk in it.
    [Fact]
    public void AutoWalkStartedBetweenTwoInterruptionsStopsAtTheSecond()
    {
        Press(KeyO);
        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait();
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);
        Assert.Equal(BeaconChoice.FindingText, Said().Last());
        Assert.True(walk.Walking);
        Interrupted(3000);

        Assert.NotNull(controls.GuideBearing);
        Assert.Equal(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));
    }

    [Fact]
    public void BackAtAPickedThingItIsReachedWithoutCuttingALine()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 1900, 0));

        Assert.Equal("Reached Chest", Said().Last());
        Assert.DoesNotContain("Guiding to Chest again", Said());
        Assert.False(announcer.Said[^1].Interrupt);
    }

    [Fact]
    public void BackAtTheObjectiveItSaysSo()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => field.Pose = new FieldPose(0, 0, 2950, 0));

        Assert.Equal([Start, ObjectiveGuide.ArrivedText], Said());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void AThingBackAMomentLaterStillCarriesOn()
    {
        field.Units = [Chest()];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units = []);
        field.Units = [Chest()];
        Wait(Beacon.FindRetryMilliseconds);

        Assert.Equal("Guiding to Chest again", Said().Last());
    }

    // Things without an object id: the nearest of the kind where it was, unless taken or defeated.
    [Theory]
    [InlineData(FieldKind.Pickup, true, 1, "Guidance off. Press O for the next step")]
    [InlineData(FieldKind.Enemy, false, 0, "Guidance off. Press O for the next step")]
    [InlineData(FieldKind.Enemy, false, 5, "Guiding to Enemy again")]
    public void AThingWithoutAnIdIsKnownByItsPlace(FieldKind kind, bool taken, int hp, string said)
    {
        var thing = new FieldUnit(kind, 0, 0, 1500, Hp: 5);
        field.Units = [thing];
        Press(KeyK);
        Press(KeyY);
        Interrupted(meanwhile: () => field.Units =
            [thing with { Z = 1500 + (float)(2 * Beacon.ArrivalDistance) }, thing with { X = 50, Taken = taken, Hp = hp }]);

        Assert.Equal(said, Said().Last());
    }

    [Fact]
    public void APoseLostInFreeRoamIsAnInterruption()
    {
        Press(KeyO);
        field.Pose = null;
        Wait();
        Assert.True(controls.Guiding);
        field.Pose = new FieldPose(0, 0, 0, 0);
        Wait(Beacon.FreeRoamSettleMilliseconds + Beacon.FindRetryMilliseconds);

        Assert.Equal([Start, Again], Said());
    }

    [Fact]
    public void TurnedOffWhileInterruptedTheSettingEndsIt()
    {
        Press(KeyO);
        Interrupted(meanwhile: () => off.Add(FieldFeature.GuidanceResume));

        Assert.Equal([Start, Off], Said());
        Assert.False(controls.Guiding);
    }

    // With the setting off, as before: a scene ends guidance.
    [Fact]
    public void WithTheSettingOffASceneEndsGuidanceAsBefore()
    {
        off.Add(FieldFeature.GuidanceResume);
        Press(KeyO);
        Scene();
        Assert.False(controls.Guiding);
        Interrupted();

        Assert.Equal([Start, Off], Said());
    }

    // #2054: the game takes control while the player jumps over the break.
    [Fact]
    public void OverACrossingTheRouteGoesOnWithNoLineAndNoSecondPlan()
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        Assert.Equal([Start, Beacon.CrossingText], Said());

        Interrupted(2000, () => field.Pose = new FieldPose(0, 0, 1800, 0));

        Assert.Equal([Start, Beacon.CrossingText], Said());
        Assert.Equal(1, planner.Plans);
        Assert.NotNull(controls.GuideBearing);
    }

    // Over the break by a scene, or after longer than a jump, the story may have moved on.
    [Theory]
    [InlineData(true, 2000)]
    [InlineData(false, 20_000)]
    public void OverACrossingByASceneOrAfterLongItIsLookedForAgain(bool scene, long milliseconds)
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        if (scene)
        {
            Scene();
        }
        Interrupted(milliseconds, () => field.Pose = new FieldPose(0, 0, 1800, 0));

        Assert.Equal([Start, Beacon.CrossingText, Again], Said());
        Assert.Equal(2, planner.Plans);
    }

    [Fact]
    public void AMenuAtACrossingIsAnInterruption()
    {
        planner.Route = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1800), new(0, 0, 3000)], "")
        { Crossings = [new(0, 150)] };
        Press(KeyO);
        field.Pose = new FieldPose(0, 0, 1000, 0);
        Wait();
        Interrupted(3000);

        Assert.Equal([Start, Beacon.CrossingText, Again], Said());
        Assert.Equal(2, planner.Plans);
    }

    private sealed class Planner : IRoutePlanner
    {
        public int Plans { get; private set; }

        public Vector3 From { get; private set; }

        public Vector3 To { get; private set; }

        public RoutePlan? Route { get; set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            (From, To) = (start, target);
            return Route ?? new(RouteOutcome.Found, [target], "");
        }
    }

    private sealed class Ground : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 7;

        public FieldPose? Pose { get; set; } = new FieldPose(0, 0, 0, 0);

        public IReadOnlyList<FieldUnit> Units { get; set; } = [];

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => Pose is { } at ? new FieldView(at.X, at.Y, at.Z, at.Heading, Units, MapId: Map) : null;

        public int? MapId() => Map;

        public string? PlayerLocks() => null;

        public FieldPose? ReadPose() => Pose;
    }
}
