using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Pairs = System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>;

namespace Metaphor.Features.Field;

/// <summary>Dev mode with the probes' opt-in only (#1598): what the playthrough events (#1586) didn't read, raised
/// as events for the field's trail, which writes each with the common header. Speaks nothing.
/// <list type="bullet">
/// <item><c>story</c>: each story flag set or cleared since the last snapshot of the whole table, taken at each scene
/// start (<c>what</c> is the scene) and each map change (<c>map</c>).</item>
/// <item><c>quest</c>: a quest record's state or progression changed (<c>what</c> is its id).</item>
/// <item><c>chest</c> <c>opened</c>: a chest on the map read opened after reading closed, in free roam; <c>chests</c>
/// <c>unopened</c>: on leaving a map, the chests read on it that were never read opened.</item>
/// <item><c>bgm</c>: the BGM object's cue, its player's playback id or its player's cue changed (#1615; <c>what</c> is the new cue), read every
/// <see cref="BgmPollMilliseconds"/>; the first read says what plays, from nothing.</item>
/// </list>
/// The first read of the others is the baseline and says nothing. <see cref="Poll"/> runs on each keys read and reads at most
/// every <see cref="PollMilliseconds"/>, or at once after a scene start. The layout is
/// <see cref="PlaythroughProbeLayout"/>'s; a chest's opened state is <see cref="FieldUnit.Opened"/> (unread reads as
/// closed).</summary>
public sealed class PlaythroughProbes : IMessageFileObserver
{
    /// <summary>The least time between two reads.</summary>
    public const long PollMilliseconds = 1000;

    /// <summary>The least time between two reads of the BGM, which changes on a beat's scale.</summary>
    public const long BgmPollMilliseconds = 250;

    /// <summary>The most flags or chest spots one line lists; the rest are counted in <c>more</c>.</summary>
    public const int ListLimit = 64;

    private static readonly string[] States = ["none", "obtained", "accepted", "ready", "completed", "expired"];

    private readonly IPlaythroughProbeReads reads;
    private readonly IFieldReads field;
    private readonly PlaythroughEvents events;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();
    // Chests on the map, by spot: whether each has read opened.
    private readonly Dictionary<(float X, float Y, float Z), bool> chests = [];

    private string? scene;
    private bool polled;
    private long polledAt;
    private bool mapRead;
    private int? map;
    private byte[]? flags;
    private byte[]? quests;
    private bool bgmPolled;
    private long bgmPolledAt;
    private BgmState? bgm;

    /// <summary>Probes that read <paramref name="reads"/> and <paramref name="field"/> and raise what changed on
    /// <paramref name="events"/>, keeping time by <paramref name="milliseconds"/>.</summary>
    public PlaythroughProbes(
        IPlaythroughProbeReads reads, IFieldReads field, PlaythroughEvents events, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.reads = reads;
        this.field = field;
        this.events = events;
        this.milliseconds = milliseconds;
    }

