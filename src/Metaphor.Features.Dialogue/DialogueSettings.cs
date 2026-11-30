using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>When a dialogue line says its speaker's name (#664, <see cref="DialogueSettings.SpeakerNames"/>).</summary>
public enum SpeakerNameLevel
{
    /// <summary>On a conversation's first line and when the speaker changes (#539, #873). Today's.</summary>
    OnChange,

    /// <summary>On every line said in full; a voiced line read by name only says it on change, as there's no line to
    /// attach it to (#1090).</summary>
    Always,

    /// <summary>On none: the line alone. The history and the speaker key still have the name.</summary>
    Never,
}

/// <summary>The dialogue project's choices (#664).</summary>
public static class DialogueSettings
{
    /// <summary>When a line says who speaks it; <c>speech.speakerNames</c>.</summary>
    public static SettingChoice SpeakerNames { get; } = new(
        "speech", "speakerNames", ["onChange", "always", "never"], ["on change", "always", "never"],
        (int)SpeakerNameLevel.OnChange)
    {
        Spoken = "Speaker names",
        Description = "When a dialogue line says its speaker: on change, on a conversation's first line and when the " +
            "speaker changes; always, on every line (a voiced line read by name only still names on change); never, the line alone (the speaker key still says who).",
        Order = 1186,
        SubGroup = "Dialogue",
    };
}
