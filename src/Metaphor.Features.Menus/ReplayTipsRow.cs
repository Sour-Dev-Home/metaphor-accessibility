using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's "Replay tips" row (#1109, ADR 0029): Enter or A on it forgets every first-time tip
/// (<see cref="TipStore.Replay"/>), closes the menu and says so.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsMenu)]
public sealed record ReplayTipsRow(TipStore Tips, IAnnouncer Announcer)
    : PlayerSetting(
        SettingsLayout.Help, "Replay tips", "Says every first-time tip again at its trigger."), IActionRow
{
    /// <summary>Placed in Start and in Help and tips by <see cref="SettingsLayout"/> (#1174).</summary>
    public override string Key => SettingsLayout.ReplayTipsKey;

    public override string Value(ModSettings settings) => "press Enter or A";

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    // Queued, not interrupting: the menu has just said "Settings closed." (#1152), which an interrupt would cut off.
    public void Run() => Announcer.Announce(new Announcement(
        Tips.Replay() ? "Tips will be said again." : "Not saved.", Interrupt: false));
}
