using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks a follower's detail screen as it opens from the Followers list (#1917): "Follower details" and the
/// follower on the list's focused row, as the list says it ("Follower details, Name, Archetype, rank 8"), cutting off
/// the last line. The screen has no rows, so nothing is said after it opens. Safe to call from several threads.
/// </summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the screen is <c>CooperationDetailChoice</c>, whose cursor is given
/// no rows; that it opens on the focused row's follower, and that it logs a settled cursor as it opens, are
/// <c>[NEEDS VERIFICATION]</c> (docs/findings/virtue-and-follower-detail-screens-have-no-rows-static.md): the feature is
/// tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.FollowerDetail)]
public sealed class FollowerDetailFocus : IScreenObserver
{
    /// <summary>The follower detail screen, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Follower details", "CooperationDetailChoice@ope@ui@app");

    private readonly Func<string?> follower;
    private readonly IAnnouncer announcer;

    /// <param name="follower">The follower on the Followers list's focused row, read as the screen opens; null when
    /// unknown.</param>
    /// <param name="announcer">Where the line is said.</param>
    public FollowerDetailFocus(Func<string?> follower, IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(follower);
        ArgumentNullException.ThrowIfNull(announcer);
        this.follower = follower;
        this.announcer = announcer;
    }

    /// <summary>Speaks the screen and its follower when it is entered.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change != ScreenChange.Entered)
        {
            return;
        }
        var line = follower() is { } who ? $"{Screen.Name}, {who}" : Screen.Name;
        announcer.Announce(new Announcement(line, Interrupt: true));
    }
}
