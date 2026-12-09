using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Pairs = System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>;

namespace Metaphor.Features.Field;

/// <summary>Dev mode with the playthrough probes' opt-in only (#196): the candidate bytes for a follower's absence,
/// the value of each node in the follower manager's map (<see cref="FollowerMapWalk"/>), raised as events for the
/// field's trail so a by-ear session can match one byte to the followers the game shows as unavailable. Speaks nothing.
/// <list type="bullet">
/// <item><c>followers</c> <c>list</c>: on entering the Followers list, every node: <c>mapOffset</c>, <c>count</c>, and
/// per follower <c>f&lt;id&gt;</c>, its value in hex from node <c>+0x14</c>. An empty map reads as unread, so before
/// any follower joins there is no line.</item>
/// <item><c>follower</c>: a node's value changed since the last read (<c>what</c> is the follower ID), with
/// <c>from</c>, <c>to</c> and <c>changed</c>, the node offsets that differ. A node new to the map has an empty
/// <c>from</c>. Read every <see cref="PollMilliseconds"/>; the first read is the baseline and says nothing.</item>
/// </list>
/// Anything unread or throwing raises nothing.</summary>
public sealed class FollowerProbes : IScreenObserver
{
    /// <summary>The least time between two reads.</summary>
    public const long PollMilliseconds = 1000;

    /// <summary>The Followers list's screen class on build 548ddc95 (Steam build 18330018): the main menu's Follower row
    /// opens <c>CooperationMenuChoice</c> (docs/findings/follower-and-archetype-tree-screen-classes-static.md).</summary>
    public const string ListClass = "CooperationMenuChoice@ope@ui@app";

    private readonly IPlaythroughProbeReads reads;
    private readonly PlaythroughEvents events;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();

    private Dictionary<int, IReadOnlyList<byte>>? last;
    private bool polled;
    private long polledAt;

    /// <summary>Probes that read <paramref name="reads"/> and raise what they see on <paramref name="events"/>, keeping
    /// time by <paramref name="milliseconds"/>.</summary>
    public FollowerProbes(IPlaythroughProbeReads reads, PlaythroughEvents events, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.reads = reads;
        this.events = events;
        this.milliseconds = milliseconds;
    }

    /// <summary>The Followers list opened: every node is raised at once.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Entered || change.ScreenClass != ListClass)
        {
            return;
        }
        try
        {
            if (reads.Followers() is not { } map)
            {
                return;
            }
            // Added one by one: a list collection expression with items compiles to CollectionsMarshal, a raw-memory
            // API plain libraries don't use (architecture rule 2).
            Pairs data = [];
            data.Add(new("mapOffset", Hex(map.MapOffset)));
            data.Add(new("count", Number(map.Count)));
            data.AddRange(map.Nodes.OrderBy(n => n.Id).Select(n => KeyValuePair.Create($"f{Number(n.Id)}", Hex(n.Value))));
            events.Raise(new PlaythroughEvent("followers", "list", data));
        }
        catch (Exception)
        {
            // Nothing from this screen change.
        }
    }

    /// <summary>Reads, when due, each node whose value changed since the last read and raises it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Poll()
    {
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
                // An unread map (a load, a battle) keeps the last read: the next read decides.
                if (reads.Followers() is not { } map)
                {
                    return;
                }
                var read = map.Nodes.GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First().Value);
                var before = last;
                last = read;
                if (before is null)
                {
                    return;
                }
                foreach (var (id, value) in read.OrderBy(p => p.Key))
                {
                    var from = before.GetValueOrDefault(id);
                    if (from is not null && from.SequenceEqual(value))
                    {
                        continue;
                    }
                    events.Raise(new PlaythroughEvent("follower", Number(id),
                        [new("from", from is null ? "" : Hex(from)), new("to", Hex(value)),
                            new("changed", from is null ? "" : Changed(from, value))]));
                }
            }
            catch (Exception)
            {
                // Nothing more this read.
            }
        }
    }

    // The node offsets whose byte differs, "0x1c,0x1d".
    private static string Changed(IReadOnlyList<byte> from, IReadOnlyList<byte> to) => string.Join(",",
        Enumerable.Range(0, Math.Min(from.Count, to.Count)).Where(i => from[i] != to[i])
            .Select(i => Hex(FollowerMapWalk.ValueOffset + i)));

    private static string Hex(IReadOnlyList<byte> value) =>
        string.Concat(value.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));

    private static string Hex(int value) => string.Create(CultureInfo.InvariantCulture, $"0x{value:x}");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
