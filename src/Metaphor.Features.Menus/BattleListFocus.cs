using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks battle's skill list or item list (#247): on entering it "Skills, name, n of total", then on each focus
/// move "name, n of total", each cutting off the last. A row's name is the message the list fetched by serial for it,
/// from the names file (<see cref="MessageSerials"/>). The names fetched for the list's first page, in the order fetched,
/// are taken as its rows from the top, as the quick menu's are (docs/findings/message-serials-from-file-positions.md).
/// Past the first page each row keeps its own name by its place in the whole list, so a scroll never shifts them. A row
/// whose name hasn't been fetched yet is said once it is; one whose name can't be told, or has no known text, is said by
/// its position, never by another row's name. Safe to call from several threads.</summary>
/// <remarks>
/// <para>On build 548ddc95 the lists are <c>BTL_SkillSelect</c> and <c>BTL_ItemSelect</c>, shown while the menus read
/// closed; they fetch a row's name with flags 9 and its description with flags 7 (#247's by-ear run of 2026-11-20).
/// That the fetch order is the cursor order on these lists is <c>[NEEDS VERIFICATION]</c> by ear.</para>
/// <para>A page fetched more than <see cref="RunGapMilliseconds"/> after the list's last focus or fetch, then entered or
/// focused at its top, starts the rows afresh, so a list opened again, for another member or on another tab, starts
/// afresh even though the game fetches its names before its cursor settles. Entering takes only the names fetched since
/// the last such gap: the Analyze screen fetches enemies' skill names with the same flags while no list is open, and
/// those are none of its rows (#920, by-ear session of 2026-11-24, Steam build 18330018). On a move by one row the game fetches the
/// row the move scrolled in along with rows it redraws, some of the page and not always all of it: the row brought in is
/// the last name fetched going down (docs/raw-sources/battle-item-list-scroll-by-ear-2026-11-22.md). Going up it is
/// taken as the first, as on the settings pages (docs/raw-sources/settings-ok-and-rows-by-ear-2026-11-21.md); for the
/// battle lists that is <c>[NEEDS VERIFICATION]</c>. When several names were fetched (the whole view again after a wrap,
/// #737) the row is named only if they match rows already known; else it is said by its position. A whole view
/// fetched again, as many names as the first page, names every row it holds, lined up by its known rows or, after a
/// wrap up, ending at the last row (<see cref="MenusFeature.BattleListViews"/>; F8 marks 18 to 20 of the by-ear session
/// of 2026-11-22, Steam build 18330018; <c>[NEEDS VERIFICATION]</c> on other lists).</para>
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.BattleLists)]
public sealed partial class BattleListFocus : IScreenObserver, ISerialResolveObserver, IScreenDetails
{
    /// <summary>The flags the battle lists fetch a row's name with.</summary>
    public const int NameFlags = 9;

    /// <summary>The flags they fetch the focused row's description with, for its help line.</summary>
    public const int DescriptionFlags = 7;

    /// <summary>How long after the list's last focus or fetch a name fetch starts a new run of rows: many frames, far
    /// less than a turn (<see cref="CursorEvents.QuietMilliseconds"/>).</summary>
    public const long RunGapMilliseconds = CursorEvents.QuietMilliseconds;

    /// <summary>The longest pause between two names of one fetch burst. In the by-ear session of 2026-11-23 (build
    /// 548ddc95, Steam 18330018) the names of one burst came at most 34 ms apart and separate bursts at least 100 ms apart
    /// (docs/raw-sources/battle-item-tabs-wrap-log-2026-11-23.md).</summary>
    public const long BurstMilliseconds = 50;

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly string namesFile;
    private readonly string descriptionsFile;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    // Each row's name serial, and the names waiting for the next focus to place.
    private readonly BattleListRows rows;
    // When the last name was fetched (#737).
    private long lastNameAt = long.MinValue / 2;
    // Each row's description by its name's serial, and the name fetched last, for the next description to pair with.
    private readonly Dictionary<int, int> descriptions = [];
    private int? lastName;
    private ScreenEvent? waiting;
    private ScreenEvent? lastFocus;
    private long lastActivity = long.MinValue / 2;
    private bool onList;
    private bool otherScreen;

    // The list's screen and the message files its names and descriptions come from.
    private readonly record struct Kind(Screen Screen, string NamesFile, string DescriptionsFile);

    // What a list reads and speaks with.
    private readonly record struct Wiring(
        MessageSerials Serials, IAnnouncer Announcer, TextCleaner Cleaner, Func<long> MillisecondsNow,
        Func<bool>? ViewsOn);

    private BattleListFocus(Kind kind, Wiring wiring)
    {
        var (screen, namesFile, descriptionsFile) = kind;
        var (serials, announcer, cleaner, millisecondsNow, viewsOn) = wiring;
        rows = new BattleListRows(viewsOn ?? (() => true));
        this.descriptionsFile = descriptionsFile;
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        Screen = screen;
        this.namesFile = namesFile;
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.millisecondsNow = millisecondsNow;
    }

