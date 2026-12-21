using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the map name hook calls on <see cref="TravelMapDestination"/>: a port the recording decorates
/// (#1872).</summary>
public interface ITravelMapDestination
{
    /// <inheritdoc cref="TravelMapDestination.Shown(TravelPlace?, MessageReference?, MessageReference?)"/>
    string? Shown(TravelPlace? place, MessageReference? name, MessageReference? detail);
}

/// <summary>Speaks the travel map's destination panel (#545): each time the panel shows a destination, its name and its
/// detail line, each cutting off the last but the one after the list's opening line (<see cref="QueueNext"/>). A part
/// whose message isn't known is left out; with neither known, nothing is
/// said. The same destination shown again within <see cref="RepeatMilliseconds"/> of the last showing is not said
/// again, so a panel redrawn in place stays quiet. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 the panel (<c>sortie::map::Detail</c>) is handed each destination's name and detail as
/// message references (docs/findings/travel-map-destination-text-static.md).</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.TravelMap)]
public sealed class TravelMapDestination : ITravelMapDestination
{
    /// <summary>How long the same destination stays unsaid after it was last shown.</summary>
    public const long RepeatMilliseconds = 2000;

    /// <summary>The trip line for a destination (#2201, <see cref="TravelTrips.Line"/>), said after its detail; null, or
    /// a null answer, for none.</summary>
    public Func<TravelPlace, string?>? Trip { get; init; }

    /// <summary>The quests line for a destination (#2242, <see cref="TravelMapQuestLine"/>), said right after its
    /// name; null, or a null answer, for none.</summary>
    public Func<MessageReference?, string?>? Quests { get; init; }

    /// <summary>Called after each destination is said; the world map's first-time tip hangs on it (#1099), whose store
    /// says it once.</summary>
    public Action? FirstRead { get; init; }

    private readonly IMessageByReference messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> clock;
    private readonly Lock gate = new();
    private (MessageReference? Name, MessageReference? Detail)? last;
    private string? current;
    private long lastAt;
    private MessageReference? quiet;
    private long quietAt;
    private long? queueAsked;

    public TravelMapDestination(IMessageByReference messages, IAnnouncer announcer, TextCleaner cleaner, Func<long> clock)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(clock);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.clock = clock;
    }

    /// <summary>The destination the panel last showed, said or not, in full, for the repeat binding (#1761); null when its
    /// messages aren't known.</summary>
    public string? Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    /// <summary>The panel showed a destination with no place known: <see cref="Shown(TravelPlace?, MessageReference?,
    /// MessageReference?)"/> with none.</summary>
    public string? Shown(MessageReference? name, MessageReference? detail) => Shown(null, name, detail);

    /// <summary>The panel showed <paramref name="place"/> (null when unknown), named <paramref name="name"/> with the
    /// line <paramref name="detail"/>; either reference is null when the panel's couldn't be read. Its
    /// <see cref="Trip"/> line, if any, follows the detail. Returns what was said, or null.</summary>
    public string? Shown(TravelPlace? place, MessageReference? name, MessageReference? detail)
    {
        var now = clock();
        var named = TextOf(name);
        // The quests follow the name they belong to, so without one they aren't said.
        var quests = named is null ? null : Quests?.Invoke(name);
        var parts = new[] { named, quests, TextOf(detail) }.OfType<string>().ToList();
        // The trip line only follows a destination that is said: alone it would name no place.
        if (parts.Count > 0 && place is { } at && Trip?.Invoke(at) is { Length: > 0 } trip)
        {
            parts.Add(trip);
        }
        var said = parts.Count == 0 ? null : string.Join(". ", parts);
        bool queued;
        lock (gate)
        {
            current = said;
            var repeat = last == (name, detail) && now - lastAt < RepeatMilliseconds;
            var expected = quiet is not null && quiet == name && now - quietAt < RepeatMilliseconds;
            // Only the first showing after the opening line may queue, said or not, so a later hand move still cuts.
            queued = queueAsked is { } asked && now - asked < RepeatMilliseconds;
            queueAsked = null;
            last = (name, detail);
            lastAt = now;
            quiet = null;
            if (repeat || expected || said is null)
            {
                return null;
            }
        }
        announcer.Announce(new Announcement(said, Interrupt: !queued));
        // The first destination read is the first open of the world map: its first-time tip queues after it (#1099).
        FirstRead?.Invoke();
        return said;
    }

    /// <summary>The travel map list (#1579) said its opening line: the next destination said within
    /// <see cref="RepeatMilliseconds"/> queues behind it instead of cutting it.</summary>
    public void QueueNext()
    {
        var now = clock();
        lock (gate)
        {
            queueAsked = now;
        }
    }

    /// <summary>The travel map list (#1579) jumped the pin to the place named <paramref name="name"/> and said it: its
    /// next showing within <see cref="RepeatMilliseconds"/> is not said again. A null name quiets nothing.</summary>
    public void Quiet(MessageReference? name)
    {
        var now = clock();
        lock (gate)
        {
            quiet = name;
            quietAt = now;
        }
    }

    private string? TextOf(MessageReference? reference) =>
        reference is not null && messages.Find(reference) is { } message &&
        cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
