using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>Auto-walk with no controller (#1502): with no pad read made lately it sends the game's movement keys toward
/// the beep, a key the player holds winning; with keyboard walk off it says it needs a controller instead.</summary>
[Trait("Category", "Unit")]
public sealed class AutoWalkKeyboardTests
{
    private const int KeyH = 0x48;
    private const int W = 0x57;
    private const int A = 0x41;
    private const int D = 0x44;

    private readonly WalkField field = new();
    private readonly RecordingAnnouncer announcer = new();
    private double? aim = Math.PI / 2;
    private bool keyboardWalk = true;
    private long now = 10_000;
    private readonly AutoWalk walk;

    public AutoWalkKeyboardTests()
    {
        walk = new AutoWalk(
            field, () => aim, announcer, () => true, () => new WalkBindings(KeyH, 0x0400, 0x1000),
            () => now, () => keyboardWalk ? MoveKeys.Default : null);
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Start()
    {
        walk.Keys([KeyH]);
        walk.Keys([]);
    }

    [Fact]
    public void WithNoPadItSendsTheMovementKeysTowardTheBeep()
    {
        Start();

        Assert.Equal(["Auto-walk on"], Said());
        Assert.Equal([A], walk.Sent([]));
        aim = -Math.PI / 4;
        Assert.Equal([W, D], walk.Sent([]));
    }

    [Fact]
    public void WithAPadReadMadeLatelyItSendsNoKey()
    {
        walk.Pad(0, 0, made: true);
        Start();

        Assert.True(walk.Walking);
        Assert.Empty(walk.Sent([]));
    }

    [Fact]
    public void APadNotReadForAWhileCountsAsNone()
    {
        walk.Pad(0, 0, made: true);
        Start();
        now += 1_000;

        Assert.Equal([A], walk.Sent([]));
    }

    [Fact]
    public void AMovementKeyThePlayerHoldsWins()
    {
        walk.Keys([D]);
        walk.Keys([D, KeyH]);
        walk.Keys([D]);

        Assert.True(walk.Walking);
        Assert.Empty(walk.Sent([D]));
        Assert.Equal([A], walk.Sent([]));
    }

    [Fact]
    public void WithKeyboardWalkOffAndNoPadItSaysItNeedsAController()
    {
        keyboardWalk = false;
        Start();

        Assert.Equal([AutoWalk.NeedsControllerText], Said());
        Assert.False(walk.Walking);
        Assert.Empty(walk.Sent([]));
    }

    [Fact]
    public void WithKeyboardWalkOffAPadStillWalks()
    {
        keyboardWalk = false;
        walk.Pad(0, 0, made: true);
        Start();

        Assert.Equal(["Auto-walk on"], Said());
    }

    [Fact]
    public void TheBeepEndingStopsTheKeys()
    {
        Start();
        aim = null;

        Assert.Empty(walk.Sent([]));
        aim = 0;
        Assert.Empty(walk.Sent([]));
        Assert.False(walk.Walking);
    }

    [Fact]
    public void LeavingFreeRoamStopsTheKeys()
    {
        Start();
        field.Roaming = false;

        Assert.Empty(walk.Sent([]));
        Assert.False(walk.Walking);
    }

    [Fact]
    public void ANewMapStopsTheKeys()
    {
        Start();
        field.Map = 2;

        Assert.Empty(walk.Sent([]));
        Assert.False(walk.Walking);
    }

    [Fact]
    public void ThePadGoingWithKeyboardWalkOffStopsIt()
    {
        keyboardWalk = false;
        walk.Pad(0, 0, made: true);
        Start();
        now += 1_000;

        Assert.Empty(walk.Sent([]));
        Assert.False(walk.Walking);
        Assert.Equal(["Auto-walk on", "Auto-walk off"], Said());
    }

    [Fact]
    public void NotWalkingItSendsNothing() => Assert.Empty(walk.Sent([]));

    private sealed class WalkField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 1;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => null;
    }
}
