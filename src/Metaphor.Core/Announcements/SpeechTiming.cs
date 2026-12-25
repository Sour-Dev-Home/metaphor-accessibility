using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Metaphor.Core.Announcements;

/// <summary>The speech timing log (#1462): one line per event in each spoken line's life, so a report
/// (<c>tools/Metaphor.SpeechTiming</c>) can measure what is said, how long it waits and what is cut. Every build writes
/// it, so it holds only what a player may share: a line's text cleaned of typed names and capped
/// (<see cref="LogText.Cap"/>), a private line's length only, and presses as counts with no key.
/// <para>Events, each stamped in milliseconds since the game started (the report log's clock):</para>
/// <list type="bullet">
/// <item><c>queued</c>: the line reached the speech layer, with its context, kind, set, the lines the speech policy
/// holds (<c>held</c>) and the lines handed to the backend not known to have ended (<c>ahead</c>).</item>
/// <item><c>started</c>: handed to the backend with nothing ahead of it, or cutting what was: it starts now, as far as
/// the mod can tell. <c>sent</c>: handed over behind <c>ahead</c> lines, so it starts when they end, at a time
/// nothing reports.</item>
/// <item><c>finished</c>: the backend reported it had stopped speaking, polled every <see cref="Poll"/>, so every line
/// handed to it has ended. Only where the backend can tell (<see cref="ISpeechProgress.IsSpeaking"/>); a
/// <c>progress tell=no</c> line marks a backend that can't, whose lines never get one.</item>
/// <item><c>cut</c>: the lines not known to have ended when a line interrupted (<c>by=line:&lt;id&gt;</c>), a press
/// stopped speech (<c>press</c>), the stop key (<c>stop-key</c>) or a source stopped its own line (<c>source</c>). The
/// first was speaking or had ended unseen; the rest had not started or had. <c>speaking=yes</c> when the poll saw the
/// backend speaking within two polls of the cut and after the last line was handed over, else <c>unknown</c>. Which line
/// played, and how many words were lost, the report estimates: Prism tells neither
/// (<c>docs/raw-sources/prism-speech-progress-2026-12-03.md</c>).</item>
/// <item><c>dropped</c>: the speech policy dropped the line unsaid, with why.</item>
/// <item><c>press</c>: the player pressed <c>n</c> buttons or keys.</item>
/// </list>
/// Thread-safe, and never throws into the speech: a failed write is skipped.</summary>
public sealed class SpeechTiming : IDisposable
{
    /// <summary>The log's file name in the mod's folder.</summary>
    public const string FileName = "speech-timing.txt";

    /// <summary>The last run's log, kept when a new run starts.</summary>
    public const string PreviousFileName = "speech-timing.previous.txt";

    /// <summary>How often the backend is asked whether it still speaks while a line may be speaking.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    private readonly Lock gate = new();
    private readonly Action<string> write;
    private readonly ISpeechProgress progress;
    private readonly TimeProvider clock;
    private readonly Func<string, string> clean;
    private readonly long origin;
    private readonly long startMilliseconds;
    private readonly bool enabled;
    private readonly ConditionalWeakTable<Announcement, Entry> entries = new();
    private readonly List<Entry> unfinished = [];
    private readonly UnspokenSpeech unspoken;
    private long nextId;
    private long lastSent;
    private bool? tells;
    private long? heardSpeaking; // When the poll last saw the backend speaking.
    private ITimer? timer;
    private bool disposed;
    private StreamWriter? owned; // The file it writes, closed with it.

    /// <param name="write">Takes each log line; must not throw.</param>
    /// <param name="progress">Whether the backend still speaks.</param>
    /// <param name="clock">Stamps each event and runs the poll.</param>
    /// <param name="clean">Cleans a line's text before it is capped, such as <c>LogScrubber.Scrub</c>.</param>
    /// <param name="startMilliseconds">Milliseconds since the game started, now, so stamps match the report log.</param>
    public SpeechTiming(
        Action<string> write, ISpeechProgress progress, TimeProvider clock, Func<string, string> clean,
        long startMilliseconds = 0)
        : this(write, progress, clock, clean, startMilliseconds, enabled: true)
    {
    }

    private SpeechTiming(
        Action<string> write, ISpeechProgress progress, TimeProvider clock, Func<string, string> clean,
        long startMilliseconds, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(clean);
        this.write = write;
        this.progress = progress;
        this.clock = clock;
        this.clean = clean;
        this.startMilliseconds = startMilliseconds;
        this.enabled = enabled;
        origin = clock.GetTimestamp();
        unspoken = new UnspokenSpeech(clock);
    }

