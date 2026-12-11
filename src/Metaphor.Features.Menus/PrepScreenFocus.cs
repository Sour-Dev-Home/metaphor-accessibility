using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the prep screen a quest's details lead to before setting out (#1917): on entering it "Prep screen"
/// and the focused row's position, then each move's position ("Prep screen, 1 of 3", then "2 of 3"), each cutting off
/// the last. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the screen is <c>SortieMenuChoice</c>, whose three rows are always
/// <c>SORTIE_MENU</c> values 0, 1 and 2 in that order. Each value is handed to its row's layout as <c>SortieID</c>, not
/// fetched as a message, so the rows' names are <c>[NEEDS VERIFICATION]</c> (docs/findings/prep-screen-rows-static.md):
/// dev mode logs the values for a session to match, and the feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.PrepScreen)]
public sealed class PrepScreenFocus : IScreenObserver
{
    /// <summary>The prep screen, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Prep screen", CursorScreens.PrepClass);

    private readonly IAnnouncer announcer;

    public PrepScreenFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Speaks the focus when the screen is entered or its focus moves.</summary>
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
