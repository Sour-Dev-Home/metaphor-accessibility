using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the church shop's Purify list (#2124): on entering it "Purify" and the focused row, then each move's
/// row, each cutting off the last: the item, what it becomes, the fee, the items it uses, then its position ("Cursed
/// Sword, becomes Holy Sword, 1600 money, uses 1 Incense, 1 of 2"); "Purify, nothing to purify" for an empty list. A name
/// that isn't known is left out, and an item the game's table can't purify leaves the position alone. Safe to call from
/// several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) only the row's item and fee are read live
/// (<see cref="ShopPurify"/>); the rest is the game's table's (<see cref="PurifyTable"/>), the fee picking the way when
/// an item has several. No session has logged the list, so both are
/// <c>[NEEDS VERIFICATION]</c>: the feature is tested.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopPurify)]
public sealed class ShopPurifyFocus : IScreenObserver
{
    /// <summary>What an empty list says after its name.</summary>
    public const string Empty = "nothing to purify";

    /// <summary>The list, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Purify", ShopPurify.ScreenClass);

    private readonly IAnnouncer announcer;

    public ShopPurifyFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>An item's name by its ID, or null.</summary>
    public Func<int, string?>? ItemName { get; init; }

    /// <summary>The purify table, or null until it loads.</summary>
    public Func<PurifyTable?>? Table { get; init; }

    /// <summary>Speaks the focus when the list is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        if (change.Count == 0)
        {
            announcer.Announce(new Announcement($"{Screen.Name}, {Empty}", Interrupt: true));
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + Row(change), Interrupt: true));
    }

    private string Row(ScreenEvent change)
    {
        // With no table to check it against, the item may be a misread: the position alone. An item purified more
        // than one way that the row's fee doesn't settle says its name alone.
        if (change.RowItemId is not { } item || Table?.Invoke() is not { } table || !table.Has(item))
        {
            return change.Position();
        }
        if (table.Of(item, change.RowId) is not { } purify)
        {
            return change.Positioned(ItemName?.Invoke(item));
        }
        var becomes = ItemName?.Invoke(purify.Becomes) is { } name ? $"becomes {name}" : null;
        return change.Positioned(
            ItemName?.Invoke(item), becomes, ShopAppraisalRows.Fee(purify.Fee), NeededItemWords.Uses(purify.Needs, ItemName));
    }
}
