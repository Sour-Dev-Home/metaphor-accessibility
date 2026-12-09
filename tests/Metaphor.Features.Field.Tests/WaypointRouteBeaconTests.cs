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
