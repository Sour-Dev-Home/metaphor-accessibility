using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The game's keys as each menu screen first opens (#1029, #2065): a first-time tip (#1109, ADR 0029,
/// <see cref="TipStore"/>) for each screen and device, in the names of the device last used (<see cref="ScreenKeys.GameTip"/>),
/// queued after the screen's own line. It is marked heard only once spoken in full, and "Replay tips" says it again; the
/// help key says it on demand. One held back by a voice is said only if its screen is still up (#2490). The mod's keys are another tip (<see cref="MenuKeysOnOpen"/>). The title screen is left
/// out, as there. The idea of each menu saying its keys as it opens comes from Unseen Desire 0.1.8
/// (<see cref="ScreenKeys"/>, CREDITS.md); the idea only, no code. Safe to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.ScreenKeysOnOpen)]
public sealed class ScreenKeysOnOpen : IScreenObserver
{
    private readonly Func<(string Id, string Line)?> tip;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> menusOpen;
    private readonly Screen titleScreen;
    private readonly TipStore tips;
    private readonly Func<ScreenEvent, bool> stillUp;

    /// <param name="tip">The tip for the screen now and the device last used, read as the screen is entered; null for
    /// none.</param>
    /// <param name="announcer">Where it is said, queued after the screen's line.</param>
    /// <param name="menusOpen">Whether the game's menus read open now.</param>
    /// <param name="titleScreen">The title screen, left out.</param>
    /// <param name="tips">The first-time tips' store, which remembers it was said.</param>
    /// <param name="stillUp">Whether the screen an event told of is still up, asked if the tip was held back
    /// (<see cref="TipLine.Fits"/>).</param>
    public ScreenKeysOnOpen(
        Func<(string Id, string Line)?> tip, IAnnouncer announcer, Func<bool> menusOpen, Screen titleScreen,
        TipStore tips, Func<ScreenEvent, bool> stillUp)
    {
        ArgumentNullException.ThrowIfNull(tip);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(menusOpen);
        ArgumentNullException.ThrowIfNull(titleScreen);
        ArgumentNullException.ThrowIfNull(tips);
        this.tip = tip;
        this.announcer = announcer;
        this.menusOpen = menusOpen;
        this.titleScreen = titleScreen;
        ArgumentNullException.ThrowIfNull(stillUp);
        this.tips = tips;
        this.stillUp = stillUp;
    }

    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        // The level-up points come after a battle, where the menus read closed, and first show the stats alone: their
        // keys are said once there are points to put in (#2101,
        // docs/findings/level-up-point-distribution-choice-static.md, "The headings and keys").
        var due = change.Screen == LevelUpFocus.Screen
            ? change.Change != ScreenChange.Left && change.LevelUp is { Distributing: true }
            : menusOpen() && change.Change == ScreenChange.Entered && change.Screen != titleScreen;
        if (!due || tip() is not { } now)
        {
            return;
        }
        tips.Say(now.Id, now.Line, announcer, fits: () => stillUp(change));
    }
}
