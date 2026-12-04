namespace Metaphor.Features.Field.Tests;

/// <summary>#1446: while the mod's settings menu is open in the field and asks for quiet, free roam reads as ended, so the
/// gate every field sound goes through (#702) closes; it opens again on every way the quiet stops. The gate holds no
/// state, so there is nothing to leave muted.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsMenuQuietGateTests
{
    private bool quiet;
    private bool freeRoam = true;
    private Exception? readFails;

    private FreeRoamGate Gate() => new(new SettingsMenuQuietGate(new Field(() => freeRoam), () =>
    {
        if (readFails is not null)
        {
            throw readFails;
        }
        return quiet;
    }));

    [Fact]
    public void WhileQuietTheFieldSoundsGateIsShut()
    {
        var gate = Gate();
        Assert.True(gate.Open());

        quiet = true;

        Assert.False(gate.Open());
    }

    [Fact]
    public void TheSoundsComeBackWhenTheMenuCloses()
    {
        var gate = Gate();
        quiet = true;
        Assert.False(gate.Open());

        quiet = false;

        Assert.True(gate.Open());
    }

    [Fact]
    public void LeavingFreeRoamKeepsItShutAndTheSoundsComeBackOnlyWithFreeRoam()
    {
        var gate = Gate();
        quiet = true;
        freeRoam = false;
        Assert.False(gate.Open());

        quiet = false;
        Assert.False(gate.Open());
        freeRoam = true;

        Assert.True(gate.Open());
    }

    [Fact]
    public void AFailedReadReachesTheCallerAndLeavesNothingMuted()
    {
        var gate = Gate();
        readFails = new InvalidOperationException("read failed");
        Assert.Throws<InvalidOperationException>(() => gate.Open());

        readFails = null;

        Assert.True(gate.Open());
    }

    [Fact]
    public void WithoutAQuietMenuFreeRoamIsTheScenes()
    {
        Assert.True(new SettingsMenuQuietGate(new Field(() => true), () => false).InFreeRoam());
        Assert.False(new SettingsMenuQuietGate(new Field(() => false), () => false).InFreeRoam());
    }

    [Fact]
    public void QuietIsNotReadWhenTheSceneAlreadyEndedFreeRoam()
    {
        var reads = 0;
        var gate = new SettingsMenuQuietGate(new Field(() => false), () =>
        {
            reads++;
            return true;
        });

        Assert.False(gate.InFreeRoam());
        Assert.Equal(0, reads);
    }

    private sealed class Field(Func<bool> inFreeRoam) : IFieldReads
    {
        public bool InFreeRoam() => inFreeRoam();

        public bool InputLocked() => false;

        public FieldView? Read() => null;

        public int? MapId() => 5;

        public FieldPose? ReadPose() => null;
    }
}
