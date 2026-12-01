namespace Metaphor.Features.Field.Tests;

/// <summary>The testing setting <c>field.lockPause</c> (#702): on, free roam also ends while the player's input-lock word
/// is non-zero, which the 2026-11-29 to 2026-12-01 logs show held through the 371-to-372 door while the idle scene still
/// read as free roam; off, free roam is what the scene says.</summary>
[Trait("Category", "Unit")]
public sealed class InputLockGateTests
{
    [Fact]
    public void OnALockEndsFreeRoamAndGatesClose()
    {
        var gate = new InputLockGate(new LockField(freeRoam: true, locked: true), () => true);

        Assert.False(gate.InFreeRoam());
        Assert.False(new FreeRoamGate(gate).Open());
    }

    [Fact]
    public void OnWithNoLockFreeRoamStands()
    {
        Assert.True(new InputLockGate(new LockField(true, false), () => true).InFreeRoam());
    }

    [Fact]
    public void OffTheLockIsNeverReadAndFreeRoamIsTheScenes()
    {
        var inner = new LockField(true, true);

        Assert.True(new InputLockGate(inner, () => false).InFreeRoam());
        Assert.Equal(0, inner.LockReads);
    }

    [Fact]
    public void ASceneOutsideFreeRoamStaysOutsideWithoutReadingTheLock()
    {
        var inner = new LockField(false, false);

        Assert.False(new InputLockGate(inner, () => true).InFreeRoam());
        Assert.Equal(0, inner.LockReads);
    }

    [Fact]
    public void TheOtherReadsPassThrough()
    {
        var gate = new InputLockGate(new LockField(true, false), () => true);

        Assert.Equal(5, gate.MapId());
        Assert.Null(gate.Read());
        Assert.Null(gate.ReadPose());
    }

    private sealed class LockField(bool freeRoam, bool locked) : IFieldReads
    {
        public int LockReads { get; private set; }

        public bool InFreeRoam() => freeRoam;

        public bool InputLocked()
        {
            LockReads++;
            return locked;
        }

        public FieldView? Read() => null;

        public int? MapId() => 5;

        public FieldPose? ReadPose() => null;
    }
}
