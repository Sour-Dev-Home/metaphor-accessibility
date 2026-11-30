using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's "Replay tips" row (#1109, ADR 0029): Enter or A on it forgets every first-time tip
/// (<see cref="TipStore.Replay"/>), closes the menu and says so.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsMenu)]
public sealed record ReplayTipsRow(TipStore Tips, IAnnouncer Announcer)
    : PlayerSetting(
        PlayerSettings.SectionOf("speech"), "Replay tips", "Says every first-time tip again at its trigger."), IActionRow
{
    /// <summary>The sub-group it sits in, with the settings menu's own rows (#1098, #1123).</summary>
    public const string Group = "Mod settings and keys";

    /// <summary>The rows with this one after the last row of its sub-group, so its section stays together; at the end
    /// when the sub-group has no row.</summary>
    public static IReadOnlyList<PlayerSetting> Into(IReadOnlyList<PlayerSetting> rows, ReplayTipsRow row)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(row);
        var last = -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Section == row.Section && rows[i].SubGroup == row.SubGroup)
            {
                last = i;
            }
        }
        return last < 0 ? [.. rows, row] : [.. rows.Take(last + 1), row, .. rows.Skip(last + 1)];
    }

    public override string Value(ModSettings settings) => "press Enter or A";

    public override SettingChange? Change(ModSettings settings, int steps) => null;

    // Queued, not interrupting: the menu has just said "Settings closed." (#1152), which an interrupt would cut off.
    public void Run() => Announcer.Announce(new Announcement(
        Tips.Replay() ? "Tips will be said again." : "Not saved.", Interrupt: false));
}
