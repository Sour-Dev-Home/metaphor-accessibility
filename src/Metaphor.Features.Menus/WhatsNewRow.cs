using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's "Hear what's new" row (#2078): Enter or A on it closes the menu and says again, at
/// once, what the update said (<see cref="WhatsNewMessage"/>), or that there is nothing.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsMenu)]
public sealed record WhatsNewRow(
    WhatsNewFile? File, Func<ModSettings> Settings, Func<InputDevice?> Device, IAnnouncer Announcer)
    : PlayerSetting(SettingsLayout.Help, "Hear what's new", "Says again what changed in this version."), IActionRow
{
    /// <summary>Placed in Help and tips by <see cref="SettingsLayout"/>.</summary>
    public override string Key => SettingsLayout.WhatsNewKey;

    public override string Value(ModSettings settings) => "press Enter or A";

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    public void Run()
    {
        if (WhatsNewMessage.Replay(File, Settings(), Device(), Announcer) is null)
        {
            Announcer.Announce(new Announcement("Nothing new to say.", Interrupt: false));
        }
    }
}
