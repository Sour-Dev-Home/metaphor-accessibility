using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the base's cooking list (#1917): on entering it "Cooking" and the focused row's position, then each
/// move's position ("Cooking, 1 of 5", then "2 of 5"); "Cooking, nothing to cook" when it opens empty. Each line cuts
/// off the last. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the list is <c>CookingChoice</c>; its rows are the dishes the
/// player can cook, as 8-byte <c>datItemContents_tag</c>s, item ID first (docs/findings/cooking-list-and-confirm-rows-static.md).
/// Whether the list fetches its dishes' names by serial, as the shop lists do, is <c>[NEEDS VERIFICATION]</c>: each row
/// also shows up to three ingredients, whose names would interleave with the dishes', so the mod doesn't take fetched
/// names yet. Dev mode logs the rows for a session to match, and the feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.CookingList)]
public sealed class CookingFocus : IScreenObserver
{
    /// <summary>What an empty list says after its name.</summary>
    public const string Empty = "nothing to cook";

    /// <summary>The list, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Cooking", CursorScreens.CookingClass);

    private readonly IAnnouncer announcer;

    public CookingFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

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
        announcer.Announce(new Announcement(heading + change.Positioned(), Interrupt: true));
    }
}
