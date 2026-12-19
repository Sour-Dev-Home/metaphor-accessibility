using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field.Tests;

/// <summary>The beacon's heartbeat rumble (#2296): one soft beat at a rate set by the distance band, never continuous,
/// stopping on arrival and when guidance stops. A stand-in field and made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class BeaconHeartbeatTests
{
    private readonly NavField field = new();
    private readonly RecordingRumble rumble;
    private readonly Beacon beacon;
    private long now = 1000;

    public BeaconHeartbeatTests()
    {
        rumble = new RecordingRumble(() => now);
        beacon = new Beacon(
            field, new ChannelCues(), new RecordingAnnouncer(), () => now, heartbeat: new BeaconHeartbeat(rumble));
    }

    private static BeaconTarget Person(float z) => new(new FieldUnit(FieldKind.Person, 0, 0, z, "Testa"), null);

    [Theory]
    [InlineData(0, 600)]
    [InlineData(BeaconHeartbeat.NearDistance, 600)]
    [InlineData(BeaconHeartbeat.NearDistance + 1, 1200)]
    [InlineData(BeaconHeartbeat.MidDistance, 1200)]
    [InlineData(BeaconHeartbeat.MidDistance + 1, 2400)]
    [InlineData(50_000, 2400)]
    public void TheRateRisesByBandAsTheTargetNears(double distance, long gap)
    {
        Assert.Equal(gap, BeaconHeartbeat.IntervalMilliseconds(distance));
        // The bands' edges, as literals so changing them fails here: ten steps, and the nearby list's thirty.
        Assert.Equal((1000d, 3000d), (BeaconHeartbeat.NearDistance, BeaconHeartbeat.MidDistance));
    }

    [Fact]
    public void FarAwayItBeatsSlowlyAndQuickensAsThePlayerCloses()
    {
        beacon.Start(Person(5000));
        TickFor(4800);

        Assert.Equal([1000, 3400, 5800], rumble.Times);
        // Into the near band: the next beat comes the near gap after the last, not the far one.
        field.Pose = new FieldPose(0, 0, 4200, 0);
        TickFor(1800);

        Assert.Equal([1000, 3400, 5800, 6400, 7000, 7600], rumble.Times);
        Assert.All(rumble.Played, pattern => Assert.Same(RumblePatterns.Heartbeat, pattern));
    }

    [Fact]
    public void ItStopsOnArrival()
    {
        beacon.Start(Person(2000));
        TickFor(100);
        field.Pose = new FieldPose(0, 0, (float)(2000 - Beacon.ArrivalDistance + 1), 0);
        TickFor(5000);

        Assert.False(beacon.Active);
        Assert.Single(rumble.Played);
    }

    [Fact]
    public void ItStopsWhenGuidanceStopsAndStartsAfreshOnTheNext()
    {
        beacon.Start(Person(5000));
        TickFor(100);
        beacon.Stop();
        TickFor(1000);

        Assert.Single(rumble.Played);
        beacon.Start(Person(5000));
        TickFor(0);
        // At once, not a far gap after the last guidance's beat.
        Assert.Equal([1000, 2100], rumble.Times);
    }

    [Fact]
    public void ItIsQuietWhileThePauseHoldsOutOfFreeRoam()
    {
        beacon.Start(Person(5000));
        TickFor(100);
        field.Roaming = false;
        TickFor(5000);

        Assert.Single(rumble.Played);
    }

    [Fact]
    public void TheBeatYieldsToTheDropPulses() => Assert.True(RumblePatterns.Heartbeat.Yields);

    // Ticks every poll, as the game's input reads do, through the next span of milliseconds, the first one included.
    private void TickFor(long span)
    {
        var end = now + span;
        for (; now <= end; now += Beacon.PollMilliseconds)
        {
            beacon.Tick();
        }
        now = end;
    }

    private sealed class RecordingRumble(Func<long> clock) : IPadRumble
    {
        public List<RumblePattern> Played { get; } = [];

        public List<long> Times { get; } = [];

        public void Play(RumblePattern pattern)
        {
            Played.Add(pattern);
            Times.Add(clock());
        }
    }
}