    // Every battle screen known on build 548ddc95 has a BTL_ class (its lists, Order menu, Party, Reserve, confirms).
    private static bool IsBattleScreen(string screenClass) =>
        screenClass.StartsWith(ShoulderTaps.BattleMenuPrefix, StringComparison.Ordinal);

    /// <summary>The screen this one speaks.</summary>
    public Screen Screen { get; }

    /// <summary>What is said after a row's name, by the row's name serial: a skill's cost (#692 (b)), or null for none;
    /// read at each line. Null, nothing is said.</summary>
    public Func<int, string?>? RowCost { get; init; }

    /// <summary>What is said after a row's name, by the focus: how many of an item the party holds (#937), or null for
    /// none; read at each line, after <see cref="RowCost"/>. Null, nothing is said.</summary>
    public Func<ScreenEvent, string?>? FocusCost { get; private init; }

    /// <summary>Told each row's item ID and name as the row is focused (#1272), for a later banner that carries only the
    /// ID. Null, none is told.</summary>
    public Action<int, string>? ItemSeen { get; private init; }

    /// <summary>Whether the list speaks now (#260: the Synthesis list's own setting); read at each line and details
    /// press. Null, always.</summary>
    public Func<bool>? On { get; init; }

    /// <summary>The name of the tab a focus is on (#851), said on entering and on a tab switch before the row, or null
    /// when it isn't known; read at each focus. Null, a switch with the cursor where it was says nothing, as before the
    /// list's tab field was read.</summary>
    public Func<ScreenEvent, string?>? TabName { get; private init; }

    // The tab said with the current focus's line, or null.
    private string? spokenTab;

