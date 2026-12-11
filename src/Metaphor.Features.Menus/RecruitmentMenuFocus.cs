using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the recruitment menu (#1917): on entering it "Recruitment menu" and the focused row's position, then
/// each move's position ("Recruitment menu, 1 of 2", then "2 of 2"), each cutting off the last. Safe to call from
/// several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the menu is <c>RecruitmentPlaceChoice</c>, whose two rows are always
/// values 0 and 1, each handed to its row's layout (<c>RecruitmentMenuLayout</c>) as <c>MenuID</c>, not fetched as a
/// message. Where the menu opens and its rows' names are <c>[NEEDS VERIFICATION]</c>
/// (docs/findings/recruitment-menu-rows-static.md): dev mode logs the values for a session to match, and the feature is
/// tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.RecruitmentMenu)]
public sealed class RecruitmentMenuFocus : IScreenObserver
{
    /// <summary>The menu, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Recruitment menu", CursorScreens.RecruitmentClass);

    private readonly IAnnouncer announcer;

    public RecruitmentMenuFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Speaks the focus when the menu is entered or its focus moves.</summary>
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
