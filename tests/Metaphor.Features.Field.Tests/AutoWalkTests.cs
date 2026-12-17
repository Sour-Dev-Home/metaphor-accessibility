using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>Auto-walk (#184): it pushes only the game's left stick toward the guidance beep's aim, never a button and
/// never the position, and stops on any input of the player's, on leaving free roam, on a new map and when the beep
/// ends.</summary>
[Trait("Category", "Unit")]
public sealed class AutoWalkTests
{
    private const int LB = 0x0400;
    private const int Y = 0x1000;
    private const int A = 0x4000;
    private const int KeyH = 0x48;
    private const int KeyW = 0x57;

    private readonly WalkField field = new();
    private readonly RecordingAnnouncer announcer = new();
    private double? aim = 0;
    private bool enabled = true;
    private readonly AutoWalk walk;
    private readonly List<string> notes = [];

    public AutoWalkTests()
    {
        walk = new AutoWalk(
            field, () => aim, announcer, () => enabled, () => new WalkBindings(KeyH, LB, Y), () => Environment.TickCount64,
            note: notes.Add);
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    private PadSticks Read() => walk.Sticks(0, 0, PadSticks.Rest);

    // With a pad connected, its reads made (#1502).
    private void Start()
    {
        walk.Pad(0, 0, made: true);
        walk.Keys([KeyH]);
        walk.Keys([]);
    }

    [Theory]
    [InlineData(0, 128, 1)]
    [InlineData(Math.PI / 2, 1, 128)]
    [InlineData(-Math.PI / 2, 255, 128)]
    [InlineData(Math.PI, 128, 255)]
    public void ItPushesTheLeftStickTowardTheBeepsAim(double bearing, int x, int y)
    {
        aim = bearing;
        Start();

        Assert.Equal(PadSticks.Rest with { LeftX = x, LeftY = y }, Read());
        Assert.Equal(["Auto-walk on"], Said());
        Assert.True(walk.Walking);
    }

    [Fact]
    public void WithoutGuidanceItSaysSoAndDoesNothing()
    {
        aim = null;
        Start();

        Assert.Equal([AutoWalk.NoTargetText], Said());
        Assert.Equal(PadSticks.Rest, Read());
    }

    // #1755, by ear 2026-12-08: it kept pushing into an object. The follower's stuck test is 3 s with under 20 units
    // moved (RouteFollower.StuckMilliseconds, ProgressDistance); the first stall plans around the spot ahead, the
    // second stops and says so.
    private (AutoWalk Walk, List<System.Numerics.Vector3> Avoided) Stalled(Func<long> clock)
    {
        List<System.Numerics.Vector3> avoided = [];
        var stalled = new AutoWalk(
            field, () => aim, announcer, () => enabled, () => new WalkBindings(KeyH, LB, Y), clock: clock,
            guiding: () => true, avoid: avoided.Add);
        field.Pose = new FieldPose(100, 0, 200, 0, 0);
        aim = 0;
        stalled.Pad(0, 0, made: true);
        stalled.Keys([KeyH]);
        stalled.Keys([]);
        return (stalled, avoided);
    }

    [Fact]
    public void StandingStillForThreeSecondsPlansTheRouteAgainAroundTheSpotAheadAndWalksOn()
    {
        long now = 1000;
        var (stalled, avoided) = Stalled(() => now);
        stalled.Sticks(0, 0, PadSticks.Rest);

        now += RouteFollower.StuckMilliseconds - 1;
        stalled.Sticks(0, 0, PadSticks.Rest);
        Assert.Empty(avoided);

        now += 1;
        var sticks = stalled.Sticks(0, 0, PadSticks.Rest);

        // Ahead of the camera facing 0 is +Z: the spot is AvoidAheadUnits up it.
        Assert.Equal(new System.Numerics.Vector3(100, 0, 200 + (float)AutoWalk.AvoidAheadUnits), Assert.Single(avoided));
        Assert.True(stalled.Walking);
        Assert.NotEqual(PadSticks.Rest, sticks);
        Assert.Equal(["Auto-walk on"], Said());
    }

    [Fact]
    public void StillStuckAfterThatItStopsAndSaysSo()
    {
        long now = 1000;
        var (stalled, avoided) = Stalled(() => now);
        stalled.Sticks(0, 0, PadSticks.Rest);
        now += RouteFollower.StuckMilliseconds;
        stalled.Sticks(0, 0, PadSticks.Rest);

        now += RouteFollower.StuckMilliseconds;
        var sticks = stalled.Sticks(0, 0, PadSticks.Rest);

        Assert.False(stalled.Walking);
        Assert.Single(avoided);
        Assert.Equal(PadSticks.Rest, sticks);
        Assert.Equal(["Auto-walk on", AutoWalk.StuckText], Said());
        Assert.Equal("Auto-walk stuck", AutoWalk.StuckText);
    }

    [Fact]
    public void StandingStillWhileTheBeepHasNoBearingIsNoStall()
    {
        long now = 1000;
        var (stalled, avoided) = Stalled(() => now);
        aim = null;
        stalled.Sticks(0, 0, PadSticks.Rest);
        now += 10 * RouteFollower.StuckMilliseconds;
        stalled.Sticks(0, 0, PadSticks.Rest);

        aim = 0;
        stalled.Sticks(0, 0, PadSticks.Rest);

        Assert.Empty(avoided);
        Assert.True(stalled.Walking);
    }

    [Fact]
    public void MovingOnAfterThePlanKeepsAnotherStallAFreshFirstOne()
    {
        long now = 1000;
        var (stalled, avoided) = Stalled(() => now);
        stalled.Sticks(0, 0, PadSticks.Rest);
        now += RouteFollower.StuckMilliseconds;
        stalled.Sticks(0, 0, PadSticks.Rest);

        field.Pose = new FieldPose(100, 0, 200 + (float)RouteFollower.ProgressDistance, 0, 0);
        stalled.Sticks(0, 0, PadSticks.Rest);
        now += RouteFollower.StuckMilliseconds;
        stalled.Sticks(0, 0, PadSticks.Rest);

        Assert.Equal(2, avoided.Count);
        Assert.True(stalled.Walking);
    }

    [Fact]
    public void ThePadChordStartsItAndItsButtonIsHidden()
    {
        Assert.Equal(LB, walk.Pad(0, LB | Y, made: true));

        Assert.True(walk.Walking);
        Assert.Equal(LB, walk.Pad(0, LB | Y, made: true));
        Assert.True(walk.Walking);
    }

    [Fact]
    public void ItNeverPressesAButton()
    {
        Start();

        Assert.Equal(0, walk.Pad(0, 0, made: true));
        Assert.Equal(PadSticks.Rest.RightX, Read().RightX);
    }

    [Fact]
    public void AButtonThePlayerPressesStopsItAndReachesTheGame()
    {
        Start();

        Assert.Equal(A, walk.Pad(0, A, made: true));

        Assert.False(walk.Walking);
        Assert.Equal(["Auto-walk on", "Auto-walk off"], Said());
        Assert.Equal(PadSticks.Rest, Read());
    }

    [Fact]
    public void AKeyThePlayerPressesStopsIt()
    {
        Start();

        Assert.Equal([KeyW], walk.Keys([KeyW]));

        Assert.False(walk.Walking);
    }

    [Fact]
    public void AStickThePlayerPushesStopsItAndReachesTheGame()
    {
        Start();
        var pushed = PadSticks.Rest with { LeftX = 200 };

        Assert.Equal(pushed, walk.Sticks(0, 0, pushed));

        Assert.False(walk.Walking);
        Assert.Equal("Auto-walk off", Said()[^1]);
    }

    // #2132, by ear 2026-12-17 (recording-mark-2): after a scene line stopped it the player walked on with the stick,
    // and the chord pressed with the stick still pushed started it and the same frame's stick read stopped it again.
    [Fact]
    public void TheChordPressedWithTheStickAlreadyPushedWalksOn()
    {
        var held = PadSticks.Rest with { LeftX = 104, LeftY = 1 };
        walk.Pad(0, LB, made: true);
        walk.Sticks(0, LB, held);

        walk.Pad(0, LB | Y, made: true);
        var handed = walk.Sticks(0, LB | Y, held);

        Assert.True(walk.Walking);
        Assert.Equal(["Auto-walk on"], Said());
        Assert.Equal(held with { LeftX = 128 }, handed);
    }

    [Fact]
    public void AStickHeldAtTheStartLetGoAndPushedAgainStopsIt()
    {
        var held = PadSticks.Rest with { LeftX = 104, LeftY = 1 };
        walk.Sticks(0, LB, held);
        walk.Pad(0, LB | Y, made: true);
        walk.Sticks(0, LB | Y, held);
        walk.Sticks(0, 0, PadSticks.Rest);

        walk.Sticks(0, 0, held);

        Assert.False(walk.Walking);
        Assert.Equal(["Auto-walk on", "Auto-walk off"], Said());
    }

    // #2147, maintainer 2026-12-17: the player turns the camera while it walks. The beep's bearing is from the
    // camera's heading, so as the camera turns the walk steers by the new bearing.
    [Fact]
    public void TheRightStickTurnsTheCameraWhileItWalksOn()
    {
        aim = Math.PI / 2;
        Start();
        var turning = PadSticks.Rest with { RightX = 255, RightY = 126 };

        var handed = walk.Sticks(0, 0, turning);
        aim = 0;
        var turned = walk.Sticks(0, 0, turning);

        Assert.True(walk.Walking);
        Assert.Equal(turning with { LeftX = 1, LeftY = 128 }, handed);
        Assert.Equal(turning with { LeftX = 128, LeftY = 1 }, turned);
        Assert.Equal(["Auto-walk on"], Said());
        Assert.Empty(notes);
    }

    [Fact]
    public void TheLeftStickPushedWhileTheCameraTurnsStopsIt()
    {
        Start();

        walk.Sticks(0, 0, PadSticks.Rest with { RightX = 255, LeftY = 255 });

        Assert.False(walk.Walking);
        Assert.Equal(["auto-walk off: left stick pushed (128, 255)"], notes);
    }

    [Fact]
    public void EachStopIsNotedWithItsReason()
    {
        Start();
        walk.Sticks(0, 0, PadSticks.Rest with { LeftX = 200 });
        Start();
        field.Roaming = false;
        Read();
        field.Roaming = true;
        Start();
        Start();

        Assert.Equal(["auto-walk off: left stick pushed (200, 128)", "auto-walk off: free roam ended", "auto-walk off: walk key"],
            notes);
    }

    // #2147: the log said "stick pushed" alone, so a camera push read as the walking stick's spring-back.
    [Fact]
    public void AStickStopIsNotedWithWhichStickAndItsValues()
    {
        Start();
        walk.Sticks(0, 0, PadSticks.Rest with { LeftX = 157, LeftY = 135 });

        Assert.Equal(["auto-walk off: left stick pushed (157, 135)"], notes);
    }

    [Fact]
    public void TheWalkKeyAgainStopsIt()
    {
        Start();
        Start();

        Assert.False(walk.Walking);
        Assert.Equal(["Auto-walk on", "Auto-walk off"], Said());
    }

    [Fact]
    public void LeavingFreeRoamStopsItSilently()
    {
        Start();
        field.Roaming = false;

        Assert.Equal(PadSticks.Rest, Read());
        field.Roaming = true;
        Assert.Equal(PadSticks.Rest, Read());
        Assert.Equal(["Auto-walk on"], Said());
    }

    [Fact]
    public void ANewMapStopsIt()
    {
        Start();
        field.Map = 2;

        Assert.Equal(PadSticks.Rest, Read());
        Assert.False(walk.Walking);
    }

    [Fact]
    public void TheBeepEndingStopsIt()
    {
        Start();
        aim = null;

        Assert.Equal(PadSticks.Rest, Read());
        aim = 0;
        Assert.Equal(PadSticks.Rest, Read());
    }

    [Fact]
    public void TurnedOffItTakesNoKey()
    {
        enabled = false;

        Assert.Equal([KeyH], walk.Keys([KeyH]));
        Assert.False(walk.Walking);
    }

    // #184 (2026-12-07): the start asks for guidance, which says its own line, and walks while it guides.
    private bool guiding;

    private AutoWalk Starting(WalkStart answer) => new(
        field, () => aim, announcer, () => enabled, () => new WalkBindings(KeyH, LB, Y), () => Environment.TickCount64,
        start: () =>
        {
            guiding = answer.Guiding;
            return answer;
        },
        guiding: () => guiding);

    [Fact]
    public void AStartThatGuidesWalksSayingOnlyItsLine()
    {
        aim = null;
        var started = Starting(new(true, null));
        started.Pad(0, 0, made: true);
        started.Keys([KeyH]);

        Assert.True(started.Walking);
        Assert.Empty(Said());
        Assert.Equal(PadSticks.Rest, started.Sticks(0, 0, PadSticks.Rest));
        aim = 0;
        Assert.Equal(PadSticks.Rest with { LeftX = 128, LeftY = 1 }, started.Sticks(0, 0, PadSticks.Rest));
    }

    [Fact]
    public void AStartThatCantGuideSaysWhyAndDoesNotWalk()
    {
        var started = Starting(new(false, AutoWalk.NoTargetText));
        started.Pad(0, 0, made: true);
        started.Keys([KeyH]);

        Assert.False(started.Walking);
        Assert.Equal([AutoWalk.NoTargetText], Said());
    }

    [Fact]
    public void GuidanceEndingStillStopsItSilently()
    {
        var started = Starting(new(true, "Walking to Testa"));
        started.Pad(0, 0, made: true);
        started.Keys([KeyH]);
        guiding = false;

        Assert.Equal(PadSticks.Rest, started.Sticks(0, 0, PadSticks.Rest));
        Assert.False(started.Walking);
        Assert.Equal(["Walking to Testa"], Said());
    }

    private sealed class WalkField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 1;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? Pose { get; set; }

        public FieldPose? ReadPose() => Pose;
    }
}
