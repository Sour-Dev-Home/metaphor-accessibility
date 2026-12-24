using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The beacon's beep on the farthest corner of its route a straight walk reaches (#2457), through the planner's
/// <see cref="IRoutePlanner.Straight"/>: made-up routes and walks, no game data. With the camera looking along +z, +x is
/// on the screen's left (<see cref="CameraFrame"/>).</summary>
[Trait("Category", "Unit")]
public sealed class BeaconStraightAimTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly NavField field = new();
    private readonly List<string> logged = [];
    private long now = 1000;

    // Ahead 1000, then 1000 to the left, to the target.
    private static readonly Vector3[] LShape = [new(0, 0, 1000), new(1000, 0, 1000)];

    private static BeaconTarget Person(float x, float z) => new(new FieldUnit(FieldKind.Person, x, 0, z, "Testa"), null);

    private Beacon Routed(IRoutePlanner planner) =>
        new(field, cues, announcer, () => now, logged.Add, planner, plan => Task.FromResult(plan()));

    [Fact]
    public void InOpenGroundTheBeepIsOnTheTargetNotTheRoutesCorner()
    {
        var beacon = Routed(new Planner(LShape, (_, _) => true));

        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        Assert.Equal(CameraFrame.Bearing(field.Pose!.Value, 1000, 1000), beacon.Bearing!.Value, 6);
    }

    [Fact]
    public void WithAWallAtTheBendTheBeepIsOnTheBend()
    {
        // Nothing past the bend is in a straight walk from the start.
        var beacon = Routed(new Planner(LShape, (_, to) => to.X < 1));

        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        Assert.Equal(0, beacon.Bearing!.Value, 6);
    }

    [Fact]
    public void LeavingTheRouteWhileClosingInAsksForNoNewRoute()
    {
        var planner = new Planner(LShape, (_, _) => true);
        var beacon = Routed(planner);
        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        // The player's own line to the target, far off the route's first leg.
        for (var step = 1; step <= 8; step++)
        {
            now += 200;
            field.Pose = field.Pose!.Value with { X = step * 100, Z = step * 100 };
            beacon.Tick();
        }

        Assert.Equal(1, planner.Plans);
        Assert.DoesNotContain(logged, line => line.Contains("off path", StringComparison.Ordinal));
    }

    [Fact]
    public void APlannerThatCantTellKeepsTheBeepOnTheRoutesCorner()
    {
        var beacon = Routed(new Planner(LShape, null));

        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        Assert.Equal(0, beacon.Bearing!.Value, 6);
    }

    [Fact]
    public void WithStraightAimOffTheBeepIsOnTheRoutesCornerWhateverTheTestSays()
    {
        var beacon = Routed(new Planner(LShape, (_, _) => true, aim: false));

        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        Assert.Equal(0, beacon.Bearing!.Value, 6);
    }

    // #2498: over ground the walking map leaves out the player walks on toward the target, off the route's first leg.
    [Theory]
    [InlineData(Footing.LeftOut, 2)]
    [InlineData(Footing.Unknown, 4)]
    public void OnLeftOutGroundARouteLeftIsPlannedOnce(Footing under, int plans)
    {
        var planner = new Planner(LShape, null, under: under);
        var beacon = Routed(planner);
        beacon.Start(Person(1000, 1000));
        beacon.Tick();

        for (var step = 1; step <= 7; step++)
        {
            now += 200;
            field.Pose = field.Pose!.Value with { X = step * 100, Z = step * 100 };
            beacon.Tick();
        }

        Assert.Equal(plans, planner.Plans);
    }

    private sealed class Planner(
        Vector3[] corners, Func<Vector3, Vector3, bool>? straight, bool aim = true, Footing under = Footing.Unknown) : IRoutePlanner
    {
        public Footing Under(int? mapId, Vector3 at) => under;

        public bool StraightAim => aim && straight is not null;

        public int Plans { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
        {
            Plans++;
            return new(RouteOutcome.Found, corners, "");
        }

        public bool Straight(int? mapId, Vector3 start, Vector3 goal) => straight?.Invoke(start, goal) ?? false;
    }
}
