using Metaphor.Core.Recording;

namespace Metaphor.Core.Tests.Recording;

/// <summary>Dev mode's rolling buffer (#1872, ADR 0035): the last window of entries, with the state at its start kept,
/// reads written only when they change, and a size cap.</summary>
[Trait("Category", "Unit")]
public sealed class RollingRecorderTests
{
    private long now;

    private RollingRecorder Make(TimeSpan? window, long windowCap = RollingRecorder.DefaultWindowCap,
        long keptCap = RollingRecorder.DefaultKeptCap) => new(() => now, window, windowCap, keptCap);

    [Fact]
    public void AReadIsWrittenOnlyWhenItsValueChanges()
    {
        var recorder = Make(TimeSpan.FromSeconds(10));

        recorder.Add(RecordKind.Read, "Field.MapId", null, "3");
        recorder.Add(RecordKind.Read, "Field.MapId", null, "3");
        recorder.Add(RecordKind.Read, "Field.MapId", "[1]", "3");
        recorder.Add(RecordKind.Read, "Field.MapId", null, "4");

        Assert.Equal(["3", "3", "4"], recorder.Snapshot().Select(entry => entry.Value));
    }

    [Fact]
    public void EventsRepeatEachTime()
    {
        var recorder = Make(TimeSpan.FromSeconds(10));

        recorder.Add(RecordKind.Event, "Shown", null, "{}");
        recorder.Add(RecordKind.Event, "Shown", null, "{}");

        Assert.Equal(2, recorder.Snapshot().Count);
    }

    [Fact]
    public void AnOldEventLeavesButAnOldReadIsKeptAsTheStateAtTheWindowsStart()
    {
        var recorder = Make(TimeSpan.FromSeconds(10));
        recorder.Add(RecordKind.Header, "mod", null, "\"abc\"");
        recorder.Add(RecordKind.Read, "Field.MapId", null, "3");
        recorder.Add(RecordKind.Event, "Shown", null, "{\"Kind\":1}");
        now = 1_000;
        recorder.Add(RecordKind.Read, "Field.MapId", null, "4");
        now = 30_000;
        recorder.Add(RecordKind.Event, "Shown", null, "{\"Kind\":2}");

        var entries = recorder.Snapshot();

        Assert.Equal(
            [(RecordKind.Header, "\"abc\""), (RecordKind.Read, "4"), (RecordKind.Event, "{\"Kind\":2}")],
            entries.Select(entry => (entry.Kind, entry.Value)));
        Assert.Equal(1, recorder.WindowCount);
    }

    [Fact]
    public void AFullSceneRecordingKeepsEveryEntry()
    {
        var recorder = Make(window: null);
        recorder.Add(RecordKind.Event, "Shown", null, "{}");
        now = 3_600_000;
        recorder.Add(RecordKind.Event, "Shown", null, "{}");

        Assert.Equal(2, recorder.WindowCount);
    }

    [Fact]
    public void TheWindowIsCappedInSizeOldestFirst()
    {
        var recorder = Make(window: null, windowCap: 200);
        for (var i = 0; i < 20; i++)
        {
            now = i;
            recorder.Add(RecordKind.Event, "Shown", null, "{\"Kind\":" + i + "}");
        }

        var entries = recorder.Snapshot();

        Assert.True(recorder.Size <= 200);
        Assert.Equal("{\"Kind\":19}", entries[^1].Value);
        Assert.DoesNotContain(entries, entry => entry.Value == "{\"Kind\":0}");
    }

    // A read that can't be kept is dropped, not left at an older value: a replay must stop on it, not read a stale one.
    [Fact]
    public void AReadOverTheKeptCapIsDroppedNotLeftStale()
    {
        var recorder = Make(TimeSpan.FromSeconds(1), keptCap: 60);
        recorder.Add(RecordKind.Read, "Field.MapId", null, "3");
        now = 5_000;
        recorder.Add(RecordKind.Event, "Shown", null, "{}");
        recorder.Add(RecordKind.Read, "Field.MapId", null, new string('9', 100));
        now = 10_000;
        recorder.Add(RecordKind.Event, "Shown", null, "{}");

        Assert.DoesNotContain(recorder.Snapshot(), entry => entry.Kind == RecordKind.Read);
    }
}
