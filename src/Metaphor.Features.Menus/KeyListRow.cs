using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's "Hear the key list" row (#1174, decision 7): the read-only key rows are hidden from F2
/// until it can change keys (#1166), so Enter or A on this row, after the menu closes, says every binding as one
/// list, each as its hidden row says it ("Repeat the last line, R"), in the same order.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsMenu)]
public sealed record KeyListRow(IEnumerable<PlayerSetting> KeyRows, Func<ModSettings> Settings, IAnnouncer Announcer)
    : PlayerSetting(SettingsLayout.Controls, "Hear the key list", "Says every key and what it does, as one list."), IActionRow
{
    public override string Key => SettingsLayout.KeyListKey;

    public override string Value(ModSettings settings) => "press Enter or A";

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    // Queued, not interrupting: the menu has just said "Settings closed." (#1152).
    public void Run()
    {
        var now = Settings();
        var list = string.Join(" ", KeyRows.OfType<KeySetting>().Select(row => $"{row.Spoken}, {row.Value(now)}."));
        Announcer.Announce(new Announcement(list.Length == 0 ? "No keys." : list, Interrupt: false));
    }
}
