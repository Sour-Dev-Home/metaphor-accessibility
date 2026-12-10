using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>One thing the screen and the speech disagree on (#1916): a value drawn on a focus that the mod never said
/// (<see cref="Unspoken"/>), or a number the mod said that no pane showed (<see cref="NotOnScreen"/>).</summary>
/// <param name="Milliseconds">When the focus was entered, in the recording's time.</param>
/// <param name="Screen">The screen: a menu's class, or the view whose focus it was (<c>ArchetypeTreeView</c>).</param>
/// <param name="Focus">The focus on it: the cursor's index, or the view's focused value as recorded.</param>
/// <param name="Kind"><see cref="Unspoken"/> or <see cref="NotOnScreen"/>.</param>
/// <param name="Value">The number (without separators) or the drawn name.</param>
public sealed record ScreenDiffFinding(long Milliseconds, string Screen, string Focus, string Kind, string Value)
{
    /// <summary>Drawn on the focus and never said on it.</summary>
    public const string Unspoken = "unspoken";

    /// <summary>Said on the focus and drawn on no pane the recording knows.</summary>
    public const string NotOnScreen = "not on screen";
}

/// <summary>The diff's findings and how many focuses it went through.</summary>
public sealed record ScreenDiffResult(int Focuses, IReadOnlyList<ScreenDiffFinding> Findings);

/// <summary>The screen against the speech (#1916), from a dev-mode recording: per screen and focus, the numbers and
/// names drawn (<see cref="DrawnText"/>) that the mod never said, and the numbers it said that no pane showed.
/// </summary>
/// <remarks>A focus starts at a menu cursor's event with a screen class (its index), or a view's <c>.Focused</c> read
/// (the Archetype Tree's node), and runs to the next one that differs. Its drawn values are the panes whose text changed
/// on it, from <see cref="LeadMs"/> before it starts, as a detail pane may draw the frame before the focus is read; a
/// pane that didn't change isn't checked again. A number said counts as on screen if a pane showed it on the focus or
/// any pane the recording knows shows it as the focus ends, so a stale pane can hide a number but never make a false
/// one. A name counts as said when a line
/// said on the focus holds it, ignoring case. The lines hash each value, so they can go in an issue; with text they
/// show it, for the maintainer's own machine only.</remarks>
public static partial class ScreenDiff
{
    /// <summary>How long before a focus starts a pane's change counts as the new focus's, in milliseconds.</summary>
    public const long LeadMs = 100;

    private const string FocusedSuffix = ".Focused";

    /// <summary>The diff of <paramref name="entries"/>, a recording in order.</summary>
    public static ScreenDiffResult Of(IReadOnlyList<RecordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var findings = new List<ScreenDiffFinding>();
        var onScreen = new Dictionary<string, string?>(StringComparer.Ordinal);
        var focuses = 0;
        Focus? current = null;
        var drawn = new List<(long Ms, string Pane, string? Text)>();
        var said = new List<string>();
        foreach (var entry in entries)
        {
            if (FocusOf(entry) is { } next)
            {
                if (current is { } open && open.Screen == next.Screen && open.At == next.At)
                {
                    continue;
                }
                var lead = entry.Milliseconds - LeadMs;
                var carried = drawn.Where(draw => draw.Ms >= lead).ToList();
                if (current is { } closing)
                {
                    Close(closing, [.. drawn.Where(draw => draw.Ms < lead)], said, onScreen, findings);
                }
                current = next with { Milliseconds = entry.Milliseconds };
                focuses++;
                drawn = carried;
                said = [];
            }
            else if (entry is { Kind: RecordKind.Read, Name: DrawnText.Read, Args: { } pane })
            {
                var text = entry.Value is null ? null : RecordJson.Read<string?>(entry.Value);
                onScreen[pane] = text;
                drawn.Add((entry.Milliseconds, pane, text));
            }
            else if (entry is { Kind: RecordKind.Spoken, Value: { } line } && RecordJson.Read<string>(line) is { } text)
            {
                said.Add(text);
            }
        }
        if (current is { } last)
        {
            Close(last, drawn, said, onScreen, findings);
        }
        return new(focuses, findings);
    }

    /// <summary>The lines to print for <paramref name="diff"/>, then its summary, each passed through
    /// <paramref name="scrubber"/>: each value hashed, or shown when <paramref name="text"/> is set.</summary>
    public static IReadOnlyList<string> Lines(ScreenDiffResult diff, LogScrubber scrubber, bool text)
    {
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(scrubber);
        var lines = diff.Findings.Select(finding => string.Create(
            CultureInfo.InvariantCulture,
            $"{finding.Milliseconds} ms {finding.Screen} focus {finding.Focus}: {finding.Kind} {(IsNumber(finding.Value) ? "number" : "name")} {(text ? $"\"{finding.Value}\"" : "#" + Hash(finding.Value))}"));
        var unspoken = diff.Findings.Count(finding => finding.Kind == ScreenDiffFinding.Unspoken);
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"screen-diff: {diff.Focuses} focuses, {unspoken} unspoken, {diff.Findings.Count - unspoken} not on screen");
        return [.. lines.Append(summary).Select(line => scrubber.Scrub(line))];
    }

    /// <summary>The short hash a value is printed as: the first 8 hex digits of its UTF-8 SHA-256.</summary>
    public static string Hash(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..8];
    }

    private static void Close(
        Focus focus, List<(long Ms, string Pane, string? Text)> drawn, List<string> said,
        Dictionary<string, string?> onScreen, List<ScreenDiffFinding> findings)
    {
        var spokenNumbers = said.SelectMany(Numbers).ToHashSet(StringComparer.Ordinal);
        var spoken = said.Select(Collapse).ToList();
        var flagged = new HashSet<string>(StringComparer.Ordinal);
        foreach (var text in drawn.Select(draw => draw.Text).OfType<string>())
        {
            var unspoken = Numbers(text).Any()
                ? Numbers(text).Where(number => !spokenNumbers.Contains(number))
                : IsName(text) && !spoken.Any(line => line.Contains(Collapse(text), StringComparison.OrdinalIgnoreCase))
                    ? [Collapse(text)]
                    : [];
            foreach (var value in unspoken.Where(flagged.Add))
            {
                findings.Add(new(focus.Milliseconds, focus.Screen, focus.At, ScreenDiffFinding.Unspoken, value));
            }
        }
        // What the panes show now, and what they showed on this focus, which a pane may have changed since.
        var shownNumbers = onScreen.Values.Concat(drawn.Select(draw => draw.Text)).OfType<string>().SelectMany(Numbers)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var number in said.SelectMany(Numbers).Distinct(StringComparer.Ordinal).Where(n => !shownNumbers.Contains(n)))
        {
            findings.Add(new(focus.Milliseconds, focus.Screen, focus.At, ScreenDiffFinding.NotOnScreen, number));
        }
    }

    // A focus: a menu's cursor event with a screen class (not a move press), or a view's focused read.
    private static Focus? FocusOf(RecordEntry entry)
    {
        if (entry is { Kind: RecordKind.Read, Value: { } focused } && entry.Name.EndsWith(FocusedSuffix, StringComparison.Ordinal))
        {
            return new(0, entry.Name[..^FocusedSuffix.Length], IsNumber(focused) || focused == "null" ? focused : Hash(focused));
        }
        if (entry is { Kind: RecordKind.Event, Name: RecordedEvents.Cursor, Value: { } json } &&
            RecordJson.Read<CursorInput>(json) is { ScreenClass: { } screen, IsMove: false } input)
        {
            return new(0, screen, input.Index.ToString(CultureInfo.InvariantCulture));
        }
        return null;
    }

    private static IEnumerable<string> Numbers(string text) =>
        NumberPattern().Matches(text).Select(match => match.Value.Replace(",", "", StringComparison.Ordinal));

    private static bool IsNumber(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    private static bool IsName(string text) => Collapse(text).Length >= 2 && text.Any(char.IsLetter);

    private static string Collapse(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // A number as the game and the mod write it: digits, with thousands separated by commas or not.
    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?!\d)|\d+")]
    private static partial Regex NumberPattern();

    private readonly record struct Focus(long Milliseconds, string Screen, string At);
}
