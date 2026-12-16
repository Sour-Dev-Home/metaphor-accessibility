using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>One thing the screen and the speech disagree on (#1916): a value drawn on a focus that the mod never said
/// (<see cref="Unspoken"/>), text drawn with no focus open and never said (<see cref="NoFocus"/>), a cursor event with
/// no screen class (<see cref="NoClass"/>), or a number the mod said that no pane showed (<see cref="NotOnScreen"/>).</summary>
/// <param name="Milliseconds">When the focus was entered, or the text drawn, in the recording's time.</param>
/// <param name="Screen">The screen: a menu's class, or the view whose focus it was (<c>ArchetypeTreeView</c>).</param>
/// <param name="Focus">The focus on it: the cursor's index, or the view's focused value as recorded.</param>
/// <param name="Kind">One of the kinds above.</param>
/// <param name="Value">The number (without separators) or the drawn name.</param>
public sealed record ScreenDiffFinding(long Milliseconds, string Screen, string Focus, string Kind, string Value)
{
    /// <summary>Drawn on the focus and never said on it.</summary>
    public const string Unspoken = "unspoken";

    /// <summary>Said on the focus and drawn on no pane the recording knows.</summary>
    public const string NotOnScreen = "not on screen";

    /// <summary>Drawn while no focus was open (an area map, an objective box, a field's text) and never said near it.</summary>
    public const string NoFocus = "unspoken, no focus";

    /// <summary>A cursor event whose screen has no class the mod knows, so it is no focus: the value is its class's address.</summary>
    public const string NoClass = "cursor without a class";

    /// <summary>A pane that drew very many distinct texts (a dialogue box, a button prompt row), whose unspoken texts are
    /// counted, not listed: the focus field is how many, the value the pane's address. <c>--all</c> lists them.</summary>
    public const string BusyPane = "busy pane, unspoken texts";

    /// <summary>The screen of a finding that has no focus.</summary>
    public const string Outside = "(none)";
}

/// <summary>What the diff goes through and leaves out.</summary>
/// <param name="All">Every finding, not each distinct value once with its first time.</param>
/// <param name="NotOnScreen">Also check the numbers the mod said against the panes. Off by default: the game's own
/// digits (HP, MAG, level, damage) don't reach the recorded panes, so nearly every number the mod says is listed.</param>
public sealed record ScreenDiffOptions(bool All = false, bool NotOnScreen = false);

/// <summary>The diff's findings and how many focuses it went through.</summary>
/// <param name="Focuses">The focuses, as they were entered.</param>
/// <param name="Findings">What differs, in time order.</param>
/// <param name="Skipped">The cursor events that couldn't be read (damaged when written, #2013), left out.</param>
/// <param name="Repeats">The findings left out because the same value was listed already.</param>
/// <param name="NotOnScreenChecked">Whether the numbers said were checked against the panes.</param>
public sealed record ScreenDiffResult(
    int Focuses, IReadOnlyList<ScreenDiffFinding> Findings, int Skipped = 0, int Repeats = 0, bool NotOnScreenChecked = false);

/// <summary>The screen against the speech (#1916), from a dev-mode recording: per screen and focus, the numbers and
/// names drawn (<see cref="DrawnText"/>) that the mod never said, the text drawn while no focus was open, the cursor
/// events with no screen class, and, when asked, the numbers it said that no pane showed.
/// </summary>
/// <remarks>A focus starts at a menu cursor's event with a screen class (its index), or a view's <c>.Focused</c> read
/// (the Archetype Tree's node), and runs to the next one that differs, or until every pane drawn on it is gone. Its
/// drawn values are the panes whose text changed on it, from <see cref="LeadMs"/> before it starts, as a detail pane may
/// draw the frame before the focus is read; a pane that didn't change isn't checked again. Text drawn when no focus is
/// open is judged against what was said <see cref="SaidLeadMs"/> before it to <see cref="SaidTailMs"/> after. A pane's
/// text is taken in segments, its lines and the parts a comma and a space set apart. A segment of numbers alone counts
/// as said when each number was said on the focus; a segment with words too (a requirement, "Brawler rank 20", or a cost,
/// "6900 MAG") when each number was said in one clause with every word of it, ignoring case; a name when a line said on
/// the focus holds it, ignoring case. What was said counts from <see cref="SaidLeadMs"/> before the focus, as the mod
/// speaks as the screen opens. The mod's own list positions ("3 of 9", "page 2 of 4", a clause of their own) are left out
/// of what was said. Each distinct value is listed once, with its first time, unless <see cref="ScreenDiffOptions.All"/>.
/// A number said counts as on screen if a pane showed it on the focus or any pane the recording knows shows it as the
/// focus ends. A pane that stops being drawn is recorded as gone (<see cref="DrawnText.GoneMs"/>, up to a second late).
/// The lines hash each value, so they can go in an issue; with text they show it, for the maintainer's own machine
/// only.</remarks>
public static partial class ScreenDiff
{
    /// <summary>How long before a focus starts a pane's change counts as the new focus's, in milliseconds.</summary>
    public const long LeadMs = 100;

    /// <summary>How long before a focus or a drawn text a said line still counts as said on it, in milliseconds.</summary>
    public const long SaidLeadMs = 2000;

    /// <summary>How long after text drawn with no focus a said line still counts as said on it, in milliseconds.</summary>
    public const long SaidTailMs = 3000;

    /// <summary>The diff of <paramref name="entries"/>, a recording in order.</summary>
    public static ScreenDiffResult Of(IReadOnlyList<RecordEntry> entries, ScreenDiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return ScreenScan.Run(entries, options ?? new());
    }

    /// <summary>The lines to print for <paramref name="diff"/>, then its summary, each passed through
    /// <paramref name="scrubber"/>: each value hashed, or shown when <paramref name="text"/> is set. The summary starts
    /// with <paramref name="name"/>, so a replay's diff can be told from the recording's, and is only a count when
    /// <paramref name="brief"/>.</summary>
    public static IReadOnlyList<string> Lines(ScreenDiffResult diff, LogScrubber scrubber, bool text, string name = "screen-diff", bool brief = false)
    {
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(scrubber);
        var lines = diff.Findings.Select(finding => string.Create(
            CultureInfo.InvariantCulture,
            $"{finding.Milliseconds} ms {finding.Screen} focus {finding.Focus}: {finding.Kind} {(IsNumber(finding.Value) ? "number" : IsLabelled(finding.Value) ? "value" : "name")} {(text ? $"\"{finding.Value}\"" : "#" + Hash(finding.Value))}"));
        int Count(string kind) => diff.Findings.Count(finding => finding.Kind == kind);
        if (brief)
        {
            return [.. lines.Append(string.Create(CultureInfo.InvariantCulture, $"{name}: {diff.Findings.Count} values")).Select(line => scrubber.Scrub(line))];
        }
        var parts = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"{diff.Focuses} focuses"),
            string.Create(CultureInfo.InvariantCulture, $"{Count(ScreenDiffFinding.Unspoken)} unspoken"),
            string.Create(CultureInfo.InvariantCulture, $"{Count(ScreenDiffFinding.NoFocus)} unspoken with no focus"),
            string.Create(CultureInfo.InvariantCulture, $"{Count(ScreenDiffFinding.NoClass)} cursors without a class"),
            string.Create(CultureInfo.InvariantCulture, $"{Count(ScreenDiffFinding.BusyPane)} busy panes"),
            diff.NotOnScreenChecked
                ? string.Create(CultureInfo.InvariantCulture, $"{Count(ScreenDiffFinding.NotOnScreen)} not on screen")
                : "not on screen unchecked (--numbers: the game's own digits aren't recorded)",
        };
        if (diff.Repeats > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{diff.Repeats} repeats left out (--all)"));
        }
        if (diff.Skipped > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{diff.Skipped} unreadable cursor events skipped"));
        }
        var summary = $"{name}: {string.Join(", ", parts)}";
        return [.. lines.Append(summary).Select(line => scrubber.Scrub(line))];
    }

    /// <summary>The short hash a value is printed as: the first 8 hex digits of its UTF-8 SHA-256.</summary>
    public static string Hash(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..8];
    }

    /// <summary>The diff of <paramref name="entries"/> against what <paramref name="replay"/>, a replay of them, said
    /// instead of what they record was said: each replayed line is taken as said at the entry it was said on, and the
    /// entries past where the replay stopped are left out. So a fix can be checked offline against an old recording.
    /// </summary>
    public static ScreenDiffResult Of(IReadOnlyList<RecordEntry> entries, ReplayResult replay, ScreenDiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(replay);
        var saidAfter = replay.SaidAfter ?? [];
        var merged = new List<RecordEntry>();
        var line = 0;
        for (var i = 0; i < entries.Count && i <= replay.StoppedAt; i++)
        {
            if (entries[i].Kind != RecordKind.Spoken)
            {
                merged.Add(entries[i]);
            }
            for (; line < replay.Said.Count && line < saidAfter.Count && saidAfter[line] == i; line++)
            {
                merged.Add(new(entries[i].Milliseconds, RecordKind.Spoken, "replay", null, RecordJson.Of(replay.Said[line])));
            }
        }
        return Of(merged, options);
    }

    /// <summary>What a replay changed against the recording's own diff: the findings the recording had that the replay
    /// doesn't (<c>Fixed</c>) and those only the replay has (<c>New</c>), each compared by its value.</summary>
    public static (ScreenDiffResult Fixed, ScreenDiffResult New) Changes(ScreenDiffResult recorded, ScreenDiffResult replayed)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(replayed);
        static HashSet<(string, string)> Keys(ScreenDiffResult diff) => [.. diff.Findings.Select(finding => (finding.Kind, finding.Value))];
        var was = Keys(recorded);
        var now = Keys(replayed);
        return (
            replayed with { Findings = [.. recorded.Findings.Where(finding => !now.Contains((finding.Kind, finding.Value)))] },
            replayed with { Findings = [.. replayed.Findings.Where(finding => !was.Contains((finding.Kind, finding.Value)))] });
    }

    private static bool IsLabelled(string value) => value.Any(char.IsAsciiDigit) && value.Any(char.IsLetter);
}
