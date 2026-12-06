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

    /// <summary>The voice hold (#1091), tested: see <see cref="Announcements.VoiceHold"/>.</summary>
    [SettingKey("speech", "voiceHold", "Hold notices for voices", Testing = true, Order = 1006, Description =
        "While a voiced dialogue line plays, the mod's own notices (the area, date, mission, \"Autosaving\", tips and " +
        "settings notices) wait until the voice ends, at most 6 seconds. Danger alerts, dialogue and your own moves " +
        "and keys are never held. The area, date, mission and \"Autosaving\" also wait until a scene or event is " +
        "over and you can walk again, at most 30 seconds after its last line.")]
    VoiceHold,
}
