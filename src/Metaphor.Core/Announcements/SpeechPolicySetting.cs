using Metaphor.Core.Settings;

namespace Metaphor.Core.Announcements;

/// <summary>Core's speech settings that no one feature owns; the menus project lists them, as it does Core's sliders.
/// </summary>
public enum SpeechPolicySetting
{
    /// <summary>The speech policy (#1326), tested: see <see cref="SpeechPolicy"/>.</summary>
    [SettingKey("speech", "policy", "Speech policy", Testing = true, Order = 1005, Description = "Your own moves and " +
        "keys cut what is being said; notices, callouts, help, battle events and pop-ups wait their turn, and are " +
        "dropped after 5 seconds of waiting; a battle target move cuts the target said before it; enemy alerts and ambushes cut anything but dialogue. A line said twice " +
        "within 2 seconds is said once, except keys and dialogue.")]
    Policy,
}
