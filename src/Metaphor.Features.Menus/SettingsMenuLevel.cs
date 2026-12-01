using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The settings menu's "Show advanced settings" row (#1174): off, the menu lists only the rows a player
/// usually changes; on, every row the review marked advanced too (<see cref="SettingsLayout"/>).</summary>
public static class SettingsMenuLevel
{
    /// <summary>The setting, a choice of off or on so its row reads as a toggle; an older file's <c>true</c> and
    /// <c>false</c> work too.</summary>
    public static SettingChoice Advanced { get; } = new(
        "speech", "settingsMenuAdvanced", ["off", "on"], ["off", "on"], 0)
    {
        Spoken = "Show advanced settings",
        Description = "Whether the settings menu lists its advanced rows too, such as each menu's questions and help " +
            "lines, the sonar's timing and each sound's own volume: off or on, or true or false. Off by default.",
        Order = 1237,
        TrueIs = 1,
        FalseIs = 0,
    };

    /// <summary>Whether <paramref name="settings"/> show the advanced rows.</summary>
    public static bool Shown(ModSettings settings) => Advanced.From(settings) == 1;
}
