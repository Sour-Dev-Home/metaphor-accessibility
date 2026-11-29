using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Keeps screens whose own speech is still tested, and so off by default, saying their position as an unknown
/// screen would (spec #211: a screen the mod doesn't know still speaks "n of total"), while their feature is off. Used
/// for the Skill (#215) and Party, Status and Tactics (#218) screens. Safe to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class TestedScreensFallback : IScreenObserver
{
    private readonly IReadOnlyList<Screen> screens;
    private readonly Func<bool> featureOn;
    private readonly IAnnouncer announcer;

    /// <summary>Speaks <paramref name="screens"/>' positions while <paramref name="featureOn"/> says their feature is
    /// off.</summary>
    public TestedScreensFallback(IReadOnlyList<Screen> screens, Func<bool> featureOn, IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(featureOn);
        ArgumentNullException.ThrowIfNull(announcer);
        this.screens = screens;
        this.featureOn = featureOn;
        this.announcer = announcer;
    }

    /// <summary>Speaks the position when one of the screens is entered or its focus moves and its feature is off.
    /// </summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is null || !screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0 || featureOn())
        {
            return;
        }
        announcer.Announce(new Announcement(change.Position(), Interrupt: true));
    }
}