    /// <summary>The focused row's description for the details key (#247): the description fetched from the list's
    /// descriptions file right after the row's name. Null on another screen or for a row with none.</summary>
    /// <remarks>On build 548ddc95 the item list, opening, fetched each row's name then its description, row by row
    /// (name 5143, description 5916, name 5144, description 5917: the maintainer's by-ear run of 2026-11-21). The skill
    /// and Synthesis lists did too (docs/raw-sources/camp-skill-list-message-log-2026-11-29.md); the key speaking them
    /// is <c>[NEEDS VERIFICATION]</c> by ear. Their names and descriptions sit at different file positions
    /// (docs/findings/item-skill-message-serials-static.md), so positions can't pair them. The cost is not read.</remarks>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (On is { } on && !on())
        {
            return null;
        }
        int? serial = null;
        lock (gate)
        {
            if (focus.Screen == Screen && onList && rows.TryGet(focus.Index, out var name)
                && descriptions.TryGetValue(name, out var found))
            {
                serial = found;
            }
        }
        return serial is { } known ? serials.TextOf(known, cleaner) : null;
    }

    /// <summary>Speaks the focus when the list is entered or its focus moves, or waits for its row's name. Leaving the
    /// list forgets the rows its visit used; entering another screen forgets them all.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Announcement? said;
        lock (gate)
        {
            if (change.Screen != Screen)
            {
                ObserveOther(change);
                return;
            }
            said = ObserveOwn(change);
        }
        if (said is not null)
        {
            Say(said);
        }
    }

    // A change on another screen. Called under the gate.
    private void ObserveOther(ScreenEvent change)
    {
        // While another screen is current (a field menu, the title), its fetches are none of this list's. Any
        // other battle screen is the exception: backing out of it to battle's commands tells nothing, as they
        // are no screen, so it stays current until this list's cursor settles, after this list fetched its
        // names (another list in the by-ear run of 2026-11-21, the Order menu in 2026-11-29's, #1088).
        if (change.Change == ScreenChange.Entered)
        {
            Forget();
            onList = false;
            Volatile.Write(ref otherScreen, !IsBattleScreen(change.ScreenClass));
        }
        else if (change.Change == ScreenChange.Left)
        {
            Volatile.Write(ref otherScreen, false);
        }
    }

    // A change on this list: the line to say, or null for none yet. Called under the gate.
    private Announcement? ObserveOwn(ScreenEvent change)
    {
        Volatile.Write(ref otherScreen, false);
        // A tab switch the list's tab field told (#851): its cursor stays where it was with another tab.
        var tabSwitched = change.Change == ScreenChange.FocusMoved && lastFocus is { Mode: { } was }
            && change.Mode is { } shown && shown != was;
        var tab = change.Change == ScreenChange.Entered || tabSwitched ? TabName?.Invoke(change) : null;
        if (tabSwitched && change.Index == lastFocus!.Index && tab is null)
        {
            // Without its name a switch is told as before the tab field was read: by the next move.
            return null;
        }
        waiting = null;
        spokenTab = tab;
        if (change.Change == ScreenChange.Left)
        {
            LeaveList();
            return null;
        }
        var now = millisecondsNow();
        // The list fetches its names just before its cursor settles: rows fetched long before it opened came from
        // something else. Entered again while on the list (the reader turned back on) keeps them.
        if (change.Change == ScreenChange.Entered && !onList && now - lastActivity > RunGapMilliseconds)
        {
            Forget();
        }
        if (tabSwitched)
        {
            SwitchTab();
        }
        else if (rows.Place(change, lastFocus))
        {
            ForgetSpoken();
        }
        onList = true;
        lastActivity = now;
        lastFocus = change;
        rows.MarkFocused();
        return LineOrPosition(change, tabSwitched);
    }

    private void LeaveList()
    {
        onList = false;
        lastFocus = null;
        // Names fetched after this visit's last focus belong to the next visit, which fetched them already.
        if (rows.HasPending)
        {
            rows.StartRunSinceGap();
        }
        else if (rows.FocusedSinceRun)
        {
            Forget();
        }
    }

    // The rows known are the last tab's: the names fetched with the switch, if any, are this tab's page.
    private void SwitchTab()
    {
        if (rows.HasPending)
        {
            rows.StartRunFromPending();
        }
        else
        {
            Forget();
        }
    }

    // The line for a focus just taken, or null while its row's name is still to come (then it waits). Called under the
    // gate.
    private Announcement? LineOrPosition(ScreenEvent change, bool tabSwitched)
    {
        var said = LineFor(change);
        if (said is not null || change.Index < 0)
        {
            return said;
        }
        // Before any row is known the list's first names are still to come. Past them a row whose name can't
        // be told is said by its position, never left silent: a name fetched after its focus can't be told
        // from the next move's.
        if (rows.Count > 0 || tabSwitched)
        {
            return PositionLine(change);
        }
        waiting = change;
        return null;
    }

    // Forgets the rows and what hangs on them. Called under the gate.
    private void Forget()
    {
        rows.Forget();
        ForgetSpoken();
    }

    // What hangs on the rows: their descriptions, and the focus waiting for a name. Called under the gate.
    private void ForgetSpoken()
    {
        descriptions.Clear();
        lastName = null;
        waiting = null;
    }

    /// <summary>Whether this list wants the game's fetches: not while another screen is current, so the hook can skip
    /// its reads then.</summary>
    public bool Listening => !Volatile.Read(ref otherScreen);

    /// <summary>Keeps each row name the game fetches from the names file, in order, and speaks a focus that was waiting
    /// for it. Ignored while another screen is current.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (Volatile.Read(ref otherScreen))
        {
            return;
        }
        if (resolve.Flags == DescriptionFlags && serials.InFile(resolve.Serial, descriptionsFile))
        {
            lock (gate)
            {
                // A description is the row's whose name was fetched just before it; one after no name (the help line
                // fetched again) changes nothing.
                if (lastName is { } name)
                {
                    descriptions[name] = resolve.Serial;
                    lastName = null;
                }
            }
            return;
        }
        if (resolve.Flags != NameFlags || !serials.InFile(resolve.Serial, namesFile))
        {
            return;
        }
        Announcement? said = null;
        lock (gate)
        {
            var now = millisecondsNow();
            var gap = now - lastActivity > RunGapMilliseconds;
            var newBurst = now - lastNameAt > BurstMilliseconds;
            lastActivity = now;
            lastNameAt = now;
            lastName = resolve.Serial;
            if (rows.IsEmpty)
            {
                descriptions.Clear();
            }
            rows.Fetched(resolve.Serial, gap, newBurst);
            if (waiting is { } focus && (said = LineFor(focus)) is not null)
            {
                waiting = null;
                rows.MarkFocused();
            }
        }
        if (said is not null)
        {
            Say(said);
        }
    }

    // The line for a focus whose row's name has been fetched, or null while it hasn't. Called under the gate.
    // A row's cost is said only with its name: one said by its position has no name serial to go by.
    private Announcement? LineFor(ScreenEvent focus)
    {
        if (!rows.TryGet(focus.Index, out var row))
        {
            return null;
        }
        var name = serials.TextOf(row, cleaner);
        if (name is not null && focus.RowItemId is { } id)
        {
            ItemSeen?.Invoke(id, name);
        }
        return Line(focus, name, name is null ? null : RowCost?.Invoke(row) ?? FocusCost?.Invoke(focus));
    }

    // The line for a focus whose row's name can't be told: its position alone.
    private Announcement PositionLine(ScreenEvent focus) => Line(focus, null, null);

    // Speaks a line, unless the list is off.
    private void Say(Announcement line)
    {
        if (On?.Invoke() != false)
        {
            announcer.Announce(line);
        }
    }

    private Announcement Line(ScreenEvent focus, string? name, string? cost)
    {
        var item = spokenTab is { } tab ? $"{tab}, {focus.Positioned(name, cost)}" : focus.Positioned(name, cost);
        return new Announcement(focus.Change == ScreenChange.Entered ? $"{Screen.Name}, {item}" : item, Interrupt: true);
    }
}
