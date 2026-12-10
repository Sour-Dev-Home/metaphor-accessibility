using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Logging;
using Pairs = System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>;

namespace Metaphor.Features.Field;

/// <summary>Dev mode with the playthrough probes' opt-in only (#1870 step 7): each change of a story flag
/// <c>row-setters.json</c> names, raised as a <c>storyflag</c> event for the field's trail, which writes it with the
/// map, field, objective row and position. <c>what</c> is the flag (<c>0x1168</c>); its data says <c>on</c>
/// (<c>1</c> or <c>0</c>), the row a set ends, the last interaction raised on the playthrough events (see
/// <see cref="Interactions"/>: its kind and name), and for a set, the <see cref="PredictedSetters.Verdict"/> against
/// the field now with the setters' fields. A change a save load or a return to title made (see
/// <see cref="LoadCause"/>) says <c>last</c> is <c>load</c> and gets no row or verdict. The field is read at the poll after the change, so a flag set just before
/// a map change can be placed on the next map. It reads the whole flag table, through the same recorded read as the
/// playthrough probes (ADR 0035), at most every <see cref="PollMilliseconds"/>; the first read is the baseline and
/// says nothing. Speaks nothing, and anything that throws raises nothing.</summary>
public sealed class StoryFlagLog
{
    /// <summary>The least time between two reads: a quarter second, so a flag's change is placed near where it
    /// happened, where the probes' snapshots wait for a scene or a map change.</summary>
    public const long PollMilliseconds = 250;

    /// <summary>The longest interaction name a line keeps.</summary>
    public const int TextLimit = 48;

    /// <summary>The playthrough events that count as an interaction: <c>talk</c> (the dialogue's speaker, TalkLog),
    /// <c>evt</c> (a scene's EVT id, <see cref="SessionProbes"/>), <c>pickup</c> (Menus), <c>chest</c>
    /// (<see cref="PlaythroughProbes"/>) and <c>battle</c> (EncounterLog). The trail's own <c>scene</c> and <c>item</c>
    /// marks don't pass the events.</summary>
    public static IReadOnlySet<string> Interactions { get; } =
        new HashSet<string>(["talk", "evt", "pickup", "chest", "battle"], StringComparer.Ordinal);

    /// <summary>What <c>last</c> says when a save load or a return to title made the change.</summary>
    public const string LoadCause = "load";

    /// <summary>How long after the load or title screen was entered a change still counts as the load's: 45 seconds.
    /// An interaction ends it sooner.</summary>
    public const long LoadWindowMilliseconds = 45_000;

    /// <summary>The number of watched flags changing in one read that says a load made them.</summary>
    public const int BurstFlags = 6;

    // The screen events (SessionProbes) of the save slot list's load screen and of the title menu's class prefix.
    private const string LoadScreen = "slots:load";
    private const string TitleScreen = "TitleChoice";
    private const long NoLoad = long.MinValue;

    private readonly IPlaythroughProbeReads reads;
    private readonly PredictedSetters predicted;
    private readonly Func<string?> field;
    private readonly PlaythroughEvents events;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();
    private readonly int[] watched;

    private string? last;
    private long loadAt = NoLoad;
    private bool polled;
    private long polledAt;
    private byte[]? flags;

    /// <summary>A log of the flags <paramref name="predicted"/> names, read from <paramref name="reads"/>, placed on
    /// the field <paramref name="field"/> says, raised on <paramref name="events"/> (whose interactions it hears),
    /// keeping time by <paramref name="milliseconds"/>.</summary>
    public StoryFlagLog(IPlaythroughProbeReads reads, PredictedSetters predicted, Func<string?> field,
        PlaythroughEvents events, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(predicted);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.reads = reads;
        this.predicted = predicted;
        this.field = field;
        this.events = events;
        this.milliseconds = milliseconds;
        watched = [.. predicted.Watched.Where(f => f >= 0 && f < PlaythroughProbeLayout.StoryFlagBytes * 8).Order()];
        events.Raised += Heard;
    }

    /// <summary>Reads, when due, the watched flags, and raises each that changed since the last read.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Poll()
    {
        if (watched.Length == 0)
        {
            return;
        }
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                if (polled && now - polledAt < PollMilliseconds)
                {
                    return;
                }
                polled = true;
                polledAt = now;
                if (reads.StoryFlags() is not { } read || read.Length != PlaythroughProbeLayout.StoryFlagBytes)
                {
                    return;
                }
                var before = flags;
                flags = read;
                if (before is null)
                {
                    return;
                }
                List<(int Flag, bool On)> changes = [];
                foreach (var flag in watched)
                {
                    var on = On(read, flag);
                    if (on != On(before, flag))
                    {
                        changes.Add((flag, on));
                    }
                }
                if (changes.Count == 0)
                {
                    return;
                }
                var load = FromLoad(changes, now);
                Interlocked.Exchange(ref loadAt, NoLoad);
                if (load)
                {
                    Volatile.Write(ref last, LoadCause);
                }
                foreach (var (flag, on) in changes)
                {
                    Raise(flag, on, load);
                }
            }
            catch (Exception)
            {
                // Nothing more this read.
            }
        }
    }

    // A save load shows as a burst of changes the game made, not the player: the load screen or the title screen was
    // entered a moment ago with no interaction since, or many flags changed at once (the c001 collision sets three), or
    // several went off together (a return to title, which clears them before the title screen is entered).
    private bool FromLoad(List<(int Flag, bool On)> changes, long now) =>
        (Interlocked.Read(ref loadAt) is var at && at != NoLoad && now - at <= LoadWindowMilliseconds) ||
        changes.Count >= BurstFlags ||
        (changes.Count >= 2 && changes.TrueForAll(c => !c.On));

    private void Raise(int flag, bool on, bool load)
    {
        // Added one by one: a list collection expression of known length compiles to CollectionsMarshal, which only
        // the hook layer may use (RawMemoryRuleTests).
        Pairs data = [];
        data.Add(new("on", on ? "1" : "0"));
        data.Add(new("last", Volatile.Read(ref last) ?? ""));
        if (!load && on && predicted.Ending(flag) is { } ending)
        {
            var here = field();
            data.Add(new("row", ending.Row.ToString(CultureInfo.InvariantCulture)));
            data.Add(new("verdict", predicted.Verdict(flag, here)));
            data.Add(new("predicted", string.Join(',', ending.Setters
                .Select(s => s.Field is null ? s.Trigger : $"{s.Field}:{s.Trigger}").Distinct(StringComparer.Ordinal))));
        }
        events.Raise(new PlaythroughEvent("storyflag", string.Create(CultureInfo.InvariantCulture, $"0x{flag:x}"), data));
    }

    // The last interaction another feature raised, as "kind:name", the name bounded.
    private void Heard(PlaythroughEvent happened)
    {
        if (happened.Why == "screen" && (happened.What == LoadScreen ||
            happened.What?.StartsWith(TitleScreen, StringComparison.Ordinal) == true))
        {
            Interlocked.Exchange(ref loadAt, milliseconds());
            Volatile.Write(ref last, LoadCause);
        }
        else if (Interactions.Contains(happened.Why))
        {
            Interlocked.Exchange(ref loadAt, NoLoad);
            var name = happened.What ?? "";
            Volatile.Write(ref last, $"{happened.Why}:{(name.Length > TextLimit ? name[..TextLimit] : name)}");
        }
    }

    // Flag n is bit n & 7 of byte n >> 3: the table's ints are little-endian (PlaythroughProbeLayout).
    private static bool On(byte[] table, int flag) => (table[flag >> 3] & (1 << (flag & 7))) != 0;
}
