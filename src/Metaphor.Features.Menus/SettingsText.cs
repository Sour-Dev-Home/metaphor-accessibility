using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>Looks up a settings label's text in the game's message file and cleans it; shared by the Settings speech
/// (<see cref="SettingsFocus"/>, <see cref="SettingsRowSpeech"/>, <see cref="KeyConfigSpeech"/>).</summary>
internal sealed class SettingsText(IMessageLookup messages, TextCleaner cleaner)
{
    /// <summary>The message's text, cleaned, or null when the label is null or its message is missing or empty.</summary>
    public string? Of(string? label) =>
        label is not null && messages.Find(label) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;

    /// <summary>"<paramref name="name"/>, <paramref name="position"/>", or the position alone without a name.</summary>
    public static string Join(string? name, string position) => name is null ? position : $"{name}, {position}";
}
