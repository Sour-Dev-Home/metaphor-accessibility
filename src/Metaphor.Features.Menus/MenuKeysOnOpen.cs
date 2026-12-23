using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says the mod's keys for menus as the game's menus open (#1029, the mod-keys half): as a first-time tip
/// (#1109, <see cref="TipStore"/>), so on the first opening only, until "Replay tips"; queued after the first screen's own line, such as "Keys in menus. Read the focused item's details: F3, or R3 on the
/// pad." The keys are the help key's, those of every menu (<see cref="KeyHelp.GeneralKeysIn"/>), so they follow a rebinding and a feature turned off.
/// The title screen is left out: the welcome and the first-launch setup speak there. The game's own prompt bar isn't
/// read yet; that needs a finding (#1029). The idea of each menu saying its keys as it opens comes from Unseen Desire
/// 0.1.8, a Persona 5 Royal accessibility mod (heavenay.com/unseenDesire, GPL-3.0 per its docs, source not published),
/// from its release notes (docs/raw-sources/unseen-desire-0.1.8-2026-11-25.md); the idea only, no code (CREDITS.md).
/// Safe to call from several threads.</summary>
/// <remarks>An opening is the first screen entered while the game's menus read open, and a closing the screen left
/// when they read closed (<see cref="MenuScreens.MenusRead"/>, docs/raw-sources/menus-open-session6-2026-11-17.md).
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.MenuKeysOnOpen)]
public sealed class MenuKeysOnOpen : IScreenObserver
{
    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "menu-keys";

    private readonly TipStore tips;
    private readonly Func<string?> keys;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> menusOpen;
    private readonly Screen titleScreen;
    private int said;

    /// <param name="keys">The keys line for menus, read when said; null or empty for none.</param>
    /// <param name="announcer">Where it is said, queued after the screen's line.</param>
    /// <param name="menusOpen">Whether the game's menus read open now.</param>
    /// <param name="titleScreen">The title screen, left out.</param>
    /// <param name="tips">The first-time tips' store, which remembers the keys were said.</param>
    public MenuKeysOnOpen(
        Func<string?> keys, IAnnouncer announcer, Func<bool> menusOpen, Screen titleScreen, TipStore tips)
    {
        ArgumentNullException.ThrowIfNull(tips);
        this.tips = tips;
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(menusOpen);
        ArgumentNullException.ThrowIfNull(titleScreen);
        this.keys = keys;
        this.announcer = announcer;
        this.menusOpen = menusOpen;
        this.titleScreen = titleScreen;
    }

    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (!menusOpen())
        {
            // The menus closed: the next opening says the keys again.
            Interlocked.Exchange(ref said, 0);
            return;
        }
        if (change.Change != ScreenChange.Entered || change.Screen == titleScreen ||
            Interlocked.Exchange(ref said, 1) != 0)
        {
            return;
        }
        // A tip (#1109): the first opening only, not every one, until "Replay tips".
        tips.Say(TipId, keys(), announcer, fits: menusOpen);
    }
}
