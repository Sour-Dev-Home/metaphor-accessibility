using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the confirm the cooking list opens for a dish (#1917): on entering it "Cook this?" and the focused
/// row's position, then each move's position ("Cook this?, 1 of 2", then "2 of 2"), each cutting off the last. Safe to
/// call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the confirm is <c>CookingComfirmChoice</c>, whose two rows hand
/// <c>CookingFlag</c> 0 and 1 to its layout and fetch no message, so which row is yes and their names are
/// <c>[NEEDS VERIFICATION]</c> (docs/findings/cooking-list-and-confirm-rows-static.md): the feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.CookingConfirm)]
public sealed class CookingConfirmFocus : IScreenObserver
{
    /// <summary>The confirm, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Cook this?", CursorScreens.CookingConfirmClass);

    private readonly IAnnouncer announcer;

    public CookingConfirmFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Speaks the focus when the confirm is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + change.Positioned(), Interrupt: true));
    }
}
