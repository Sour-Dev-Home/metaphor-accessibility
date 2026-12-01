namespace Metaphor.Core.Tests;

/// <summary>What the nearby list's log record adds for a field enemy (#649, #696): its controller's current and
/// requested AI state and its HP, read from made-up memory.</summary>
[Trait("Category", "Unit")]
public sealed class FieldEnemyStateTests
{
    private const long Enemy = 0x1000;
    private const long Controller = 0x8000;
    private const long Stats = 0x9000;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Enemy + FieldEnemyState.ControllerOffset] = Controller,
        [Enemy + FieldEnemyState.StatsOffset] = Stats,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        // Current state 8 in the low half; the requested 30 and its pending flag 1 four bytes on.
        [Controller + FieldEnemyState.CurrentStateOffset] = 0x7777_0008,
        [Controller + FieldEnemyState.RequestedStateOffset] = 0x0001_001e,
        [Stats + FieldEnemyState.HpOffset] = 42,
    };

    private string Describe() =>
        FieldEnemyState.Describe(Enemy, address => pointers.TryGetValue(address, out var p) ? p : null,
            address => ints.TryGetValue(address, out var i) ? i : null);

    private (int? State, int? Requested) Ai() =>
        FieldEnemyState.Ai(Enemy, address => pointers.TryGetValue(address, out var p) ? p : null,
            address => ints.TryGetValue(address, out var i) ? i : null);

    [Fact]
    public void ItSaysTheCurrentStateTheRequestedOneAndTheHp() =>
        Assert.Equal("aiState=8 aiNext=30 aiPending=1 hp=42", Describe());

    [Fact]
    public void ANullControllerLeavesTheStatesUnknown()
    {
        pointers[Enemy + FieldEnemyState.ControllerOffset] = 0;
        Assert.Equal("aiState=? aiNext=? aiPending=? hp=42", Describe());
    }

    [Fact]
    public void AnUnreadableStatsBlockLeavesTheHpUnknown()
    {
        pointers.Remove(Enemy + FieldEnemyState.StatsOffset);
        Assert.Equal("aiState=8 aiNext=30 aiPending=1 hp=?", Describe());
    }

    [Fact]
    public void ItsAiIsTheCurrentStateAndTheRequestOnlyWhilePending()
    {
        Assert.Equal((8, 30), Ai());
        ints[Controller + FieldEnemyState.RequestedStateOffset] = 0x0000_001e;
        Assert.Equal((8, (int?)null), Ai());
        pointers[Enemy + FieldEnemyState.ControllerOffset] = 0;
        Assert.Equal(((int?)null, (int?)null), Ai());
    }

    // Zone 1 as logged on 2026-11-30 (#693): origin, forward, axis, then radius 1700 and half-angle 3π/8.
    private static byte[] Zone(float radius = 1700, float angle = 1.1781f)
    {
        var zone = new byte[FieldEnemyState.SightZoneLength];
        float[] values = [100, 20, -300, 0, -0.6f, 0, 0.8f, 0, 0, 1, 0, 0, radius, angle];
        for (var i = 0; i < values.Length; i++)
        {
            BitConverter.TryWriteBytes(zone.AsSpan(i * 4), values[i]);
        }
        return zone;
    }

    private EnemySight? Sight(byte[]? zone) =>
        FieldEnemyState.Sight(Enemy, address => pointers.TryGetValue(address, out var p) ? p : null,
            (address, into) =>
            {
                if (zone is null || address != Controller + FieldEnemyState.SightZoneOffset)
                {
                    return false;
                }
                zone.CopyTo(into, 0);
                return true;
            });

    [Fact]
    public void ItsSightIsZoneOnesOriginForwardRadiusAndHalfAngle()
    {
        var sight = Sight(Zone())!.Value;

        Assert.Equal((100f, 20f, -300f), (sight.X, sight.Y, sight.Z));
        Assert.Equal((-0.6f, 0.8f), (sight.ForwardX, sight.ForwardZ));
        Assert.Equal(1700f, sight.Radius);
        Assert.Equal(1.1781f, sight.HalfAngle);
    }

    [Fact]
    public void AnUnreadOrEmptyZoneOrNoControllerGivesNoSight()
    {
        Assert.Null(Sight(null));
        Assert.Null(Sight(Zone(radius: 0)));
        pointers[Enemy + FieldEnemyState.ControllerOffset] = 0;
        Assert.Null(Sight(Zone()));
    }

    [Fact]
    public void ItThrowsOnAMissingReader() =>
        Assert.Throws<ArgumentNullException>(() => FieldEnemyState.Describe(Enemy, null!, _ => 0));
}