    /// <summary>A message file compiled: an event scene's snapshots the flags on the next read.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (EventStartHold.SceneOf(file.Path) is { } started)
        {
            Volatile.Write(ref scene, started);
        }
    }

    /// <summary>Reads, when due, what changed since the last read and raises it. Anything that throws raises nothing
    /// more.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Poll()
    {
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                if (!bgmPolled || now - bgmPolledAt >= BgmPollMilliseconds)
                {
                    bgmPolled = true;
                    bgmPolledAt = now;
                    Bgm();
                }
                var started = Interlocked.Exchange(ref scene, null);
                if (started is null && polled && now - polledAt < PollMilliseconds)
                {
                    return;
                }
                polled = true;
                polledAt = now;
                if (started is not null)
                {
                    Flags(started);
                }
                // An unread map (a load, a battle) is no map change: the next read of a map decides.
                if (field.MapId() is { } nowMap)
                {
                    if (mapRead && nowMap != map)
                    {
                        LeftChests();
                        Flags("map");
                    }
                    mapRead = true;
                    map = nowMap;
                }
                flags ??= reads.StoryFlags();
                Quests();
                if (field.InFreeRoam())
                {
                    Chests();
                }
            }
            catch (Exception)
            {
                // Nothing more this read.
            }
        }
    }

    // The BGM's state, said when it differs from the last read; an unread one keeps the last. A throw raises nothing
    // and leaves the tables' read to go on.
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    private void Bgm()
    {
        try
        {
            if (reads.Bgm() is not { } read || read == bgm)
            {
                return;
            }
            var before = bgm;
            bgm = read;
            events.Raise(new PlaythroughEvent("bgm", Number(read.Cue),
                [new("from", before is { } was ? Number(was.Cue) : ""), new("playback", Number(read.Playback)),
                    new("fromPlayback", before is { } had ? Number(had.Playback) : ""),
                    new("playerCue", Number(read.PlayerCue))]));
        }
        catch (Exception)
        {
            // Nothing from the BGM this read.
        }
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private void Flags(string why)
    {
        if (reads.StoryFlags() is not { } read)
        {
            return;
        }
        var before = flags;
        flags = read;
        if (before is null || before.Length != read.Length)
        {
            return;
        }
        List<string> set = [], cleared = [];
        var more = 0;
        for (var i = 0; i < read.Length; i++)
        {
            var changed = before[i] ^ read[i];
            for (var bit = 0; changed != 0 && bit < 8; bit++, changed >>= 1)
            {
                if ((changed & 1) == 0)
                {
                    continue;
                }
                var list = (read[i] & (1 << bit)) != 0 ? set : cleared;
                if (list.Count < ListLimit)
                {
                    list.Add(string.Create(CultureInfo.InvariantCulture, $"0x{(i * 8) + bit:x}"));
                }
                else
                {
                    more++;
                }
            }
        }
        if (set.Count + cleared.Count == 0)
        {
            return;
        }
        Pairs data = [];
        Add(data, "set", set);
        Add(data, "cleared", cleared);
        if (more > 0)
        {
            data.Add(new("more", more.ToString(CultureInfo.InvariantCulture)));
        }
        events.Raise(new PlaythroughEvent("story", why, data));
    }

    private void Quests()
    {
        if (reads.QuestRecords() is not { } read)
        {
            return;
        }
        var before = quests;
        quests = read;
        if (before is null || before.Length != read.Length)
        {
            return;
        }
        for (var at = 0; at + PlaythroughProbeLayout.QuestRecordSize <= read.Length;
            at += PlaythroughProbeLayout.QuestRecordSize)
        {
            var (fromState, fromProgression) = Quest(before, at);
            var (state, progression) = Quest(read, at);
            if ((fromState, fromProgression) == (state, progression))
            {
                continue;
            }
            events.Raise(new PlaythroughEvent(
                "quest", (at / PlaythroughProbeLayout.QuestRecordSize).ToString(CultureInfo.InvariantCulture),
                [new("from", State(fromState)), new("state", State(state)),
                    new("progression", progression.ToString(CultureInfo.InvariantCulture))]));
        }
    }

    // Little-endian u16s, read byte by byte: plain libraries use no raw-memory API (architecture rule 2).
    private static (int State, int Progression) Quest(byte[] records, int at) => (
        records[at] | (records[at + 1] << 8), records[at + 4] | (records[at + 5] << 8));

    private static string State(int state) =>
        state < States.Length ? States[state] : state.ToString(CultureInfo.InvariantCulture);

    private void Chests()
    {
        if (field.Read() is not { } view)
        {
            return;
        }
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Chest)
            {
                continue;
            }
            var spot = (unit.X, unit.Y, unit.Z);
            if (chests.TryGetValue(spot, out var opened) && !opened && unit.Opened)
            {
                events.Raise(new PlaythroughEvent("chest", "opened", [new("at", Spot(spot))]));
            }
            chests[spot] = opened || unit.Opened;
        }
    }

    private void LeftChests()
    {
        if (chests.Count > 0)
        {
            var unopened = chests.Where(chest => !chest.Value).Select(chest => Spot(chest.Key)).ToList();
            // An initializer, not a collection expression: a list expression compiles to CollectionsMarshal, a
            // raw-memory API plain libraries don't use (architecture rule 2).
            var data = new Pairs
            {
                new("from", map?.ToString(CultureInfo.InvariantCulture) ?? ""),
                new("unopened", unopened.Count.ToString(CultureInfo.InvariantCulture)),
                new("opened", (chests.Count - unopened.Count).ToString(CultureInfo.InvariantCulture)),
            };
            Add(data, "at", unopened.Take(ListLimit).ToList(), ";");
            if (unopened.Count > ListLimit)
            {
                data.Add(new("more", (unopened.Count - ListLimit).ToString(CultureInfo.InvariantCulture)));
            }
            events.Raise(new PlaythroughEvent("chests", "unopened", data));
        }
        chests.Clear();
    }

    private static void Add(Pairs data, string key, List<string> values, string separator = ",")
    {
        if (values.Count > 0)
        {
            data.Add(new(key, string.Join(separator, values)));
        }
    }

    private static string Spot((float X, float Y, float Z) spot) => string.Create(
        CultureInfo.InvariantCulture, $"{spot.X:0.#},{spot.Y:0.#},{spot.Z:0.#}");
}
