using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.shutDoors</c> (#2056, testing): the next door on the beacon's route is said once when the
/// game holds it shut, and nothing is said about one that is open, unread, off the route or past one that is unread.
/// Made-up positions only.</summary>
[Trait("Category", "Unit")]
public sealed class DoorAheadTests
{
    private static readonly DoorState Shut = new(0, 0, false);
    private static readonly DoorState Locked = new(0, DoorState.FoundLocked, false);
    private static readonly DoorState Open = new(3, 0, false);

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingAnnouncer guidance = new();
    private readonly DoorField field = new();
    private readonly Beacon beacon;
    private readonly DoorAhead doors;
    private readonly List<string> log = [];
    private bool on = true;
    private RouteOutcome outcome = RouteOutcome.Found;
    private RouteCrossing[] crossings = [];
    private bool waits = true;
    private long now = 1000;

    public DoorAheadTests()
    {
        beacon = new Beacon(field, new RecordingCues(), guidance, () => now, routes: new BendPlanner(() => outcome, () => crossings),
            run: plan => Task.FromResult(plan()));
        doors = new DoorAhead(field, announcer, () => now, () => on, log.Add,
            new GateWaits(GateWaitsTests.Data, _ => false, () => waits, () => true));
    }

    // The route goes 600 north, then 2,000 east; its target is at the end.
    private void Guide() => beacon.Start(new BeaconTarget(new FieldUnit(FieldKind.Person, 2000, 0, 600, "Testa"), null));

    private static FieldUnit Door(float x, float z, DoorState? state, float y = 0) =>
        new(FieldKind.Door, x, y, z, Id: "door-1", Door: state);

    private string[] Hear(params FieldUnit[] units)
    {
        field.Units = units;
        var before = announcer.Said.Count;
        now += DoorAhead.CheckIntervalMilliseconds;
        beacon.Tick();
        doors.Check(beacon);
        return [.. announcer.Said.Skip(before).Select(line => line.Text)];
    }

    [Fact]
    public void AShutDoorOnTheRouteIsSaidOnce()
    {
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(40, 300, Shut)));
        Assert.Empty(Hear(Door(40, 300, Shut)));
        Assert.Equal("door ahead id=door-1 along=300 off=40 motion=0 lock=0 prompt=0", Assert.Single(log));
    }

    [Fact]
    public void ADoorPastTheRoutesBendIsFound()
    {
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(300, 600, Shut)));
    }

    // #2054: the leg over a break is not walked, so a door along or past it is not ahead until the player has landed.
    [Fact]
    public void ADoorPastAnActionCrossingIsSaidOnlyOnceThePlayerIsOver()
    {
        crossings = [new(0, 150)];
        Guide();

        Assert.Empty(Hear(Door(300, 600, Shut)));
        field.Pose = new(0, 0, 600, 0);
        Assert.Empty(Hear(Door(300, 600, Shut)));
        Assert.Equal(["Shut door ahead"], Hear(Door(0, 550, Shut)));

        field.Pose = new(1850, 0, 600, 0);
        Assert.Equal(["Shut door ahead"], Hear(Door(1880, 600, Shut)));
    }

    [Fact]
    public void OneTheGameMarksLockedIsSaidSoAndAgainWhenItBecomesSo()
    {
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Shut)));
        Assert.Equal(["Shut door ahead, marked locked"], Hear(Door(0, 300, Locked)));
        Assert.Empty(Hear(Door(0, 300, Locked)));
    }

    public static TheoryData<int?> Unknown => new() { null, -1, 900 };

    [Theory]
    [MemberData(nameof(Unknown))]
    public void ADoorWithNoKnownStateIsNeverSaidAndHidesWhatIsPastIt(int? motion)
    {
        Guide();

        Assert.Empty(Hear(Door(0, 300, new DoorState(motion, DoorState.FoundLocked, null))));
        Assert.Empty(Hear(Door(0, 300, null)));
        Assert.Empty(Hear(Door(0, 300, null), Door(0, 500, Shut)));
    }

    [Fact]
    public void AnOpenDoorIsPassedOverForTheShutOneBehindIt()
    {
        Guide();

        Assert.Empty(Hear(Door(0, 300, Open)));
        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Open), Door(0, 500, Shut)));
    }

    [Fact]
    public void ADoorSeenOpenIsSaidAgainWhenItShuts()
    {
        Guide();
        Hear(Door(0, 300, Shut));

        Assert.Empty(Hear(Door(0, 300, Open)));
        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Shut)));
    }

    [Fact]
    public void ADoorOffTheRouteOnAnotherFloorTooFarOrBehindIsNotSaid()
    {
        Guide();

        Assert.Empty(Hear(Door(150, 300, Shut), Door(0, 300, Shut, y: 400), Door(700, 600, Shut), Door(0, -200, Shut)));
    }

    // The guidance names a door it leads to, not that it is shut.
    [Fact]
    public void ATargetThatIsAShutDoorIsSaid()
    {
        beacon.Start(new BeaconTarget(Door(2000, 600, Shut), null));
        Assert.Empty(Hear(Door(2000, 600, Shut)));
        field.Pose = new(0, 0, 600, 0);
        Assert.Empty(Hear(Door(2000, 600, Shut)));
        field.Pose = new(1500, 0, 600, 0);

        Assert.Equal(["Shut door ahead"], Hear(Door(2000, 600, Shut)));
    }

    [Fact]
    public void ADoorBesideATargetThatIsNotADoorIsNotSaid()
    {
        Guide();
        Assert.Empty(Hear(Door(2050, 600, Shut)));
        field.Pose = new(0, 0, 600, 0);
        Assert.Empty(Hear(Door(2050, 600, Shut)));
        field.Pose = new(1500, 0, 600, 0);

        Assert.Empty(Hear(Door(2050, 600, Shut)));
    }

    [Fact]
    public void CarryingOnAfterAnInterruptionDoesNotSayItAgain()
    {
        Guide();
        Hear(Door(0, 300, Shut));
        field.Roaming = false;
        Assert.Empty(Hear(Door(0, 300, Shut)));
        field.Roaming = true;
        Assert.Empty(Hear(Door(0, 300, Shut)));
        now += Beacon.FreeRoamSettleMilliseconds;

        Assert.Empty(Hear(Door(0, 300, Shut)));
    }

    // The made-up door at z 100 of map 7 waits for the switch 12 steps north (GateWaitsTests).
    [Fact]
    public void WhatTheDoorWaitsForIsSaidInTheSameLine()
    {
        Guide();

        Assert.Equal(["Shut door ahead. Waits for a switch, 12 steps north"], Hear(Door(0, 100, Shut)));
        Assert.Equal(["Shut door ahead, marked locked. Waits for a switch, 12 steps north"],
            Hear(Door(0, 100, Locked)));
        Assert.Empty(Hear(Door(0, 100, Locked)));
    }

    [Fact]
    public void WithWhatDoorsWaitForOffOnlyTheDoorIsSaid()
    {
        waits = false;
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(0, 100, Shut)));
    }

    [Fact]
    public void ADoorThatWaitsButHasNoKnownStateOrIsOpenSaysNothing()
    {
        Guide();

        Assert.Empty(Hear(Door(0, 100, null)));
        Assert.Empty(Hear(Door(0, 100, new DoorState(null, DoorState.FoundLocked, null))));
        Assert.Empty(Hear(Door(0, 100, Open)));
    }

    [Fact]
    public void EachStartSaysItOnceMoreAndNotOnceTheDoorIsOpen()
    {
        Guide();
        Hear(Door(0, 300, Shut));
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Shut)));
        Assert.Empty(Hear(Door(0, 300, Shut)));
        Assert.Empty(Hear(Door(0, 300, Open)));
        Guide();
        Assert.Empty(Hear(Door(0, 300, Open)));
    }

    [Fact]
    public void WithNoRouteNothingIsSaid()
    {
        outcome = RouteOutcome.NoPath;
        Guide();

        Assert.Empty(Hear(Door(0, 300, Shut)));
    }

    [Fact]
    public void IdleOffOrOutOfFreeRoamNothingIsSaidOrRead()
    {
        Assert.Empty(Hear(Door(0, 300, Shut)));
        Guide();
        on = false;
        Assert.Empty(Hear(Door(0, 300, Shut)));
        on = true;
        field.Roaming = false;
        Assert.Empty(Hear(Door(0, 300, Shut)));

        Assert.Equal(0, field.Reads);
    }

    [Fact]
    public void AfterTheGuidanceEndsWhatWasSaidIsForgotten()
    {
        Guide();
        Hear(Door(0, 300, Shut));
        beacon.Stop();
        Hear(Door(0, 300, Shut));
        Guide();

        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Shut)));
    }

    [Fact]
    public void OnAnotherMapWhatWasSaidIsForgotten()
    {
        Guide();
        Hear(Door(0, 300, Shut));
        field.Map = 8;

        Assert.Equal(["Shut door ahead"], Hear(Door(0, 300, Shut)));
    }

    [Fact]
    public void ReadsAreSpacedAndAFailedOneSaysNothing()
    {
        Guide();
        Hear(Door(0, 300, Open));
        doors.Check(beacon);
        Assert.Equal(1, field.Reads);

        field.Throws = true;
        Assert.Empty(Hear(Door(0, 300, Shut)));
    }

    [Fact]
    public void TheFieldControlsLookAlongTheirOwnGuidancesRoute()
    {
        var controls = new FieldControls(
            () => FieldBindings.Default, _ => true, field, new FieldPlace(new TextCleaner(TextCleanerRules.None)), guidance,
            new RecordingCues(), () => now, routes: new BendPlanner(() => outcome),
            routeRun: plan => Task.FromResult(plan()), doors: doors);
        field.Units = [Door(0, 300, Shut)];
        controls.GuideTo(new BeaconTarget(new FieldUnit(FieldKind.Person, 2000, 0, 600, "Testa"), null));
        controls.Keys([]);
        now += DoorAhead.CheckIntervalMilliseconds;
        controls.Keys([]);

        Assert.Equal(new Announcement("Shut door ahead", Interrupt: false), Assert.Single(announcer.Said));
    }

    [Fact]
    public void TheLogHasEachDoorsStateOncePerChangeAndAgainOnAnotherMap()
    {
        var watched = new DoorStateLog(field, log.Add);
        field.Units = [Door(5, 300, Shut), new FieldUnit(FieldKind.Chest, 0, 0, 0)];
        watched.Read();
        watched.Read();
        field.Units = [Door(5, 300, Open)];
        Assert.Same(field.Units, watched.Read()!.Units);
        field.Map = 8;
        watched.Read();

        Assert.Equal(
            [
                "door state map=7 id=door-1 at=(5,0,300) motion=0 lock=0 prompt=0",
                "door state map=7 id=door-1 at=(5,0,300) motion=3 lock=0 prompt=0",
                "door state map=8 id=door-1 at=(5,0,300) motion=3 lock=0 prompt=0",
            ], log);
    }

    private sealed class BendPlanner(Func<RouteOutcome> outcome, Func<RouteCrossing[]>? crossings = null) : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
            new(outcome(), outcome() == RouteOutcome.Found ? [new(0, 0, 600), new(2000, 0, 600)] : [], "")
            {
                Crossings = crossings?.Invoke() ?? [],
            };
    }

    private sealed class DoorField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool Throws { get; set; }

        public int? Map { get; set; } = 7;

        public int Reads { get; private set; }

        public FieldPose Pose { get; set; } = new(0, 0, 0, 0);

        public IReadOnlyList<FieldUnit> Units { get; set; } = [];

        public bool InFreeRoam() => Roaming;

        public FieldView? Read()
        {
            Reads++;
            return Throws ? throw new InvalidOperationException("stand-in failure")
                : new FieldView(Pose.X, Pose.Y, Pose.Z, 0, Units, MapId: Map);
        }

        public int? MapId() => Map;

        public FieldPose? ReadPose() => Pose;
    }
}
