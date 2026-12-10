using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Akademeia's top menu (#1917): on entering it "Akademeia" and the focused row's position, then
/// each move's position ("Akademeia, 1 of 4", then "2 of 4"), each cutting off the last. Safe to call from several
/// threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the menu is <c>AcademiaTopChoice</c>, whose rows are
/// <c>academia::TOP_MENU</c> values 0 to 5, each but 0 and 4 and 5 shown only when a check passes
/// (<see cref="ChoiceIdRows.AkademeiaMenu"/>). The value is handed to the screen's layout as its <c>AcademiaMenuID</c>,
/// not fetched as a message, so the rows' names, and which value is which row, are <c>[NEEDS VERIFICATION]</c>
/// (docs/findings/follower-abilities-akademeia-party-synthesis-rows-static.md): the row read logs each value in dev mode
/// for a session to match, and the feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.AkademeiaMenu)]
public sealed class AkademeiaMenuFocus : IScreenObserver
{
    /// <summary>The menu, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Akademeia", ChoiceIdRows.AkademeiaMenu.ScreenClass);

    private readonly IAnnouncer announcer;

    public AkademeiaMenuFocus(IAnnouncer announcer)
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
