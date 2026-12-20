using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Item screen's focus (#216): on entering the item list, "Item", the tab's name when known, the
/// focused row's name when known and its position; then each move's name and position ("n of total", or "n" when the
/// game's count can't be read), and on a tab switch the tab's name first, each cutting off the last; the same on the
/// party-member target list, without the heading. A row's name is the name the game fetched by serial for its place in
/// the view (<see cref="FetchedRows"/>), equipment from <see cref="MessageSerials.EquipmentNames"/>; a row whose name has
/// no known text is said by its position. The tab is told by its rows' item or equipment names, or, when they say none,
/// by its place next to the last tab (<see cref="ListTabs"/>). The first target row is the protagonist, by his typed name
/// (<see cref="ProtagonistName"/>); a row after it is named from the party members the list fetches after its rows, in
/// that order <c>[NEEDS VERIFICATION]</c> by ear. While <see cref="CountsOn"/>, a named row's count follows its name,
/// from the focused row's second value (<see cref="ScreenEvent.RowId"/>, <see cref="CampItemRows"/>, #158); that it is
/// the count on the equipment tabs too is <c>[NEEDS VERIFICATION]</c> by ear. Safe to call from several threads.
/// </summary>
/// <remarks>Classes on build 548ddc95: <c>ItemMenuChoice</c> and <c>ItemCharaSelChoice</c>, the list and the target
/// (docs/raw-sources/screen-class-session-2026-11-17.md). Each opening, tab switch and move fetches the rows on view
/// (flags 9), a run of small serials (2 to 21), then the eight tab names (serials 1369 to 1379, flags 2) in tab order;
/// the item name groups per tab are in docs/raw-sources/menus-by-ear-session-message-log-2026-11-22.md.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ItemMenu)]
public sealed class ItemFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    /// <summary>The flags the list fetches a row's name with.</summary>
    public const int NameFlags = 9;

    /// <summary>The flags the list fetches a row's description with.</summary>
    public const int DescriptionFlags = 7;

    /// <summary>Whether the details key says a row's description, from its setting; on when not given.</summary>
    public Func<bool> DescriptionsOn { get; init; } = () => true;

    /// <summary>The equipment tables (#932): an equipment row's details say its stats before its description, as the
    /// Equipment item list's do (<see cref="EquipmentStatWords.Stats"/>), found by the row's name label's hash
    /// (docs/findings/equipment-tables-names-and-stats.md). Null says none.</summary>
    public IEquipmentItems? Equipment { get; init; }

    /// <summary>Whether <see cref="Equipment"/>'s stats are said, from their testing setting: that they are the numbers
    /// the Item screen shows is <c>[NEEDS VERIFICATION]</c> by ear. Off when not given.</summary>
    public Func<bool> StatsOn { get; init; } = () => false;

    // The tab names, Item_Tab_01 to _11, in System_Message.msg (item-equipment-menu-names-from-resolves.md), and the
    // eight the list shows in tab order: Use, Exchange, Key Items, Information, Weapons, Armour, Gear, Accessories.
    private const int FirstTabSerial = 1369;
    private const int LastTabSerial = 1379;
    private static readonly int[] TabSerials = [1369, 1371, 1372, 1379, 1374, 1375, 1376, 1377];
    private static readonly HashSet<int> NamedTabs = [0, 1, 2, 3];
    private const int FirstEquipmentTab = 4;

    // Serials below System_Message.msg's first are the small run fetched after the rows, not rows.
    private const int FirstRowSerial = 1142;

    /// <summary>The Item list, by its owner's class on build 548ddc95.</summary>
    public static Screen List { get; } = new("Item", CampItemRows.ScreenClass);

    /// <summary>The party-member target list, by its owner's class on build 548ddc95.</summary>
    public static Screen Target { get; } = new("Item target", "ItemCharaSelChoice@ope@ui@app");

    /// <summary>Both Item screens.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [List, Target];

    private readonly IAnnouncer announcer;
    private readonly MessageSerials? serials;
    private readonly TextCleaner? cleaner;
    private readonly FetchedRows rows = new(List.ScreenClass);
    private readonly ListTabs tabs;
    private readonly Lock gate = new();
    private string? tabToSay;
    // A tab switch that moved the focus, told by the menu screens' next move: a first focus on the tab's list (#1082).
    private bool switchToSay;
    // The row a same-row tab switch has just said, from that input: the menu screens tell its change of count (#158)
    // as a move, which would say the row again without its tab.
    private int? saidSameRow;
    // The list row last said, so a focus "move" to it that only changed its count (#158) stays quiet with counts off.
    private int? saidRow;
    private readonly MemberRun party = new();

    private readonly RowDescriptions? descriptions;

    /// <summary>The Item screens spoken by position alone.</summary>
    public ItemFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
        tabs = new ListTabs(TabSerials.Length, NamedTabs, TabOfRow);
    }

    /// <summary>The Item screens with each list row named from the item names the game fetched.</summary>
    public ItemFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
        : this(announcer)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.cleaner = cleaner;
        descriptions = new RowDescriptions(serials);
    }

    /// <summary>Speaks the focus when an Item screen is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is null || !Screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered && change.Screen == List ? $"{List.Name}, " : "";
        if (change.Screen != List)
        {
            announcer.Announce(new Announcement(heading + TargetLine(change), Interrupt: true));
            return;
        }
        string? tab;
        bool switched;
        lock (gate)
        {
            if (change.Change == ScreenChange.FocusMoved && saidSameRow == change.Index)
            {
                saidSameRow = null;
                return;
            }
            // With counts off, a change of the row's second value alone isn't news: the row was said already.
            if (change.Change == ScreenChange.FocusMoved && !switchToSay && !CountsOn() && saidRow == change.Index)
            {
                return;
            }
            saidRow = change.Index;
            tab = tabToSay;
            switched = switchToSay;
            tabToSay = null;
            switchToSay = false;
        }
        var focus = switched ? change with { SayPositions = SayPositions(true) } : change;
        announcer.Announce(new Announcement(heading + RowLine(tab, focus), Interrupt: true));
    }

    /// <summary>Takes each row name the game fetches, and notes the tab names that end the list's batch.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (serials is null)
        {
            return;
        }
        if (party.Fetched(serials, resolve))
        {
            return;
        }
        if (resolve.Serial is >= FirstTabSerial and <= LastTabSerial)
        {
            rows.Marked();
        }
        else if (resolve.Flags == DescriptionFlags && (serials.InFile(resolve.Serial, MessageSerials.ItemDescriptions)
            || serials.InFile(resolve.Serial, MessageSerials.EquipmentDescriptions)))
        {
            descriptions!.Described(resolve.Serial);
        }
        else if (resolve.Flags == NameFlags && (serials.InFile(resolve.Serial, MessageSerials.ItemNames)
            || (resolve.Serial >= FirstRowSerial && !InSystemFiles(resolve.Serial))))
        {
            rows.Fetched(resolve.Serial);
        }
    }

    /// <summary>The focused row's description for the details key (#907): the description the game fetched with the
    /// row's name's label (<see cref="RowDescriptions"/>), an item's or a piece of equipment's, after a piece of
    /// equipment's stats while <see cref="StatsOn"/> (#932). Null on another screen, for a row with neither, or when it is
    /// off.</summary>
    /// <remarks>On build 548ddc95 (Steam build 18330018) the list's opening batch fetches each row's name (flags 9) and
    /// then its description (flags 7), top row first
    /// (docs/findings/item-equipment-menu-names-from-resolves.md). Whether a step that scrolls the view by one row fetches
    /// the new row's description too is <c>[NEEDS VERIFICATION]</c>; one that doesn't says no more.</remarks>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (serials is null || focus.Screen != List || !DescriptionsOn() || rows.SerialAt(focus.Index) is not { } name)
        {
            return null;
        }
        var stats = StatsOn() && Equipment is { } items ? EquipmentStatWords.Stats(EquipmentStatWords.Named(serials, items, name)) : null;
        var text = descriptions!.Of(name) is { } description ? serials.TextOf(description, cleaner!) : null;
        return stats is null ? text : text is null ? stats : $"{stats} {text}";
    }

    /// <summary>Takes the list's view from each settled cursor input, before the menu screens tell it, and says a tab
    /// switch that leaves the focus on its row, which they don't tell.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            saidSameRow = null;
        }
        if (serials is null || rows.Cursor(input) is not { } view)
        {
            return;
        }
        if (view.NewVisit)
        {
            tabs.Reset();
        }
        if (!view.Switched)
        {
            return;
        }
        var tab = view.Tabbed && tabs.Showing(view.Rows) is { } shown ? serials.TextOf(TabSerials[shown], cleaner!) : null;
        if (view.SameRow)
        {
            var change = new ScreenEvent(ScreenChange.FocusMoved, List, List.ScreenClass, input.Index, input.Count)
            {
                SayPositions = SayPositions(true),
                RowId = input.RowId,
            };
            lock (gate)
            {
                saidSameRow = input.Index;
            }
            announcer.Announce(new Announcement(RowLine(tab, change), Interrupt: true));
            return;
        }
        lock (gate)
        {
            tabToSay = tab;
            switchToSay = true;
        }
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read; the target list's row 0
    /// says it, since his name isn't a message.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>Whether a row says "of total" (#664) on a tab switch, asked as a first focus (#1082): the switch shows
    /// the tab's list afresh, as entering does. On by default.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    // "<member>, n of total": row 0 is the protagonist, by his typed name, and row n the n-th party member the list last
    // fetched.
    private string TargetLine(ScreenEvent change)
    {
        if (change.Index == 0)
        {
            targetUnit = MemberRanks.ProtagonistUnit;
            return change.Positioned([ProtagonistName?.Invoke(), .. Vitals(MemberRanks.ProtagonistUnit)]);
        }
        var serial = party.At(change.Index);
        var name = serial is { } known ? serials?.TextOf(known, cleaner!) : null;
        var unit = serial is { } member ? PartyMember.UnitOfName(serials?.FindBySerial(member)?.Label) : null;
        targetUnit = unit ?? 0;
        var vitals = name is null || unit is not { } found ? [] : Vitals(found);
        return change.Positioned([name, .. vitals]);
    }

    // The focused target's unit, 0 when not known.
    private volatile int targetUnit;

    /// <summary>The unit the target list last focused, or null when it isn't known (#158's use result).</summary>
    public int? TargetUnit => targetUnit is var unit and > 0 ? unit : null;

    /// <summary>The party's units, for a target's HP and MP (#158); null says neither.</summary>
    public IBattleParty? PartySlots { get; init; }

    /// <summary>Whether a target row says the member's HP and MP (#158), while tested; off when not given.</summary>
    public Func<bool> VitalsOn { get; init; } = () => false;

    // Gallica's unit: her record holds placeholders (level 1, 10 HP, 100 MP), as the Party screen found (PartyFocus).
    private const int GallicaUnit = 11;

    // A target's HP and MP as the Party screen says them ("230 of 550 HP, 40 MP", #1101's PartyMember.Says without the
    // row): its unit is its name label's PCnn, row 0 the protagonist's unit 1, as on the Party screen
    // (docs/raw-sources/camp-party-reserve-rows-message-log-2026-11-30.md). That the target list fetches the same
    // CharaName_PCnn labels is [NEEDS VERIFICATION] by ear. The max HP is known only once a battle hit has shown it, so
    // outside that it says the HP alone.
    private IReadOnlyList<string?> Vitals(int unit) =>
        VitalsOn() && unit != GallicaUnit && PartySlots?.Member(unit) is { } member
            ? [$"{HpWording.Of(member.Hp, member.HpMax)} HP",
                member.Mp is { } mp ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{mp} MP") : null]
            : [];

    /// <summary>Whether a named list row says its count after its name (#158), from its setting; off when not given.
    /// </summary>
    public Func<bool> CountsOn { get; init; } = () => false;

    // "<tab>, <row>, <count>, n of total", each left out when it isn't known; the count only after a known name, so a
    // bare number is never mistaken for a position.
    private string RowLine(string? tab, ScreenEvent change)
    {
        var name = rows.SerialAt(change.Index) is { } serial ? serials?.TextOf(serial, cleaner!) : null;
        return change.Positioned(tab, name, name is null ? null : Count(change));
    }

    // The row's count: the low byte of its second value, as battle's list reads the same row type (CampItemRows).
    private string? Count(ScreenEvent change) =>
        CountsOn() && change.RowId is { } second
            ? BattleItemRows.CountOf(second).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;

    // The tab a row name says: Exchange for CASH, Key Items for Scenario, Insects and Follower, Information for Info, Use
    // for any other item group, an equipment tab for an equipment name's kind; null for any other name.
    private int? TabOfRow(int serial)
    {
        if (serials is null)
        {
            return null;
        }
        if (EquipmentKinds.Of(serials, serial) is { } kind)
        {
            return FirstEquipmentTab + kind;
        }
        if (!serials.InFile(serial, MessageSerials.ItemNames)
            || serials.FindBySerial(serial)?.Label.Split('_') is not [_, var group, ..])
        {
            return null;
        }
        return group switch
        {
            "CASH" => 1,
            "Scenario" or "Insects" or "Follower" => 2,
            "Info" => 3,
            _ => 0,
        };
    }

    private bool InSystemFiles(int serial) =>
        serials!.InFile(serial, "message/system/System_Message.msg")
        || serials.InFile(serial, "message/system/System_Message_PC.msg");
}
