using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>When a dialogue line says its speaker's name (#664, <see cref="DialogueSettings.SpeakerNames"/>).</summary>
public enum SpeakerNameLevel
{
    /// <summary>On a conversation's first line and when the speaker changes (#539, #873). The default (again, #1568; #1153 had made it unvoiced lines only).</summary>
    OnChange,

    /// <summary>On every line said in full; a voiced line read by name only says it on change, as there's no line to
    /// attach it to (#1090).</summary>
    Always,

    /// <summary>On none: the line alone. The history and the speaker key still have the name.</summary>
    Never,

    /// <summary>On an unvoiced line, as on change; on a voiced line, never: a player who knows the cast knows the voice
    /// (#1153). The repeat key still says it, from the history.</summary>
    UnvoicedOnly,
}

/// <summary>The dialogue project's choices (#664).</summary>
public static class DialogueSettings
{
    /// <summary>When a line says who speaks it; <c>speech.speakerNames</c>.</summary>
    public static SettingChoice SpeakerNames { get; } = new(
        "speech", "speakerNames", ["onChange", "always", "never", "unvoiced"],
        ["on change", "always", "never", "unvoiced lines only"], (int)SpeakerNameLevel.OnChange)
    {
        Spoken = "Speaker names",
        Description = "When a dialogue line says its speaker: on change (the default), on a conversation's " +
            "first line and when the speaker changes; unvoiced lines only, on an unvoiced line's first and when " +
            "the speaker changes, and never on a voiced line; always, on every line (a voiced line read by name " +
            "only still names on change); never, the line alone. The repeat key and the speaker key still say who.",
        Order = 1186,
    };
}
