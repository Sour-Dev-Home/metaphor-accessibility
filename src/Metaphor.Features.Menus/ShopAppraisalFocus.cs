using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the shop's Appraise list (#1917): on entering it "Appraisal" and the focused row, then each move's
/// row, each cutting off the last: the row's item, named as the Buy list names its rows (the n-th name its view fetched
/// by serial, <see cref="FetchedRows"/>), its fee from its record (<see cref="ShopAppraisalRows"/>), then its position
/// ("Old Sword, 300 money, 1 of 2"); "Appraisal, nothing to appraise" for an empty list. Each part is left out when it
/// isn't known. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the list opened with no rows (<c>count=0</c>) in the 2026-11-22
/// session's cursor log, fetching only its <c>Shop_Other_03</c> column label. It shares <c>ItemShopLayout</c> with the
/// Buy list (docs/findings/shop-appraisal-and-equip-pick-rows-static.md), so that it fetches its rows' names with flags
/// 8 as the Buy list does, and that the fee is the value the screen shows, are <c>[NEEDS VERIFICATION]</c>: the feature
/// is tested.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopAppraisal)]
public sealed class ShopAppraisalFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver
{
    /// <summary>What an empty list says after its name.</summary>
    public const string Empty = "nothing to appraise";

    /// <summary>The Appraise list, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Appraisal", ShopAppraisalRows.ScreenClass);

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly FetchedRows rows = new(Screen.ScreenClass);

    public ShopAppraisalFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>Speaks the focus when the list is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        if (change.Count == 0)
        {
            announcer.Announce(new Announcement($"{Screen.Name}, {Empty}", Interrupt: true));
            return;
        }
        var name = rows.SerialAt(change.Index) is { } serial ? serials.TextOf(serial, cleaner) : null;
        announcer.Announce(new Announcement(
            heading + change.Positioned(name, ShopAppraisalRows.Fee(change.RowId)), Interrupt: true));
    }

    /// <summary>Takes each row name the game fetches; the shop's prompts and column labels, from the system message
    /// files, are not rows.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags == ShopFocus.NameFlags && !ShopFocus.InSystemFiles(serials, resolve.Serial))
        {
            rows.Fetched(resolve.Serial);
        }
    }

    /// <summary>Takes the list's view from each settled cursor input, before the menu screens tell it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        rows.Cursor(input);
    }
}
