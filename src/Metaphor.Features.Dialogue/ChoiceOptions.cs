using Metaphor.Core.Announcements;

namespace Metaphor.Features.Dialogue;

/// <summary>A choice's options as they are spoken, from its message as the game stores it.</summary>
internal static class ChoiceOptions
{
    /// <summary>What an option of only dots is said as (maintainer decision on #685, 2026-12-04).</summary>
    public const string Silence = "silence";

    /// <summary>One option per line that doesn't clean to nothing, in order. An option of only dots or ellipses (which a
    /// screen reader reads as nothing) becomes "silence". None for a missing message (null).</summary>
    public static IReadOnlyList<string> From(string? message, TextCleaner cleaner) =>
        (message ?? "").Split('\n').Select(cleaner.Clean).Where(line => line.Length > 0).Select(Spoken).ToList();

    /// <summary>The option as it is said: "silence" for one of only periods or ellipses (spaces ignored), else as is.
    /// </summary>
    public static string Spoken(string option) =>
        option.Trim().Length > 0 && option.All(c => c is '.' or '…' or ' ') ? Silence : option;
}