    /// <summary>A timing log that records nothing, for speech with no log.</summary>
    public static SpeechTiming None { get; } =
        new(_ => { }, SpeechProgress.CantTell, TimeProvider.System, text => text, 0, enabled: false);

    /// <summary>The context of each line as it comes (<see cref="SpeechContexts"/>); a read that throws counts as
    /// <see cref="SpeechContexts.Other"/>.</summary>
    public Func<Announcement, string> Context { get; set; } = _ => SpeechContexts.Other;

    /// <summary>Told when the backend takes the mod's lines and is never heard speaking them (<see cref="UnspokenSpeech"/>,
    /// #2502), on the poll's thread. It doesn't depend on the log: with none that opens, the poll runs all the same.
    /// </summary>
    public Action Unspoken { get; set; } = () => { };

    /// <summary>Whether <see cref="Unspoken"/> is for the backend speaking now, read at each poll; always until set.
    /// </summary>
    public Func<bool> UnspokenApplies { get; set; } = () => true;

    /// <summary>Starts a fresh log in <paramref name="folder"/>, keeping the last run's as
    /// <see cref="PreviousFileName"/>. When it can't be opened nothing is written, but <see cref="Unspoken"/> still
    /// warns. <paramref name="clock"/> is the system's by default.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A timing log must never stop the mod.")]
    [SuppressMessage("Reliability", "CA2000", Justification = "Lives as long as the game process.")]
    public static SpeechTiming Open(
        string folder, ISpeechProgress progress, Func<string, string> clean, long startMilliseconds,
        TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        try
        {
            var path = Path.Combine(folder, FileName);
            if (File.Exists(path))
            {
                File.Move(path, Path.Combine(folder, PreviousFileName), overwrite: true);
            }
            var writer = new StreamWriter(
                new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true,
            };
            return new SpeechTiming(writer.WriteLine, progress, clock, clean, startMilliseconds)
            {
                owned = writer,
            };
        }
        catch (Exception)
        {
            return new SpeechTiming(_ => { }, progress, clock, clean, startMilliseconds);
        }
    }

