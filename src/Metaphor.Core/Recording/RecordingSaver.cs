using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Recording;

/// <summary>Saves the recorder's buffer beside the report log at each F8 mark (#1872, ADR 0035): taken on the mark's
/// thread, which holds the recorder's lock only to copy its entries, then compressed and written on the thread pool,
/// scrubbed as the report log is. Each save notes its file, size and time in the report log; one that fails is also
/// said, as the mark's cue has played by then (#1975). Never throws into the game.</summary>
public sealed class RecordingSaver
{
    private readonly IRecorder recorder;
    private readonly string folder;
    private readonly LogScrubber scrubber;
    private readonly Action<string> log;
    private readonly IAnnouncer speech;

    /// <param name="recorder">The dev-mode recorder.</param>
    /// <param name="folder">Where the report log is: the mod's folder.</param>
    /// <param name="scrubber">The report log's scrubber, applied to every string saved.</param>
    /// <param name="log">Where each save's outcome goes: the report log.</param>
    /// <param name="speech">Where a save that failed is said.</param>
    public RecordingSaver(
        IRecorder recorder, string folder, LogScrubber scrubber, Action<string> log, IAnnouncer speech)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(scrubber);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(speech);
        this.recorder = recorder;
        this.folder = folder;
        this.scrubber = scrubber;
        this.log = log;
        this.speech = speech;
    }

    /// <summary>Saves at each of <paramref name="report"/>'s marks, when <paramref name="recorder"/> keeps anything:
    /// with dev mode off nothing is attached and no file is touched.</summary>
    public static RecordingSaver? Attach(
        ReportLog? report, IRecorder recorder, string folder, LogScrubber scrubber, Action<string> log,
        IAnnouncer speech)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        if (report is null || !recorder.IsOn)
        {
            return null;
        }
        var saver = new RecordingSaver(recorder, folder, scrubber, log, speech);
        report.Marked += mark => saver.SaveLater(mark);
        return saver;
    }

    /// <summary>Copies the buffer now and writes it on the thread pool; the task is the write.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev recording must never stop the mod.")]
    public Task SaveLater(int mark)
    {
        IReadOnlyList<RecordEntry> entries;
        try
        {
            entries = recorder.Snapshot();
        }
        catch (Exception failed)
        {
            // Off the mark's thread, as a failed write is: that thread is the game's.
            return Task.Run(() => NotSaved(mark, failed));
        }
        return Task.Run(() => Save(mark, entries));
    }

    /// <summary>Writes <paramref name="entries"/> as mark <paramref name="mark"/>'s recording and returns the path, or
    /// null when it couldn't.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev recording must never stop the mod.")]
    public string? Save(int mark, IReadOnlyList<RecordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var name = RecordingFile.MarkName(mark);
        var path = Path.Combine(folder, name);
        var partial = path + ".partial";
        var took = Stopwatch.StartNew();
        try
        {
            // Written aside and moved in, so quitting mid-save leaves no broken file and keeps an older one (#2002).
            using (var stream = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                RecordingFile.Write(stream, entries, scrubber.Scrub);
            }
            File.Move(partial, path, overwrite: true);
            var bytes = new FileInfo(path).Length;
            log(string.Create(CultureInfo.InvariantCulture,
                $"mark {mark} saved {name}, {entries.Count} entries, {bytes / 1024} KB, {took.ElapsedMilliseconds} ms"));
            return path;
        }
        catch (Exception failed)
        {
            TryDelete(partial);
            NotSaved(mark, failed);
            return null;
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A dev recording must never stop the mod.")]
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // A leftover .partial is harmless; the next save of the mark replaces it.
        }
    }

    private void NotSaved(int mark, Exception failed)
    {
        log(string.Create(CultureInfo.InvariantCulture, $"mark {mark} not saved, {failed.GetType().Name}"));
        speech.Announce(new Announcement(
            string.Create(CultureInfo.InvariantCulture, $"Mark {mark}, recording not saved"), Interrupt: false));
    }
}
