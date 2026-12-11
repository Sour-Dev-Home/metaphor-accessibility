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

    // #1916: a pane that stops being drawn keeps its last text unless it is written as gone, and the diff would count
    // a number on a closed screen as still shown.
    [Fact]
    public void APaneNotDrawnForAWhileIsWrittenAsGoneAndItsNextDrawIsDue()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var drawn = DrawnText.For(recorder)!;
        drawn.Due(1, stateChanged: true, nowMs: 1000);
        drawn.Drawn(1, "6900");
        drawn.Due(2, stateChanged: true, nowMs: 1000);
        drawn.Drawn(2, "Knight");

        // Pane 2 is drawn on; pane 1 isn't, and is gone once a sweep finds it undrawn for GoneMs.
        drawn.Due(2, stateChanged: false, nowMs: 1000 + DrawnText.GoneMs - 1);
        Assert.Equal(["\"6900\"", "\"Knight\""], Texts(recorder));
        drawn.Due(2, stateChanged: false, nowMs: 1000 + DrawnText.GoneMs);
        Assert.Equal(["\"6900\"", "\"Knight\"", "null"], Texts(recorder));

        // Drawn again in the same state, it is due at once, and its text is written again.
        Assert.True(drawn.Due(1, stateChanged: false, nowMs: 1000 + DrawnText.GoneMs + 1));
        drawn.Drawn(1, "6900");
        Assert.Equal(["\"6900\"", "\"Knight\"", "null", "\"6900\""], Texts(recorder));
    }

    private static List<string?> Texts(RollingRecorder recorder) =>
        [.. recorder.Snapshot().Where(entry => entry.Kind == RecordKind.Read).Select(entry => entry.Value)];
}
