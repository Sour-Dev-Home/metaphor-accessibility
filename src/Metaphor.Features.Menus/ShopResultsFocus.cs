using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the results after an appraisal (#2124): "Items received" as they open, then each row's item and its
/// position ("Items received, Old Sword, 1 of 2"). A name that isn't known is left out. Safe to call from several
/// threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the rows' items are read where
/// <see cref="ShopPurify.ResultItem"/> says; no session has logged the screen, so they, and whether purifying opens it
/// too, are <c>[NEEDS VERIFICATION]</c>: the feature is tested.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopResults)]
public sealed class ShopResultsFocus : IScreenObserver
{
    /// <summary>The results, by their owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Items received", ShopPurify.ResultClass);

    private readonly IAnnouncer announcer;

    public ShopResultsFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>An item's name by its ID, or null.</summary>
    public Func<int, string?>? ItemName { get; init; }

    /// <summary>Speaks the focus when the results open or their focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        var name = change.RowItemId is { } item ? ItemName?.Invoke(item) : null;
        announcer.Announce(new Announcement(heading + change.Positioned(name), Interrupt: true));
    }
}
