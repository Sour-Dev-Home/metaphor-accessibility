using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

// The three battle lists and how each is built: its screen, its message files, and what it says after a row's name.
public sealed partial class BattleListFocus
{
    /// <summary>Battle's skill list, by its owner's class on build 548ddc95 (#247).</summary>
    public static Screen SkillList { get; } = new("Skills", "BTL_SkillSelect@ope@ui@app", OutsideMenus: true);

    /// <summary>Battle's item list, by its owner's class on build 548ddc95 (#247).</summary>
    public static Screen ItemList { get; } = new("Items", BattleItemRows.ScreenClass, OutsideMenus: true);

    /// <summary>Battle's Synthesis list, by its owner's class on build 548ddc95 (#260), which fetches its rows' names and
    /// descriptions as the skill list does (docs/findings/battle-synthesis-list-static.md).</summary>
    public static Screen SynthesisList { get; } =
        new("Synthesis", "BTL_SyentesisSkillList@ope@ui@app", OutsideMenus: true);

    /// <summary>The skill list, its names from the skill names file, timed by <paramref name="millisecondsNow"/>;
    /// <paramref name="viewsOn"/> says whether a whole view fetched again names its rows (#737,
    /// <see cref="MenusFeature.BattleListViews"/>), on when null.</summary>
    /// <remarks><paramref name="rowCost"/> is <see cref="RowCost"/>.</remarks>
    public static BattleListFocus Skills(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow,
        Func<bool>? viewsOn = null, Func<int, string?>? rowCost = null) =>
        new(new Kind(SkillList, MessageSerials.SkillNames, MessageSerials.SkillDescriptions),
            new Wiring(serials, announcer, cleaner, millisecondsNow, viewsOn))
        {
            RowCost = rowCost,
        };

    /// <summary>The Synthesis list (#260), its names and descriptions from the skill files, as <see cref="Skills"/>,
    /// speaking only while <paramref name="on"/> (<see cref="On"/>).</summary>
    public static BattleListFocus Synthesis(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow,
        Func<bool>? viewsOn, Func<int, string?>? rowCost, Func<bool> on) =>
        new(new Kind(SynthesisList, MessageSerials.SkillNames, MessageSerials.SkillDescriptions),
            new Wiring(serials, announcer, cleaner, millisecondsNow, viewsOn))
        {
            RowCost = rowCost,
            On = on,
        };

    /// <summary>Battle's Order, Party, Synthesis view, by its owner's class on build 548ddc95 (#1917): a member's Synthesis
    /// list, its rows Synthesis IDs (<see cref="ChoiceIdRows.PartySynthesis"/>). That it fetches its rows' names and
    /// descriptions as the Synthesis list does is <c>[NEEDS VERIFICATION]</c>
    /// (docs/findings/follower-abilities-akademeia-party-synthesis-rows-static.md).</summary>
    public static Screen PartySynthesisList { get; } =
        new("Party Synthesis", ChoiceIdRows.PartySynthesis.ScreenClass, OutsideMenus: true);

    /// <summary>The Party screen's Synthesis view (#1917), its names and descriptions from the skill files, as
    /// <see cref="Synthesis"/>, speaking only while <paramref name="on"/> (<see cref="On"/>).</summary>
    public static BattleListFocus PartySynthesis(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow,
        Func<bool>? viewsOn, Func<bool> on) =>
        new(new Kind(PartySynthesisList, MessageSerials.SkillNames, MessageSerials.SkillDescriptions),
            new Wiring(serials, announcer, cleaner, millisecondsNow, viewsOn))
        {
            On = on,
        };

    /// <summary>The item list's tab names, <c>CommandBattle_IT_CATEGORY_01</c> to <c>_05</c>, which the list fetches as
    /// it opens; tab n is the n-th, <c>[NEEDS VERIFICATION]</c> (docs/findings/battle-item-list-tab-index-static.md).
    /// </summary>
    public const int FirstItemTabSerial = 2085;

    /// <summary>How many item tabs there are.</summary>
    public const int ItemTabs = 5;

    /// <summary>The item list, its names from the item names file, timed by <paramref name="millisecondsNow"/>;
    /// <paramref name="viewsOn"/> as for <see cref="Skills"/>.</summary>
    public static BattleListFocus Items(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow,
        Func<bool>? viewsOn = null) =>
        Items(serials, announcer, cleaner, millisecondsNow, viewsOn, tabsOn: null);

    /// <summary>The item list as <see cref="Items(MessageSerials, IAnnouncer, TextCleaner, Func{long}, Func{bool}?)"/>,
    /// whose tabs say their names while <paramref name="tabsOn"/> (#851): the tab the list's tab field
    /// (<see cref="ScreenEvent.Mode"/>, <see cref="ScreenModes"/>) holds, by <see cref="FirstItemTabSerial"/>.</summary>
    /// <remarks>While <paramref name="countsOn"/> (#937), a row's count follows its name: the low byte of the focused
    /// row's second value (<see cref="ScreenEvent.RowId"/>, <see cref="BattleItemRows"/>), said as a bare number, and
    /// nothing when the hook couldn't read it. Null, none is said. <paramref name="itemSeen"/> is told each focused row's
    /// item ID and name (#1272).</remarks>
    public static BattleListFocus Items(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow,
        Func<bool>? viewsOn, Func<bool>? tabsOn, Func<bool>? countsOn = null, Action<int, string>? itemSeen = null) =>
        new(new Kind(ItemList, MessageSerials.ItemNames, MessageSerials.ItemDescriptions),
            new Wiring(serials, announcer, cleaner, millisecondsNow, viewsOn))
        {
            ItemSeen = itemSeen,
            TabName = tabsOn is null ? null
                : focus => tabsOn() && focus.Mode is { } tab && tab is >= 0 and < ItemTabs
                    ? serials.TextOf(FirstItemTabSerial + tab, cleaner)
                    : null,
            FocusCost = countsOn is null ? null
                : focus => countsOn() && focus.RowId is { } second
                    ? BattleItemRows.CountOf(second).ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : null,
        };
}
