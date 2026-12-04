using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The extras of the mod's own spoken settings menu (#754), each with its own on/off key in the settings file
/// (#661, #784): split from <see cref="MenusFeature"/> to keep that file short (#1393). The menu itself is
/// <see cref="MenusFeature.SettingsMenu"/>; <see cref="MenusModule"/> lists these with it.</summary>
public enum SettingsMenuFeature
{
    /// <summary>The settings menu's layout line as it opens (#927).</summary>
    [SettingKey("speech", "settingsMenuIntro", "Settings menu layout", Testing = true, Order = 1235, Description =
        "As the mod's settings menu opens, its sections and the keys that move between them. Needs `settingsMenu`.")]
    SettingsMenuIntro,

    /// <summary>The game's volume lowered while the settings menu is open (#927).</summary>
    [SettingKey("speech", "settingsMenuQuietGame", "Settings menu quiets the game", Testing = true, Order = 1236,
        Description = "While the mod's settings menu is open, the game's own volume drops to about a third, so the " +
        "menu is easier to hear, and comes back when it closes. The mod's sounds drop with it; your screen reader " +
        "doesn't. If the game ends while it is lower, the next start puts it back; after removing the mod, the " +
        "Windows volume mixer resets it. Needs `settingsMenu`.")]
    SettingsMenuQuietGame,

    /// <summary>Changing the mod's keys in the settings menu (#1166).</summary>
    [SettingKey("speech", "keyRebinding", "Change keys in F2", Testing = true, Order = 1239, Description =
        "In the mod's settings menu, under Controls and keys, a row for each mod key, saying where it works. Enter or " +
        "A, then the new key, changes it; Escape or B cancels; Delete or X puts it back to its default. A key another " +
        "action uses in the same place asks to swap them. Pad chords and Ctrl keys stay as they are. Needs " +
        "`settingsMenu`.")]
    KeyRebinding,

    /// <summary>The field paused while the settings menu is open in free roam (#955), an idea from Arcana.</summary>
    [SettingKey("field", "pauseInSettings", "Settings menu pauses the field", Testing = true, Order = 2490,
        Description = "While the mod's settings menu is open as you roam the field, the field stops: enemies stand " +
        "still and can't reach you, and it moves again when the menu closes. Not in battle or in the game's own " +
        "menus. Needs `settingsMenu`.")]
    FieldPauseInSettings,

    /// <summary>The mod's field sounds silent while the settings menu is open in the field (#1446).</summary>
    [SettingKey("field", "quietInSettings", "Settings menu quiets the field sounds", Order = 2491, Description =
        "While the mod's settings menu is open as you roam the field, the mod's own field sounds stop: enemy sight " +
        "zones, sonar, walls, route pings and the beacon. The field's automatic call-outs wait too. They come back when the " +
        "menu closes. The settings menu's own speech and the game's own sound aren't touched. Needs `settingsMenu`.")]
    FieldQuietInSettings,
}

/// <summary>When the settings menu asks the field's sounds to go quiet (#1446).</summary>
public static class SettingsMenuQuiet
{
    /// <summary>Whether the field's sounds are quiet now: <see cref="SettingsMenuFeature.FieldQuietInSettings"/> on and
    /// the menu open. Read each time, so closing the menu or turning the setting off brings the sounds back.</summary>
    public static bool Wanted(ModSettings settings, bool menuOpen)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return menuOpen && settings.IsOn(SettingsMenuFeature.FieldQuietInSettings);
    }
}
