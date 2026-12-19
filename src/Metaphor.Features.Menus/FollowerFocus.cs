using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Followers list (#199): each row's follower, the archetype beside it, its rank, and its
/// position ("Name, Archetype, rank 8, 2 of 14"), by the names the list fetched by serial for its rows
/// (<see cref="WholeListRows"/>); a follower not met yet says so ("Not met yet, 3 of 14", #1972). With <see cref="WhereNowOn"/>, the details key says where the
/// focused follower is now (#2246). The list fetches no message for a rank, so it is read from the game data by the
/// follower ID the name's label gives (<see cref="FollowerRanks"/>); a rank of 0 or one unread is left out. Off, or a
/// row whose name has no known text, says the position alone, as before. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018): each draw of the list, <c>CooperationMenuChoice</c>, fetches for
/// every row from row 0 a <see cref="MessageSerials.CharacterNames"/> serial with flags 8 and a
/// <see cref="MessageSerials.ArchetypeNames"/> serial with flags 6, or <see cref="NotMetSerial"/> for both while the
/// follower's rank is 0 (docs/findings/followers-list-draws-every-row-and-unmet-rows-static.md).</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.FollowerList)]
public sealed class FollowerFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    /// <summary>The flags the list fetches a follower's name with.</summary>
    public const int NameFlags = 8;

    /// <summary>The flags the list fetches a follower's archetype with, after the name.</summary>
    public const int ArchetypeFlags = 6;

    /// <summary>The message the list fetches for a follower not met yet, in place of its name and of its archetype.
    /// </summary>
    public const int NotMetSerial = 9276;

    /// <summary>What such a row says.</summary>
    public const string NotMet = "Not met yet";

    /// <summary>The Followers list, by its owner's class on build 548ddc95.</summary>
    public static Screen List { get; } = new("Followers", "CooperationMenuChoice@ope@ui@app");

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;
    private readonly WholeListRows rows = new(List.ScreenClass);
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> archetypeOf = [];
    private int? lastName;
    private int? focused;

    /// <summary>The followers' ranks from the game data; none, no rank is said.</summary>
    public IFollowerRanks? Ranks { get; init; }

    /// <summary>Where a follower is now (#2246), by follower ID; none, the details key says nothing of it.</summary>
    public Func<IPeopleWhereNow?> WhereNow { get; init; } = static () => null;

    /// <summary>Whether the details key says where the focused follower is now, read at each press; off when not given.
    /// </summary>
    public Func<bool> WhereNowOn { get; init; } = static () => false;

    /// <param name="serials">The game's messages by serial.</param>
    /// <param name="announcer">Where the lines are said: the menus' speech.</param>
    /// <param name="cleaner">Cleans a message's text for speech.</param>
    /// <param name="on">Whether names are said, read at each line.</param>
    public FollowerFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.on = on;
    }

    /// <summary>Speaks a row on entering the list or moving its focus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != List || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        if (change.Change == ScreenChange.Entered && WhereNowOn())
        {
            WhereNow()?.Warm();
        }
        var line = change.Positioned();
        var serial = rows.SerialAt(change.Index);
        lock (gate)
        {
            focused = serial;
        }
        if (on() && serial is { } known && Parts(known) is { } parts)
        {
            line = change.Positioned(parts);
        }
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    /// <summary>The follower on the list's last focused row, as the row says it without its position ("Name,
    /// Archetype, rank 8", or "Not met yet"), whether or not the list's names are on; null when its name isn't known.</summary>
    public string? Focused()
    {
        int? serial;
        lock (gate)
        {
            serial = focused;
        }
        return serial is { } known && Parts(known) is { } parts ? string.Join(", ", parts.OfType<string>()) : null;
    }

    /// <summary>Where the focused row's follower is now (#2246) for the details key, or null on another screen, with it
    /// off or the list's names off, for a row whose follower ID isn't known, or when the data can't tell.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (focus.Screen != List || !on() || !WhereNowOn() || rows.SerialAt(focus.Index) is not { } serial ||
            FollowerRanks.FollowerOf(serials.FindBySerial(serial)?.Label) is not { } follower)
        {
            return null;
        }
        return WhereNow()?.Follower(follower);
    }

    // The follower whose name has this serial: its name, archetype and rank, the last two null when unknown, or
    // that it isn't met yet; null when the name has no known text.
    private string?[]? Parts(int serial)
    {
        if (serial == NotMetSerial)
        {
            return [NotMet];
        }
        if (serials.TextOf(serial, cleaner) is not { } name)
        {
            return null;
        }
        int? archetype;
        lock (gate)
        {
            archetype = archetypeOf.TryGetValue(serial, out var found) ? found : null;
        }
        var kind = archetype is { } known ? serials.TextOf(known, cleaner) : null;
        return [name, kind, RankOf(serial)];
    }

    // "rank 8" for the follower whose name has this serial, or null when its ID, its rank or the reader is unknown, or
    // the rank is 0: the list fetches no name for a follower at rank 0, so one here means the rank was misread.
    private string? RankOf(int serial) =>
        Ranks is { } ranks && FollowerRanks.FollowerOf(serials.FindBySerial(serial)?.Label) is { } follower &&
        ranks.RankOf(follower) is { } rank and > 0
            ? $"rank {rank}"
            : null;

    /// <summary>Takes each name the list fetches, or its stand-in for a follower not met yet, and the archetype fetched right after it.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags == NameFlags &&
            (resolve.Serial == NotMetSerial || serials.InFile(resolve.Serial, MessageSerials.CharacterNames)))
        {
            rows.Fetched(resolve.Serial);
            lock (gate)
            {
                lastName = resolve.Serial;
            }
        }
        else if (resolve.Flags == ArchetypeFlags && serials.InFile(resolve.Serial, MessageSerials.ArchetypeNames))
        {
            lock (gate)
            {
                if (lastName is { } name)
                {
                    archetypeOf[name] = resolve.Serial;
                }
                lastName = null;
            }
        }
    }

    /// <summary>Takes the list's rows from each settled cursor input, before the menu screens tell it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        rows.Cursor(input);
        lock (gate)
        {
            lastName = null;
        }
    }
}