    /// <summary>A line reached the speech layer while <paramref name="held"/> lines wait in the speech policy.</summary>
    public void Queued(Announcement line, int held)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!enabled)
        {
            return;
        }
        var context = ContextOf(line);
        lock (gate)
        {
            Register(line, context, held);
        }
    }

    /// <summary><paramref name="copy"/> is <paramref name="line"/> as said, such as with its interrupt changed.</summary>
    public void Alias(Announcement line, Announcement copy)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(copy);
        if (!enabled || ReferenceEquals(line, copy))
        {
            return;
        }
        lock (gate)
        {
            if (entries.TryGetValue(line, out var entry))
            {
                entries.AddOrUpdate(copy, entry);
            }
        }
    }

    /// <summary>The speech policy dropped <paramref name="line"/> unsaid, for <paramref name="why"/>.</summary>
    public void Dropped(Announcement line, string why)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!enabled)
        {
            return;
        }
        lock (gate)
        {
            Write($"dropped id={EntryFor(line).Id} why={why}");
        }
    }

    /// <summary><paramref name="line"/> was handed to the backend, interrupting or queued; an interrupting one cuts
    /// what was still speaking, for <paramref name="cause"/> or else for itself.</summary>
    public void Sent(Announcement line, bool interrupt, string? cause = null)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!enabled)
        {
            return;
        }
        lock (gate)
        {
            var entry = EntryFor(line);
            Forget();
            if (interrupt)
            {
                CutAll(cause ?? string.Create(CultureInfo.InvariantCulture, $"line:{entry.Id}"));
            }
            if (unfinished.Count == 0)
            {
                Write($"started id={entry.Id} mode={(interrupt ? "interrupt" : "queue")}");
            }
            else
            {
                Write($"sent id={entry.Id} ahead={unfinished.Count}");
            }
            lastSent = clock.GetTimestamp();
            unspoken.Sent(line.Text.Length, behind: unfinished.Count > 0);
            unfinished.Add(entry);
            if (!disposed)
            {
                timer ??= clock.CreateTimer(_ => Check(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                timer.Change(Poll, Poll);
            }
        }
    }

    /// <summary>Speech was stopped for <paramref name="cause"/>, cutting every line not known to have ended.</summary>
    public void Cut(string cause)
    {
        if (!enabled)
        {
            return;
        }
        lock (gate)
        {
            Forget();
            CutAll(cause);
            unspoken.Excused();
        }
    }

    /// <summary>The player pressed <paramref name="count"/> buttons or keys; which ones is never logged.</summary>
    public void Pressed(int count)
    {
        if (!enabled || count <= 0)
        {
            return;
        }
        lock (gate)
        {
            Write($"press n={count}");
            unspoken.Excused();
        }
    }

    /// <summary>Asks the backend whether it still speaks; the poll calls it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "The poll runs on a timer thread, where a throw ends the game.")]
    public void Check()
    {
        bool? speaking;
        var applies = true;
        try
        {
            speaking = progress.IsSpeaking();
            applies = UnspokenApplies();
        }
        catch (Exception)
        {
            speaking = null;
        }
        if (!Polled(speaking, applies))
        {
            return;
        }
        try
        {
            Unspoken();
        }
        catch (Exception)
        {
            // A warning that can't be given changes nothing.
        }
    }

    // Logs the lines the poll's answer ends, and says whether the warning is due (UnspokenSpeech).
    private bool Polled(bool? speaking, bool applies)
    {
        lock (gate)
        {
            if (disposed)
            {
                return false;
            }
            if (!applies)
            {
                unspoken.NotForThisBackend();
            }
            var warn = applies && speaking is { } heard && unspoken.Polled(heard);
            var tell = speaking is not null;
            if (tells != tell)
            {
                tells = tell;
                Write($"progress tell={(tell ? "yes" : "no")}");
            }
            Forget();
            if (speaking == true)
            {
                heardSpeaking = clock.GetTimestamp();
            }
            else if (speaking == false && unfinished.Count > 0 && clock.GetElapsedTime(lastSent) >= PacedBackend.Settle)
            {
                Write($"finished ids={Ids()}");
                unfinished.Clear();
            }
            // With nothing left to end, the poll goes on only to hear a voice that starts late.
            if (speaking is null || (unfinished.Count == 0 && !unspoken.Waiting))
            {
                StopPoll();
            }
            return warn;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            timer?.Dispose();
            timer = null;
            owned?.Dispose();
            owned = null;
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A game read for a log must never stop the speech.")]
    private string ContextOf(Announcement line)
    {
        try
        {
            return Context(line);
        }
        catch (Exception)
        {
            return SpeechContexts.Other;
        }
    }

    // Under the lock, as the rest below. A line never queued, such as one said past the speech policy, is queued now.
    private Entry EntryFor(Announcement line) =>
        entries.TryGetValue(line, out var entry) ? entry : Register(line, ContextOf(line), held: 0);

    private Entry Register(Announcement line, string context, int held)
    {
        var entry = new Entry(++nextId, line.Text);
        entries.AddOrUpdate(line, entry);
        var words = line.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var text = line.Private ? TranscriptAnnouncer.PrivateLine(line.Text.Length) : LogText.Cap(clean(line.Text));
        var set = line.Set?.Source.Replace(' ', '-');
        var kind = line.Kind?.ToString() ?? "none";
        var count = string.Create(CultureInfo.InvariantCulture, $"chars={line.Text.Length} words={words}");
        Write($"queued id={entry.Id} ctx={context} kind={kind} set={set ?? "none"} held={held} ahead={unfinished.Count} {count} text=\"{LogText.Escaped(text)}\"");
        return entry;
    }

    private void CutAll(string cause)
    {
        if (unfinished.Count == 0)
        {
            return;
        }
        // Whether the backend said it was speaking at the last poll since the last line was handed over, at most two polls
        // before the cut: only then is the line known to have been cut rather than ended unseen.
        var speaking = heardSpeaking is { } at && at >= lastSent && clock.GetElapsedTime(at) <= Poll + Poll;
        Write($"cut ids={Ids()} by={cause} speaking={(speaking ? "yes" : "unknown")}");
        unfinished.Clear();
    }

    // Forgets, without an event, lines that have surely ended: longer ago than the guard against a stuck "speaking"
    // allows for all of them together, so a backend that can't tell doesn't count them ahead for ever.
    private void Forget()
    {
        if (unfinished.Count > 0
            && clock.GetElapsedTime(lastSent) > unfinished.Aggregate(TimeSpan.Zero, (sum, e) => sum + PacedBackend.LongestTime(e.Text)))
        {
            unfinished.Clear();
        }
    }

    private string Ids() => string.Join(',', unfinished.Select(e => e.Id.ToString(CultureInfo.InvariantCulture)));

    private void StopPoll() => timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    [SuppressMessage("Design", "CA1031", Justification = "A failed write must never stop the speech.")]
    private void Write(FormattableString line)
    {
        try
        {
            var stamp = startMilliseconds + (long)clock.GetElapsedTime(origin).TotalMilliseconds;
            write(string.Create(CultureInfo.InvariantCulture, $"{stamp} {line.ToString(CultureInfo.InvariantCulture)}"));
        }
        catch (Exception)
        {
            // The log is for measuring; the player still hears the line.
        }
    }

    private sealed record Entry(long Id, string Text);
}
