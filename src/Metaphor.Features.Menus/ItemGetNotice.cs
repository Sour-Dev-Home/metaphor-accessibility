using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says "Got" and the item's name when the item-get banner shows (#542): each item or equipment name the game
/// fetches with <see cref="NameFlags"/> within <see cref="WatchMilliseconds"/> of a field pickup
/// (<see cref="Layout"/> playing <see cref="PickupAnimation"/>) or of the item window's open, once each, queued.
/// Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): in the Debug session logs of 2026-11-22 to 2026-11-30 each field
/// pickup was <c>ActionGuideLayout</c> 1810 then, 9 to 17 ms later, the item's name with flags 8, and the item window
/// (<c>UUIC_Common_EventItemGet</c>) fetched its names in its open's millisecond; no other item or equipment name with
/// flags 8 came within 100 ms of either (docs/findings/item-get-banner-two-routes.md). The window's open hook is
/// Debug-only until this is heard (the maintainer's decision on #542, 2026-11-24), so in Release only pickups are
/// said.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ItemGetNotice)]
public sealed class ItemGetNotice : ILayoutAnimationObserver, ISerialResolveObserver, IItemGetWindowObserver
{
    /// <summary>The field's button guide layout, which plays <see cref="PickupAnimation"/> as an item is picked up.
    /// </summary>
    public const string Layout = "ActionGuideLayout@ui@app";

    /// <summary>The guide's animation as an item is picked up.</summary>
    public const int PickupAnimation = 1810;

    /// <summary>The flags the banner fetches an item's name with; its description is fetched with 7.</summary>
    public const int NameFlags = 8;

    /// <summary>How long after a pickup or the window's open a name is heard.</summary>
    public const long WatchMilliseconds = 50;

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer announcer;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    private readonly HashSet<int> said = [];
    private long? watchFrom;

    /// <summary>Names from <paramref name="serials"/> cleaned by <paramref name="cleaner"/>, said through
    /// <paramref name="announcer"/>, timed by <paramref name="millisecondsNow"/>.</summary>
    public ItemGetNotice(MessageSerials serials, TextCleaner cleaner, IAnnouncer announcer, Func<long> millisecondsNow)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        this.serials = serials;
        this.cleaner = cleaner;
        this.announcer = announcer;
        this.millisecondsNow = millisecondsNow;
    }

    /// <summary>Whether it is on (<see cref="MenusFeature.ItemGetNotice"/>); on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [Layout];

    /// <summary>Only during a watch while on, so it never by itself keeps the serial hook reading.</summary>
    public bool Listening
    {
        get
        {
            if (!On())
            {
                return false;
            }
            lock (gate)
            {
                return Watching(millisecondsNow());
            }
        }
    }

    /// <summary>A pickup opens a watch.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == Layout && played.Animation == PickupAnimation)
        {
            Watch();
        }
    }

    /// <summary>The item window's open opens a watch.</summary>
    public void ItemWindowOpened() => Watch();

    /// <summary>An item or equipment name fetched with <see cref="NameFlags"/> in a watch is said, once a watch.
    /// </summary>
    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags != NameFlags || !On() || !IsItemName(resolve.Serial))
        {
            return;
        }
        lock (gate)
        {
            if (!Watching(millisecondsNow()) || !said.Add(resolve.Serial))
            {
                return;
            }
        }
        if (serials.TextOf(resolve.Serial, cleaner) is { } name)
        {
            announcer.Announce(new Announcement("Got " + name, Interrupt: false));
        }
    }

    private bool IsItemName(int serial) =>
        serials.InFile(serial, MessageSerials.ItemNames) || serials.InFile(serial, MessageSerials.EquipmentNames);

    private void Watch()
    {
        lock (gate)
        {
            var now = millisecondsNow();
            // A watch already open (a pickup's guide, then the window) keeps what it said, so no name is said twice.
            if (!Watching(now))
            {
                said.Clear();
            }
            watchFrom = now;
        }
    }

    private bool Watching(long now)
    {
        if (watchFrom is { } from && now - from > WatchMilliseconds)
        {
            watchFrom = null;
        }
        return watchFrom is not null;
    }
}
