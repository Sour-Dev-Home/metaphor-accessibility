using System.Diagnostics;
using System.Globalization;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>A synthetic frame's recording load. Its shape is an assumption until a dev run counts the reads a real frame
/// makes [NEEDS VERIFICATION]: the report log's "mark N saved" line gives the entries a save held.</summary>
/// <param name="ReadsPerFrame">Reads a frame makes, of which <paramref name="ChangingPerFrame"/> change each frame.</param>
/// <param name="ChangingPerFrame">Reads whose value changes every frame, so each is written.</param>
/// <param name="EventsPerFrame">Events and inputs a frame records.</param>
public sealed record RecordingLoad(int ReadsPerFrame = 60, int ChangingPerFrame = 6, int EventsPerFrame = 4);

/// <summary>The numbers one benchmark run measured.</summary>
public sealed record RecordingCost(
    double MicrosecondsPerFrame, double P99MicrosecondsPerFrame, double WorstMicrosecondsPerFrame, int FramesOverBudget,
    int OverBudgetWithCollection, int WindowEntries, long BufferCharacters, long SavedBytes, long SaveMilliseconds)
{
    /// <summary>The numbers as the report gives them.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"recording cost: {MicrosecondsPerFrame:F1} us a frame on average, {P99MicrosecondsPerFrame:F0} us at the 99th " +
        $"percentile, {WorstMicrosecondsPerFrame:F0} us at worst, {FramesOverBudget} frames over 1 ms " +
        $"({OverBudgetWithCollection} of them during a garbage collection); " +
        $"three minutes hold {WindowEntries} entries, {BufferCharacters / 1024} K characters in memory, " +
        $"saved as {SavedBytes / 1024} KB in {SaveMilliseconds} ms");
}

/// <summary>What recording costs (#1872's budget: under 1 ms a frame, a capped buffer), measured offline: the recorder
/// runs over minutes of a synthetic load at 60 frames a second, then saves through the real scrubber.</summary>
public static class RecordingBenchmark
{
    private const int FramesPerSecond = 60;

    /// <summary>Measures <paramref name="load"/> over <paramref name="seconds"/> of frames.</summary>
    public static RecordingCost Run(RecordingLoad load, int seconds = 180)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 2);
        long now = 0;
        var recorder = new RollingRecorder(() => now, RollingRecorder.RollingWindow);
        var boundary = new RecordingBoundary(recorder);
        var frames = seconds * FramesPerSecond;
        var ticks = new long[frames];
        var collected = new bool[frames];
        var clock = new Stopwatch();
        for (var frame = 0; frame < frames; frame++)
        {
            now = frame * 1000L / FramesPerSecond;
            var collections = GC.CollectionCount(0);
            clock.Restart();
            for (var read = 0; read < load.ReadsPerFrame; read++)
            {
                // A position-sized value for the changing reads, a flag for the steady ones.
                var at = frame;
                _ = read < load.ChangingPerFrame
                    ? boundary.Read("Field.ReadPose", RecordJson.Args(read), () => (object)new Pose(at * 0.1f, 0, -at * 0.2f, at % 360))
                    : boundary.Read("StoryFlag", RecordJson.Args(read), () => (object)true);
            }
            for (var input = 0; input < load.EventsPerFrame; input++)
            {
                recorder.Add(RecordKind.Input, "Pad", RecordJson.Args(input, frame % 2, true), null);
            }
            ticks[frame] = clock.ElapsedTicks;
            collected[frame] = GC.CollectionCount(0) != collections;
        }
        var entries = recorder.Snapshot();
        var scrubber = new LogScrubber([]);
        var save = Stopwatch.StartNew();
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, entries, scrubber.Scrub);
        save.Stop();
        // The first second warms the serialiser up; the budget is for the run after it.
        var micros = ticks.Select(tick => tick * 1_000_000.0 / Stopwatch.Frequency).ToArray();
        var steady = micros.Skip(FramesPerSecond).Order().ToList();
        var over = Enumerable.Range(FramesPerSecond, frames - FramesPerSecond).Where(frame => micros[frame] > 1000).ToList();
        return new RecordingCost(
            steady.Average(), steady[(int)(steady.Count * 0.99)], steady[^1], over.Count, over.Count(frame => collected[frame]),
            recorder.WindowCount, recorder.Size, stream.Length, save.ElapsedMilliseconds);
    }

    private sealed record Pose(float X, float Y, float Z, int Angle);
}
