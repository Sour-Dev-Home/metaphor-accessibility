using Metaphor.Core.Recording;

namespace Metaphor.Core.Tests.Recording;

/// <summary>The text the game draws, recorded as reads in dev mode (#1916): one read per pane, written when its text
/// changes, and checked again on a timer between draw-state changes.</summary>
[Trait("Category", "Unit")]
public sealed class DrawnTextTests
{
    [Fact]
    public void NothingIsMadeWithTheRecorderOff() => Assert.Null(DrawnText.For(NoRecorder.Instance));

    [Fact]
    public void EachPanesTextIsAReadKeyedByThePaneWrittenWhenItChanges()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var drawn = DrawnText.For(recorder)!;

        drawn.Drawn(0x1a2b, "6900");
        drawn.Drawn(0x1a2b, "6900");
        drawn.Drawn(0x1a2b, "7200");
        drawn.Drawn(0x3c, null);

        var reads = recorder.Snapshot().Where(entry => entry.Kind == RecordKind.Read).ToList();
        Assert.Equal(
            [("[\"0x1a2b\"]", "\"6900\""), ("[\"0x1a2b\"]", "\"7200\""), ("[\"0x3c\"]", "null")],
            reads.Select(entry => (entry.Args, entry.Value)));
        Assert.All(reads, entry => Assert.Equal(DrawnText.Read, entry.Name));
    }

    [Fact]
    public void APaneIsProbedOnADrawStateChangeOrOnceARecheckIsDue()
    {
        var drawn = DrawnText.For(new RollingRecorder(() => 0, window: null))!;

        Assert.True(drawn.Due(1, stateChanged: false, nowMs: 1000));
        Assert.False(drawn.Due(1, stateChanged: false, nowMs: 1000 + DrawnText.RecheckMs - 1));
        Assert.True(drawn.Due(1, stateChanged: true, nowMs: 1000 + DrawnText.RecheckMs - 1));
        Assert.False(drawn.Due(1, stateChanged: false, nowMs: 1000 + DrawnText.RecheckMs));
        Assert.True(drawn.Due(1, stateChanged: false, nowMs: 1000 + (2 * DrawnText.RecheckMs)));
        Assert.True(drawn.Due(2, stateChanged: false, nowMs: 1000));
    }
}
