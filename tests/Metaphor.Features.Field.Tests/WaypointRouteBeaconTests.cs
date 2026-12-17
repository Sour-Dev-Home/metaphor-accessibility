using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>A waypoint route led by the beacon (#1796, found 2026-12-09 at the bottom of the fort stairs): reaching a
/// point that isn't the route's last says nothing, plays a soft cue and leads on to the next point; only the last says
/// "Reached". The guide and the beacon wired together; made-up fields and points only.</summary>
[Trait("Category", "Unit")]
public sealed class WaypointRouteBeaconTests
{
    private const int Map = 7;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly Standing field = new();
    private readonly Beacon beacon;
    private long now = 1000;

    public WaypointRouteBeaconTests() => beacon = new Beacon(field, cues, announcer, () => now);

    private static ObjectiveGuide Guide(params ObjectiveWaypoint[] waypoints) => new(
        flag => flag is 0x1165 or 0x1166, () => [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")],
        map => map == Map ? (1, 2) : null,
        new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty, waypoints);

    private static ObjectiveWaypoint Point(float z) => new("f_0001_002", 1, 0, z);

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private void WalkTo(float z)
    {
        field.Pose = new FieldPose(0, 10, z, 0);
        now += Beacon.PollMilliseconds;
        beacon.Tick();
    }

    private void Lead(ObjectiveGuide guide)
    {
        field.Pose = new FieldPose(0, 10, 0, 0);
        beacon.Start(guide.Find(Map, field.Pose.Value).Target!);
        beacon.Tick();
    }

    [Fact]
    public void ReachingAnIntermediatePointSaysNothingPlaysTheSoftCueAndLeadsOn()
    {
        Lead(Guide(Point(1000), Point(3000), Point(6000)));

        WalkTo(1000 - 100);

        Assert.True(beacon.Active);
        Assert.Equal(3000, beacon.Target!.Unit.Z);
        Assert.Equal([$"Guiding to {ObjectiveGuide.TargetName}"], Said());
        Assert.Equal([Cue.Mark], cues.Played);
    }

    [Fact]
    public void OnlyTheLastPointOfARouteSaysReached()
    {
        Lead(Guide(Point(1000), Point(3000), Point(6000)));

        WalkTo(900);
        WalkTo(2900);

        Assert.True(beacon.Active);
        Assert.Equal(6000, beacon.Target!.Unit.Z);
        Assert.DoesNotContain(Said(), line => line.StartsWith("Reached", StringComparison.Ordinal));

        WalkTo(5900);

        Assert.False(beacon.Active);
        Assert.Equal($"Reached {ObjectiveGuide.TargetName}", Said().Last());
        Assert.Equal([Cue.Mark, Cue.Mark], cues.Played);
    }

    [Fact]
    public void ALoneWaypointStillSaysReached()
    {
        Lead(Guide(Point(1000)));

        WalkTo(900);

        Assert.False(beacon.Active);
        Assert.Equal($"Reached {ObjectiveGuide.TargetName}", Said().Last());
        Assert.Empty(cues.Played);
    }

    // #2109: two rooms of one map that no ground joins, z below 2000 and above 5000; the game moves the player between.
    private static ObjectiveGuide Rooms() => Guide(
        new("f_0001_002", 1, 0, 1000, Room: new(-100, -100, 100, 2000)),
        new("f_0001_002", 1, 0, 9000, Room: new(-100, 5000, 100, 10000)));

    [Fact]
    public void MovedToAnotherRoomTheBeepLeadsOnThereSayingNothing()
    {
        Lead(Rooms());

        WalkTo(5100);

        Assert.Equal(9000, beacon.Target!.Unit.Z);
        Assert.Equal([$"Guiding to {ObjectiveGuide.TargetName}"], Said());
        Assert.Equal([Cue.Mark], cues.Played);

        WalkTo(8900);

        Assert.False(beacon.Active);
        Assert.Equal($"Reached {ObjectiveGuide.TargetName}", Said().Last());
    }

    [Fact]
    public void TheWayToTheNextRoomIsNeverArrivedAt()
    {
        var guide = Rooms();
        Lead(guide);

        WalkTo(1000);
        WalkTo(1100);

        Assert.True(beacon.Active);
        Assert.Equal(1000, beacon.Target!.Unit.Z);
        Assert.Empty(cues.Played);
        Assert.Null(guide.Find(Map, new FieldPose(0, 10, 1000, 0)).Text);
    }

    [Fact]
    public void ARoomWithTheSameTargetIsNoStep()
    {
        Lead(Guide(
            new("f_0001_002", 1, 0, 9000, Room: new(-100, -100, 100, 2000)),
            new("f_0001_002", 1, 0, 9000, Room: new(-100, 2000, 100, 10000))));

        WalkTo(2500);
        Assert.Empty(cues.Played);

        // The new room's target has taken over: it is the last, so it is arrived at.
        WalkTo(8900);
        Assert.Equal($"Reached {ObjectiveGuide.TargetName}", Said().Last());
    }

    [Fact]
    public void InNoRoomTheBeepKeepsItsTarget()
    {
        Lead(Rooms());

        WalkTo(3000);

        Assert.Equal(1000, beacon.Target!.Unit.Z);
    }

    private sealed class Standing : IFieldReads
    {
        public FieldPose? Pose { get; set; }

        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public string? PlayerLocks() => null;

        public FieldPose? ReadPose() => Pose;
    }
}
