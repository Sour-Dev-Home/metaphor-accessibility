using System.Globalization;

namespace Metaphor.Core;

/// <summary>Formatting game text for the logs. Public only because the hook layer's request listeners log text
/// too.</summary>
public static class LogText
{
    /// <summary>The most characters of a spoken line's text a log keeps (#1462), before the mark of a cut.</summary>
    public const int MaxLength = 80;

    /// <summary>What ends a line cut to fit.</summary>
    public const string CutMark = "…";

    /// <summary>Text from the game kept on one log line: control characters, quotes and backslashes become
    /// <c>\xNN</c>.</summary>
    public static string Escaped(string text) => string.Concat((text ?? "").Select(c =>
        c < ' ' || c is '"' or '\\' ? string.Create(CultureInfo.InvariantCulture, $"\\x{(int)c:x2}") : c.ToString()));

    /// <summary>A spoken line's text as a log a player may share holds it (#1462): on one line, cut to
    /// <see cref="MaxLength"/> at the last space that fits, with <see cref="CutMark"/> after a cut. A word is whole or
    /// gone, never half there, as a typed name cut in half would slip past <see cref="Logging.LogScrubber"/>, which
    /// replaces whole words only; a first word longer than the cap is dropped whole.</summary>
    public static string Cap(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var line = text.ReplaceLineEndings(" ").Trim();
        if (line.Length <= MaxLength)
        {
            return line;
        }
        var space = line.LastIndexOf(' ', MaxLength);
        return (space <= 0 ? "" : line[..space].TrimEnd()) + CutMark;
    }
}
