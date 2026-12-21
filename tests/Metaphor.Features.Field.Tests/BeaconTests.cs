using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The beacon toward a picked target (#183): panned by bearing, paced by distance, higher ahead than behind, and
/// stopping on arrival, on a cancel and on leaving free roam. A stand-in field and made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class BeaconTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly PoseField field = new();
    private readonly Beacon beacon;
    private long now = 1000;

    public BeaconTests() => beacon = new Beacon(field, cues, announcer, () => now);

    private static BeaconTarget Person(float x, float z) => new(new FieldUnit(FieldKind.Person, x, 0, z, "Testa"), null);

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(Math.PI / 2, -1)]
    [InlineData(-Math.PI / 2, 1)]
    [InlineData(Math.PI, 0)]
    public void PanFollowsTheBearingLeftNegative(double bearing, double pan) =>
        Assert.Equal(pan, Beacon.Pan(bearing), 6);

    [Fact]
    public void WithThePlacementOnABeepBehindIsMuffledAndOneAboveSitsNearerTheCentre()
    {
        // #903 and #650: one target behind, one to the left and 60° up.
        var placed = new Beacon(
            field, cues, announcer, () => now, placement: new CuePlacement(() => true, () => 100, () => true));

        placed.Start(Person(0, -1000));
        placed.Tick();
        placed.Start(new BeaconTarget(new FieldUnit(FieldKind.Person, 1000, 1000 * MathF.Sqrt(3), 0, "Testa"), null));
        placed.Tick();

        Assert.True(cues.Held[0].Muffled);
        Assert.Equal(Beacon.Volume * CuePlacement.MuffledShare / 100, cues.Held[0].Volume);
        Assert.False(cues.Held[^1].Muffled);
        Assert.Equal(-0.5, cues.Held[^1].Pan, 4);
    }

    [Fact]
    public void PitchIsHighAheadAndLowBehind()
    {
        Assert.Equal(Beacon.AheadHertz, Beacon.Hertz(0), 6);
        Assert.Equal(Beacon.BehindHertz, Beacon.Hertz(Math.PI), 6);
        Assert.InRange(Beacon.Hertz(Math.PI / 2), Beacon.BehindHertz + 1, Beacon.AheadHertz - 1);
        Assert.Equal(Beacon.Hertz(Math.PI / 4), Beacon.Hertz(-Math.PI / 4), 6);
    }

    [Fact]
    public void PulsesComeFasterAsTheTargetNears()
    {
        Assert.Equal(Beacon.NearIntervalMilliseconds, Beacon.IntervalMilliseconds(Beacon.ArrivalDistance));
        Assert.Equal(Beacon.NearIntervalMilliseconds, Beacon.IntervalMilliseconds(0));
        Assert.Equal(Beacon.FarIntervalMilliseconds, Beacon.IntervalMilliseconds(Nearby.Radius));
        Assert.Equal(Beacon.FarIntervalMilliseconds, Beacon.IntervalMilliseconds(Nearby.Radius * 10));
        Assert.True(Beacon.IntervalMilliseconds(1000) < Beacon.IntervalMilliseconds(2000));
    }

    [Fact]
    public void StartSaysTheTargetAndPulsesTowardIt()
    {
        beacon.Start(Person(1000, 0));
        beacon.Tick();

        Assert.True(beacon.Active);
        Assert.Equal(["Guiding to Testa"], Said());
        var tone = Assert.Single(cues.Held);
        Assert.Equal(-1, tone.Pan, 6);
        Assert.Equal(Beacon.Hertz(Math.PI / 2), tone.Hertz, 6);
        Assert.Equal(Beacon.Volume, tone.Volume);
    }

    // #184: auto-walk steers by where the beep points, which is unknown before its first read and after it ends.
    [Fact]
    public void ItsBearingIsKnownOnlyWhileItGuides()
    {
        Assert.Null(beacon.Bearing);
        beacon.Start(Person(1000, 0));
        Assert.Null(beacon.Bearing);

        beacon.Tick();
        Assert.Equal(Math.PI / 2, beacon.Bearing!.Value, 6);

        beacon.Stop();
        Assert.Null(beacon.Bearing);
    }

    [Fact]
    public void EachPulseEndsThenTheNextComesAfterTheInterval()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        var interval = Beacon.IntervalMilliseconds(1000);

        now += Beacon.PulseMilliseconds - 1;
        beacon.Tick();
        Assert.Equal(0, cues.Silenced);
        now += 1;
        beacon.Tick();
        Assert.Equal(1, cues.Silenced);

        now = 1000 + interval - 1;
        beacon.Tick();
        Assert.Single(cues.Held);
        now += 1;
        beacon.Tick();
        Assert.Equal(2, cues.Held.Count);
    }

    // Without a camera read, the facing stands in.
    [Fact]
    public void ThePanFollowsThePlayerTurningWhenTheCameraIsUnread()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        field.Pose = new FieldPose(0, 0, 0, -Math.PI / 2);
        now += Beacon.IntervalMilliseconds(1000);
        beacon.Tick();

        Assert.Equal(0, cues.Held[0].Pan, 6);
        Assert.Equal(-1, cues.Held[1].Pan, 6);
    }

    // The camera's heading, as the facing's: the target's bearing is measured against what is ahead on screen (#183,
    // by ear 2026-11-21), so the player facing elsewhere doesn't move the beep.
    [Theory]
    [InlineData(0, 1000, 0, Beacon.AheadHertz)]
    [InlineData(0, -1000, 0, Beacon.BehindHertz)]
    [InlineData(-1000, 0, 1, (Beacon.AheadHertz + Beacon.BehindHertz) / 2)]
    [InlineData(1000, 0, -1, (Beacon.AheadHertz + Beacon.BehindHertz) / 2)]
    public void TheBeepFollowsTheCameraNotTheFacing(float x, float z, double pan, double hertz)
    {
        // The player faces left of the camera (headings grow counter-clockwise, so +x is left); the camera looks along +z.
        field.Pose = new FieldPose(0, 0, 0, Math.PI / 2, CameraHeading: 0);
        beacon.Start(Person(x, z));
        beacon.Tick();

        var tone = Assert.Single(cues.Held);
        Assert.Equal(pan, tone.Pan, 6);
        Assert.Equal(hertz, tone.Hertz, 6);
    }

    [Fact]
    public void ThePanFollowsTheCameraTurning()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        // The camera swings to look right (heading −π/2) while the player stands: the target is now on screen left.
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: -Math.PI / 2);
        now += Beacon.IntervalMilliseconds(1000);
        beacon.Tick();

        Assert.Equal(0, cues.Held[0].Pan, 6);
        Assert.Equal(-1, cues.Held[1].Pan, 6);
    }

    [Fact]
    public void ArrivingWithinTheArrivalDistanceStopsAndSaysSo()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        field.Pose = new FieldPose(0, 0, (float)(1000 - Beacon.ArrivalDistance + 1), 0);
        now += Beacon.PollMilliseconds;
        beacon.Tick();

        Assert.False(beacon.Active);
        Assert.Equal(["Guiding to Testa", "Reached Testa"], Said());
        Assert.Equal(1, cues.Silenced);
    }

    [Theory]
    [InlineData(FieldKind.Person, 0, 0, 100, true)]
    [InlineData(FieldKind.Person, 0, 0, 151, false)]
    [InlineData(FieldKind.Chest, 0, 0, 250, true)]
    [InlineData(FieldKind.Chest, 0, 0, -250, false)]
    public void ArrivedIsTheReachTestOrTheArrivalDistance(FieldKind kind, float x, float y, float z, bool arrived)
    {
        var thing = Nearby.List(new FieldView(0, 0, 0, 0, [new FieldUnit(kind, x, y, z)])).Single();

        Assert.Equal(arrived, Beacon.Arrived(thing));
    }

    [Fact]
    public void TheDebugLogSaysWhereTheTargetAndThePlayerStoodOnArrival()
    {
        // #183, by ear 2026-11-22: "Reached" a person by some crates. The log names the target's position and the
        // player's at arrival, so a session tells a wrong unit position from a wrong arrival test.
        var log = new List<string>();
        var logged = new Beacon(field, cues, announcer, () => now, log.Add);
        logged.Start(Person(0, 1000));
        logged.Tick();
        field.Pose = new FieldPose(0, 0, 900, 0);
        now += Beacon.PollMilliseconds;
        logged.Tick();

        Assert.Equal(
        [
            "beacon start kind=Person at=(0,0,1000) named=True",
            "beacon reached kind=Person at=(0,0,1000) player=(0,0,900) distance=100 inReach=False",
        ], log);
    }

    // #1777: a target with a height arrives only on its floor, as WaypointRoute reaches a point; one without keeps the
    // ground distance alone.
    [Theory]
    [InlineData(-1000, 0f, false)]
    [InlineData(-(WaypointRoute.ReachHeight + 1), 0f, false)]
    [InlineData(-WaypointRoute.ReachHeight, 0f, true)]
    [InlineData(0, 0f, true)]
    [InlineData(-1000, null, true)]
    public void ATargetWithAHeightArrivesOnlyOnItsFloor(float playerY, float? height, bool arrived)
    {
        var target = new BeaconTarget(new FieldUnit(FieldKind.Person, 0, 0, 1000, "Testa"), null, height);
        beacon.Start(target);
        beacon.Tick();
        field.Pose = new FieldPose(0, playerY, 1000, 0);
        now += Beacon.PollMilliseconds;
        beacon.Tick();

        Assert.Equal(!arrived, beacon.Active);
        Assert.Equal(arrived, Said().Contains("Reached Testa"));
    }

    [Fact]
    public void TheGamesReachTestAlsoCountsAsArrival()
    {
        beacon.Start(new BeaconTarget(new FieldUnit(FieldKind.Chest, 0, 0, 250), null));
        beacon.Tick();

        Assert.False(beacon.Active);
        Assert.Equal(["Guiding to Chest", "Reached Chest"], Said());
        Assert.Empty(cues.Held);
    }

    // #702: the game taking control (a cutscene, dialogue, menu or scripted move) silences the beep at the next poll,
    // mid-pulse, and nothing sounds until free roam comes back; then it goes on toward the same thing, without a word.
    [Fact]
    public void LeavingFreeRoamSilencesItUntilFreeRoamComesBack()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        Assert.Equal(1, cues.Silenced);

        for (var i = 0; i < 100; i++)
        {
            now += Beacon.PollMilliseconds;
            beacon.Tick();
        }
        Assert.True(beacon.Active);
        Assert.Single(cues.Held);
        Assert.Equal(1, cues.Silenced);

        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        now += Beacon.FreeRoamSettleMilliseconds;
        beacon.Tick();

        Assert.Equal(2, cues.Held.Count);
        Assert.Equal(["Guiding to Testa"], Said());
    }

    [Fact]
    public void WithThePauseOffLeavingFreeRoamEndsTheBeepAsBefore()
    {
        var ending = new Beacon(field, cues, announcer, () => now, pauseOn: () => false);
        ending.Start(Person(0, 1000));
        ending.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        ending.Tick();

        Assert.False(ending.Active);
    }

    // #709, by ear 2026-11-22 (Steam build 18330018): the beep sounded again between the lines of a story scene. A
    // beacon that went quiet for a conversation stays quiet through a moment of free roam, and sounds again only once
    // free roam has held for FreeRoamSettleMilliseconds.
    [Fact]
    public void ABriefFreeRoamBetweenTheSceneAndTheNextLineDoesNotSoundTheBeep()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        beacon.Tick();

        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        field.Roaming = false;
        for (var i = 0; i < 20; i++)
        {
            now += Beacon.PollMilliseconds;
            beacon.Tick();
        }

        Assert.Single(cues.Held);

        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        Assert.Single(cues.Held);
        now += Beacon.FreeRoamSettleMilliseconds;
        beacon.Tick();

        Assert.Equal(2, cues.Held.Count);
    }

    [Fact]
    public void ThePauseAndTheResumeAreLoggedSoASessionCanTellThem()
    {
        var log = new List<string>();
        var logged = new Beacon(field, cues, announcer, () => now, log.Add);
        logged.Start(Person(0, 1000));
        logged.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        logged.Tick();
        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        logged.Tick();
        now += Beacon.FreeRoamSettleMilliseconds;
        logged.Tick();

        Assert.Equal(["beacon pause: not free roam", "beacon resume: free roam held"], log.Skip(1));
    }

    [Fact]
    public void ThePauseAndResumeLinesCarryThePlayersLockValuesWhenTheyCanBeRead()
    {
        field.Locks = "lock34CC=1 action34C8=2";
        var log = new List<string>();
        var logged = new Beacon(field, cues, announcer, () => now, log.Add);
        logged.Start(Person(0, 1000));
        logged.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        logged.Tick();
        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        logged.Tick();
        now += Beacon.FreeRoamSettleMilliseconds;
        logged.Tick();

        Assert.Equal(
            ["beacon pause: not free roam lock34CC=1 action34C8=2", "beacon resume: free roam held lock34CC=1 action34C8=2"],
            log.Skip(1));
    }

    // A pause that ends on another map has nothing left to guide to: it stops and says so (#1581).
    [Fact]
    public void FreeRoamComingBackOnAnotherMapStopsAndSaysGuidanceOff()
    {
        field.Map = 1;
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        field.Map = 2;
        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        now += Beacon.FreeRoamSettleMilliseconds;
        beacon.Tick();

        Assert.False(beacon.Active);
        Assert.Single(cues.Held);
        Assert.Equal(["Guiding to Testa", "Guidance off"], Said());
    }

    // #1581, by ear 2026-12-04 (game build 548ddc95): after the fort scene the beep went on toward the old target until
    // the player pressed O. A scene starting ends guidance; "Guidance off" is said once free roam has held after it, with
    // the next-step hint the first time only.
    [Fact]
    public void ASceneEndsGuidanceAndSaysSoOnceFreeRoamHoldsAfterIt()
    {
        var hinted = new Beacon(field, cues, announcer, () => now, nextStep: () => "Press O for the next step");
        hinted.Start(Person(0, 1000));
        hinted.Tick();
        field.Roaming = false;
        now += Beacon.PollMilliseconds;
        hinted.Tick();

        hinted.SceneStarted("e00_000_001");
        Assert.False(hinted.Active);
        for (var i = 0; i < 40; i++)
        {
            now += Beacon.PollMilliseconds;
            hinted.Tick();
        }
        Assert.Equal(["Guiding to Testa"], Said());

        field.Roaming = true;
        now += Beacon.PollMilliseconds;
        hinted.Tick();
        Assert.Equal(["Guiding to Testa"], Said());
        now += Beacon.FreeRoamSettleMilliseconds;
        hinted.Tick();
        hinted.Tick();

        Assert.Equal(["Guiding to Testa", "Guidance off. Press O for the next step"], Said());
        Assert.Single(cues.Held);

        hinted.Start(Person(0, 1000));
        hinted.SceneStarted("e00_000_002");
        now += Beacon.FreeRoamSettleMilliseconds;
        hinted.Tick();
        Assert.Equal("Guidance off", Said().Last());
    }

    // A scene file that compiles while free roam still reads open (before the game takes control) is not talked over:
    // the line waits the settle time from the signal.
    [Fact]
    public void ASceneSignalledInFreeRoamWaitsTheSettleTimeBeforeTheLine()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        beacon.SceneStarted("e00_000_001");
        now += Beacon.PollMilliseconds;
        beacon.Tick();
        Assert.Equal(["Guiding to Testa"], Said());

        now += Beacon.FreeRoamSettleMilliseconds;
        beacon.Tick();
        Assert.Equal(["Guiding to Testa", "Guidance off"], Said());
    }

    [Fact]
    public void ASceneWhileIdleOrAfterTheCancelSaysNothing()
    {
        beacon.SceneStarted("e00_000_001");
        beacon.Start(Person(0, 1000));
        beacon.Stop();
        beacon.SceneStarted("e00_000_001");
        now += Beacon.FreeRoamSettleMilliseconds;
        beacon.Tick();

        Assert.Equal(["Guiding to Testa", "Guidance off"], Said());
    }

    [Fact]
    public void AnUnreadablePoseOrAThrowingReadStops()
    {
        beacon.Start(Person(0, 1000));
        field.Pose = null;
        beacon.Tick();
        Assert.False(beacon.Active);

        field.Pose = new FieldPose(0, 0, 0, 0);
        beacon.Start(Person(0, 1000));
        field.Throws = true;
        beacon.Tick();
        Assert.False(beacon.Active);
        Assert.Empty(cues.Held);
    }

    [Fact]
    public void StopCancelsAndSaysSo()
    {
        beacon.Start(Person(0, 1000));
        beacon.Tick();
        beacon.Stop();
        beacon.Tick();

        Assert.False(beacon.Active);
        Assert.Equal(["Guiding to Testa", "Guidance off"], Said());
        Assert.Single(cues.Held);
        Assert.Equal(1, cues.Silenced);
    }

    [Fact]
    public void TheFieldIsReadAtMostOncePerPoll()
    {
        beacon.Start(Person(0, 1000));
        for (var i = 0; i < 10; i++)
        {
            beacon.Tick();
            now += 5;
        }

        Assert.Equal(1, field.PoseReads);
        Assert.Equal(1, field.FreeRoamReads);
    }

    [Fact]
    public void AnIdleBeaconReadsNothingAndPlaysNothing()
    {
        beacon.Tick();
        beacon.Stop();

        Assert.Equal(0, field.PoseReads + field.FreeRoamReads);
        Assert.Empty(cues.Held);
        Assert.Equal(0, cues.Silenced);
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ASteadyTickAllocatesNothing()
    {
        beacon.Start(Person(0, 3000));
        beacon.Tick();
        now += Beacon.PulseMilliseconds;
        beacon.Tick();
        now += 1;
        beacon.Tick();

        var before = GC.GetAllocatedBytesForCurrentThread();
        // Long enough to take a poll between pulses.
        for (var i = 0; i < 40; i++)
        {
            now += 2;
            beacon.Tick();
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    // #690: with a planner, the beep points at the route's next corner, not through the wall at the target.
    [Fact]
    public void WithARouteTheBeepPointsAtTheNextCorner()
    {
        // The target is to the left (+x); the route first goes ahead (+z) around something.
        var planner = new StubPlanner(RouteOutcome.Found, new(0, 0, 1000), new(1000, 0, 0));
        var routed = Routed(planner);

        routed.Start(Person(1000, 0));
        routed.Tick();

        var tone = Assert.Single(cues.Held);
        Assert.Equal(Beacon.AheadHertz, tone.Hertz, 6);
        Assert.Equal(0, tone.Pan, 6);
        Assert.Equal(1, planner.Plans);
        Assert.Equal(["Guiding to Testa"], Said());
    }

    [Fact]
    public void ACornerCloseToTheLeftStaysHardLeftWithTheNearFieldGlideOn()
    {
        // #1035 review: the near-field glide is for things passed nearby, not a route's corner 100 units to the left.
        var nearField = new CuePlacement(() => false, () => 100, () => false, nearFieldPan: () => true);
        var routed = new Beacon(field, cues, announcer, () => now,
            routes: new StubPlanner(RouteOutcome.Found, new Vector3(100, 0, 0)), run: plan => Task.FromResult(plan()),
            placement: nearField);

        routed.Start(Person(1000, 2000));
        routed.Tick();

        Assert.Equal(-1, Assert.Single(cues.Held).Pan, 6);
    }

    [Fact]
    public void ACornerNearTheTargetIsNotReached()
    {
        // The first corner is beside the player: the beacon moves on to the next, and says nothing reached.
        var routed = Routed(new StubPlanner(RouteOutcome.Found, new(0, 0, 50), new(0, 0, 1000)));

        routed.Start(Person(0, 1000));
        routed.Tick();

        Assert.True(routed.Active);
        Assert.Equal(Beacon.AheadHertz, Assert.Single(cues.Held).Hertz, 6);
        Assert.Equal(["Guiding to Testa"], Said());
    }

    [Theory]
    [InlineData(RouteOutcome.NoPath)]
    [InlineData(RouteOutcome.NoNavMesh)]
    [InlineData(RouteOutcome.OffMesh)]
    public void WithNoRouteItPointsStraightAndSaysSoOnce(RouteOutcome outcome)
    {
        var planner = new StubPlanner(outcome);
        var routed = Routed(planner);

        routed.Start(Person(1000, 0));
        routed.Tick();
        now += RouteFollower.RetryMilliseconds;
        routed.Tick();

        Assert.Equal(2, planner.Plans);
        Assert.Equal(["Guiding to Testa", Beacon.NoPathText], Said());
        Assert.Equal(Beacon.Hertz(Math.PI / 2), cues.Held[0].Hertz, 6);
        Assert.False(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void WhileTheNavMeshLoadsItPointsStraightSilently()
    {
        var routed = Routed(new StubPlanner(RouteOutcome.Loading));

        routed.Start(Person(1000, 0));
        routed.Tick();

        Assert.Equal(["Guiding to Testa"], Said());
        Assert.Equal(Beacon.Hertz(Math.PI / 2), Assert.Single(cues.Held).Hertz, 6);
    }

    [Fact]
    public void APlanStillRunningLeavesTheBeepStraightUntilItEnds()
    {
        var plan = new TaskCompletionSource<RoutePlan>();
        var routed = new Beacon(field, cues, announcer, () => now, routes: new StubPlanner(RouteOutcome.NoPath),
            run: _ => plan.Task);

        routed.Start(Person(1000, 0));
        routed.Tick();
        plan.SetResult(new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(1000, 0, 0)], ""));
        now += Beacon.IntervalMilliseconds(1000);
        routed.Tick();

        Assert.Equal(Beacon.Hertz(Math.PI / 2), cues.Held[0].Hertz, 6);
        Assert.Equal(Beacon.AheadHertz, cues.Held[1].Hertz, 6);
    }

    [Fact]
    public void StrayingFromTheRoutePlansAgain()
    {
        var planner = new StubPlanner(RouteOutcome.Found, new(0, 0, 1000), new(1000, 0, 1000));
        var routed = Routed(planner);

        routed.Start(Person(1000, 1000));
        routed.Tick();
        field.Pose = new FieldPose(-500, 0, 500, 0);
        now += Beacon.PollMilliseconds;
        routed.Tick();

        Assert.Equal(2, planner.Plans);
    }

    // #1871 row 9: the inn's marker is inside, past the walkable cells. At the edge goal's cell the beacon says so once,
    // and the beep goes on (an exit past the edge needs it to), rather than beeping into the wall with nothing said.
    [Fact]
    public void AtAnEdgeGoalsCellItSaysOnceThatItIsAsNearAsTheCellsGo()
    {
        var routed = Routed(new EdgePlanner(new Vector3(0, 0, 1000)));

        routed.Start(Person(0, 2000));
        routed.Tick();
        field.Pose = new FieldPose(0, 0, 950, 0);
        now += Beacon.PollMilliseconds;
        routed.Tick();
        now += Beacon.PollMilliseconds;
        routed.Tick();

        Assert.Equal(["Guiding to Testa", Beacon.NearestText + "Testa"], Said());
        Assert.True(routed.Active);
    }

    // #2021: no path to the target's area, but the player's own area leads part of the way: the beep follows it, the
    // line says it isn't the whole way, and its end is said as an edge goal's is.
    [Fact]
    public void WithNoPathButALeadItFollowsTheLeadAndSaysSo()
    {
        var routed = Routed(new EdgePlanner(new Vector3(0, 0, 1000), RouteOutcome.NoPath));

        routed.Start(Person(2000, 1000));
        routed.Tick();

        Assert.Equal(["Guiding to Testa", Beacon.PartWayText], Said());
        Assert.False(announcer.Said[1].Interrupt);
        Assert.Equal(Beacon.AheadHertz, cues.Held[0].Hertz, 6);

        field.Pose = new FieldPose(0, 0, 950, 0);
        now += Beacon.PollMilliseconds;
        routed.Tick();

        Assert.Equal(Beacon.NearestText + "Testa", Said().Last());
        Assert.True(routed.Active);
    }

    // #2054: the route goes over a break at one of the game's own spots. The line is said there once, the beep plays from
    // the landing, nothing is called reached on the near side, and past the landing the beep goes on to the target.
    [Fact]
    public void AtACrossingItSaysSoOnceAndGoesOnFromTheLanding()
    {
        var plan = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(600, 0, 1000), new(600, 0, 2000)], "")
        { Crossings = [new(0, 150)] };
        var planner = new FixedPlanner(plan);
        var routed = Routed(planner);

        routed.Start(Person(600, 2000));
        routed.Tick();
        Stand(routed, 0, 900, 0);
        Assert.Equal(Beacon.CrossingText, Said().Last());
        // Turned away from the landing it still has a way to turn; faced, only the player's own press is left.
        Assert.NotNull(routed.Bearing);
        Stand(routed, 0, 1000, Math.PI / 2);
        Assert.Null(routed.Bearing);
        now += 10 * RouteFollower.StuckMilliseconds;
        Stand(routed, 0, 1000, Math.PI / 2);
        Assert.Equal(["Guiding to Testa", Beacon.CrossingText], Said());

        Stand(routed, 590, 1000, 0);
        Assert.Equal(0, routed.Bearing!.Value, 1);
        Assert.Equal(1, planner.Plans);
        Stand(routed, 600, 1900, 0);
        Assert.Equal(["Guiding to Testa", Beacon.CrossingText, "Reached Testa"], Said());
    }

    // #2387: at a jump the game starts by itself the beep goes on toward the landing, faced or not: no press is left.
    // #2438: so too at stairs that move the player when walked into.
    [Theory]
    [InlineData(CrossingKind.AutoJump, Beacon.AutoJumpText)]
    [InlineData(CrossingKind.Move, Beacon.MoveText)]
    public void AtAJumpOnEntryTheBeepGoesOnWhenFacingTheLanding(CrossingKind kind, string line)
    {
        var plan = new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(600, 0, 1000), new(600, 0, 2000)], "")
        { Crossings = [new(0, 150, kind)] };
        var routed = Routed(new FixedPlanner(plan));

        routed.Start(Person(600, 2000));
        routed.Tick();
        Stand(routed, 0, 1000, Math.PI / 2);

        Assert.Equal(line, Said().Last());
        Assert.NotNull(routed.Bearing);
    }

    // #2102: the game's data tells a jump up from a jump down.
    [Theory]
    [InlineData(CrossingKind.JumpUp, Beacon.JumpUpText)]
    [InlineData(CrossingKind.JumpDown, Beacon.JumpDownText)]
    [InlineData(CrossingKind.AutoJump, Beacon.AutoJumpText)]
    [InlineData(CrossingKind.DashJump, Beacon.CrossingText)]
    [InlineData(CrossingKind.Ladder, Beacon.LadderText)]
    [InlineData(CrossingKind.Move, Beacon.MoveText)]
    public void AtACrossingItSaysWhichWayItGoes(CrossingKind kind, string line)
    {
        var routed = Routed(new FixedPlanner(
            new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1300), new(0, 0, 3000)], "") { Crossings = [new(0, 150, kind)] }));

        routed.Start(Person(0, 3000));
        routed.Tick();
        Stand(routed, 0, 1000, 0);

        Assert.Equal(line, Said().Last());
    }

    // Back at a spot after leaving it, the line is said again; on its edge it isn't.
    [Fact]
    public void ComingBackToACrossingSaysItAgain()
    {
        var routed = Routed(new FixedPlanner(
            new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1600), new(0, 0, 3000)], "") { Crossings = [new(0, 150)] }));
        routed.Start(Person(0, 3000));
        routed.Tick();

        foreach (var z in new[] { 900, 800, 900, 500, 900 })
        {
            Stand(routed, 0, z, 0);
        }

        Assert.Equal(2, Said().Count(line => line == Beacon.CrossingText));
    }

    // The target just over the break is near across the ground, but the player isn't there yet.
    [Fact]
    public void ATargetAcrossACrossingIsNotReachedFromTheNearSide()
    {
        var routed = Routed(new FixedPlanner(
            new RoutePlan(RouteOutcome.Found, [new(0, 0, 1000), new(0, 0, 1300), new(0, 0, 1310)], "") { Crossings = [new(0, 150)] }));

        routed.Start(Person(0, 1310));
        routed.Tick();
        Stand(routed, 0, 1140, 0);
        Assert.DoesNotContain("Reached Testa", Said());

        Stand(routed, 0, 1290, 0);
        Stand(routed, 0, 1290, 0);
        Assert.Equal("Reached Testa", Said().Last());
    }

    private void Stand(Beacon routed, float x, float z, double heading)
    {
        field.Pose = new FieldPose(x, 0, z, heading);
        now += Beacon.PollMilliseconds;
        routed.Tick();
    }

    private sealed class FixedPlanner(RoutePlan plan) : IRoutePlanner
    {
        public int Plans { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            return plan;
        }
    }

    // #2048: only a target whose floor is known is planned to on that floor alone.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePlannerIsToldWhetherTheTargetsFloorIsKnown(bool onGround)
    {
        var planner = new FloorPlanner();

        var routed = Routed(planner);
        routed.Start(new BeaconTarget(new FieldUnit(FieldKind.Person, 0, 500, 1000, "Testa"), null, 500, OnGround: onGround));
        routed.Tick();

        Assert.Equal(onGround, planner.FloorKnown);
    }

    // #2102: the planner is given the target's floor when its ground's height isn't known.
    [Fact]
    public void ATargetsFloorIsGivenToThePlanner()
    {
        var planner = new FloorPlanner();
        var routed = Routed(planner);

        routed.Start(new BeaconTarget(new FieldUnit(FieldKind.Person, 0, 500, 1000, "Testa"), null, 500, Floor: new(500, 900)));
        routed.Tick();

        Assert.Equal((false, new FloorSpan(500, 900)), (planner.FloorKnown, planner.Floor));
    }

    private sealed class FloorPlanner : IRoutePlanner
    {
        public bool? FloorKnown { get; private set; }

        public FloorSpan? Floor { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
        {
            Floor = floor;
            return Plan(mapId, start, target, avoid, floorKnown);
        }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => new(RouteOutcome.Found, [target], "");

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown)
        {
            FloorKnown = floorKnown;
            return Plan(mapId, start, target);
        }
    }

    // #2021: map 143's cells break twice on the way. Across the first break the next area has an edge of its own.
    [Fact]
    public void PastABreakTheNextAreasEdgeIsSaidToo()
    {
        var planner = new BreakPlanner();
        var routed = Routed(planner);
        routed.Start(Person(0, 9000));
        routed.Tick();

        foreach (var z in new[] { 950, 2000, 3950 })
        {
            field.Pose = new FieldPose(0, 0, z, 0);
            now += RouteFollower.RetryMilliseconds;
            routed.Tick();
            now += Beacon.PollMilliseconds;
            routed.Tick();
        }

        Assert.Equal(2, Said().Count(line => line == Beacon.NearestText + "Testa"));
        Assert.Single(Said(), Beacon.PartWayText);
    }

    private sealed class BreakPlanner : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            var edge = new Vector3(0, 0, start.Z < 1500 ? 1000 : 4000);
            return new(RouteOutcome.NoPath, [edge, target], "", edge);
        }
    }

    private sealed class EdgePlanner(Vector3 edge, RouteOutcome outcome = RouteOutcome.Found) : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
            new(outcome, [edge, target], "", edge);
    }

    private Beacon Routed(IRoutePlanner planner) =>
        new(field, cues, announcer, () => now, routes: planner, run: plan => Task.FromResult(plan()));

    private sealed class StubPlanner(RouteOutcome outcome, params Vector3[] corners) : IRoutePlanner
    {
        public int Plans { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            return new(outcome, outcome == RouteOutcome.Found ? corners : [], "");
        }
    }

    private sealed class PoseField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public FieldPose? Pose { get; set; } = new FieldPose(0, 0, 0, 0);

        public bool Throws { get; set; }

        public int FreeRoamReads { get; private set; }

        public int PoseReads { get; private set; }

        public bool InFreeRoam()
        {
            FreeRoamReads++;
            return Throws ? throw new InvalidOperationException("stand-in failure") : Roaming;
        }

        public FieldView? Read() => null;

        public int? Map { get; set; }

        public string? Locks { get; set; }

        public string? PlayerLocks() => Locks;

        public int? MapId() => Map;

        public FieldPose? ReadPose()
        {
            PoseReads++;
            return Pose;
        }
    }
}

/// <summary>A cue player that remembers the tones held on the guidance channel and how often it was silenced.</summary>
internal sealed class RecordingCues : ICuePlayer
{
    private readonly List<HeldTone> held = new(64);

    public IReadOnlyList<HeldTone> Held => held;

    public int Silenced { get; private set; }

    public List<Cue> Played { get; } = [];

    public void Play(Cue cue) => Played.Add(cue);

    public void Play(Cue cue, double pan) => Played.Add(cue);

    public void Hold(ToneChannel channel, HeldTone tone)
    {
        Assert.Equal(ToneChannel.Guidance, channel);
        held.Add(tone);
    }

    public void Silence(ToneChannel channel)
    {
        Assert.Equal(ToneChannel.Guidance, channel);
        Silenced++;
    }
}
