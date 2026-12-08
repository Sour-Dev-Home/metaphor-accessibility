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

    /// <summary>The flags the banner fetches an item's name with.</summary>
    public const int NameFlags = 8;

    /// <summary>The flags the banner fetches an item's description with; only the item window shows it.</summary>
    public const int DescriptionFlags = 7;

    /// <summary>How long after a pickup or the window's open a name is heard.</summary>
    public const long WatchMilliseconds = 50;

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer announcer;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    private readonly HashSet<int> said = [];
    private long? watchFrom;
    private bool windowWatch;
    private string? description;
    private long descriptionAt;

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

    /// <summary>Debug builds only (#1586): told each item name heard in a watch, on or off, and whether the item window
    /// showed it (else a field pickup's guide). None when null.</summary>
    public Action<string, bool>? Got { get; init; }

    /// <summary>Only during a watch while on or told (<see cref="Got"/>), so it never by itself keeps the serial hook
    /// reading.</summary>
    public bool Listening
    {
        get
        {
            if (!On() && Got is null)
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
    public void ItemWindowOpened() => Watch(window: true);

    /// <summary>An item or equipment name fetched with <see cref="NameFlags"/> in a watch is said, once a watch; in a
    /// watch the item window opened, so is the description fetched after it with <see cref="DescriptionFlags"/>
    /// (a field pickup fetches one too; that it shows none is the maintainer's report on #542, 2026-12-01, so it is not
    /// said). The order of several items' names and descriptions in one window is <c>[NEEDS VERIFICATION]</c>.
    /// </summary>
    public void Observe(SerialResolved resolve)
    {
        var isName = resolve.Flags == NameFlags && IsItemName(resolve.Serial);
        var isDescription = resolve.Flags == DescriptionFlags && IsItemDescription(resolve.Serial);
        var on = On();
        if (!(isName || isDescription) || !(on || Got is not null))
        {
            return;
        }
        bool window;
        lock (gate)
        {
            if (!Watching(millisecondsNow()) || (isDescription && !windowWatch) || !said.Add(resolve.Serial))
            {
                return;
            }
            window = windowWatch;
        }
        if (serials.TextOf(resolve.Serial, cleaner) is not { } text)
        {
            return;
        }
        if (isName)
        {
            Got?.Invoke(text, window);
        }
        if (on)
        {
            if (isDescription)
            {
                lock (gate)
                {
                    description = text;
                    descriptionAt = millisecondsNow();
                }
            }
            announcer.Announce(new Announcement(isName ? "Got " + text : text, Interrupt: false));
        }
    }

    /// <summary>How long after it is said the loot window's description can still be repeated (#1305). Nothing the mod
    /// reads says when the window closes <c>[NEEDS VERIFICATION]</c>, so this bounds it.</summary>
    public const long RepeatMilliseconds = 30_000;

    /// <summary>The item description the loot window last said (the last item's, with several), for the repeat binding
    /// to say again, while within <see cref="RepeatMilliseconds"/>; null otherwise, and after the item window opens
    /// again until its description is said.</summary>
    public string? OnScreen
    {
        get
        {
            lock (gate)
            {
                return description is not null && millisecondsNow() - descriptionAt <= RepeatMilliseconds
                    ? description
                    : null;
            }
        }
    }

    /// <summary>Forgets the description: the window closed (#1760).</summary>
    public void Forget()
    {
        lock (gate)
        {
            description = null;
        }
    }

    private bool IsItemDescription(int serial) =>
        serials.InFile(serial, MessageSerials.ItemDescriptions)
        || serials.InFile(serial, MessageSerials.EquipmentDescriptions);

    private bool IsItemName(int serial) =>
        serials.InFile(serial, MessageSerials.ItemNames) || serials.InFile(serial, MessageSerials.EquipmentNames);

    private void Watch(bool window = false)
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
            if (window && !windowWatch)
            {
                // A new window's items replace the last window's description.
                description = null;
            }
            windowWatch |= window;
        }
    }

    private bool Watching(long now)
    {
        if (watchFrom is { } from && now - from > WatchMilliseconds)
        {
            watchFrom = null;
            windowWatch = false;
        }
        return watchFrom is not null;
    }
}
