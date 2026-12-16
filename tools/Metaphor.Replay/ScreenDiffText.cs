using System.Text.RegularExpressions;

namespace Metaphor.Replay;

public static partial class ScreenDiff
{
    internal static string WithoutPositions(string line) => PositionPattern().Replace(line, "");

    // The values among <texts> drawn that none of the <said> lines covers, each once.
    internal static IEnumerable<string> Unspoken(IEnumerable<string> texts, IReadOnlyList<string> said)
    {
        // The mod's own list positions ("3 of 9") are its words, not the screen's.
        var lines = said.Select(WithoutPositions).ToList();
        var clauses = lines.SelectMany(Clauses).ToList();
        var spokenNumbers = lines.SelectMany(Numbers).ToHashSet(StringComparer.Ordinal);
        var spoken = lines.Select(Collapse).ToList();
        var flagged = new HashSet<string>(StringComparer.Ordinal);
        foreach (var text in texts)
        {
            var segments = Segments(text).ToList();
            var found = segments.SelectMany(segment => UnspokenIn(segment, spoken, clauses, spokenNumbers)).Where(flagged.Add).ToList();
            // A text none of whose parts was said is one finding, not a line per comma.
            if (found.Count > 1 && found.Count == segments.Count && !found.Any(value => Numbers(value).Any()))
            {
                yield return Collapse(text);
                continue;
            }
            foreach (var value in found)
            {
                yield return value;
            }
        }
    }

    private static IEnumerable<string> UnspokenIn(
        string segment, List<string> spoken, List<(HashSet<string> Numbers, HashSet<string> Words)> clauses, HashSet<string> spokenNumbers)
    {
        var numbers = Numbers(segment).ToList();
        var words = Words(segment).ToList();
        return numbers.Count == 0
            ? IsName(segment) && !spoken.Any(line => line.Contains(segment, StringComparison.OrdinalIgnoreCase))
                ? [segment]
                : []
            : words.Count == 0
                ? numbers.Where(number => !spokenNumbers.Contains(number))
                // A labelled value ("Brawler rank 20", "6900 MAG"): each number said in one clause with every word.
                : numbers.All(number => clauses.Any(clause => clause.Numbers.Contains(number) && words.All(clause.Words.Contains)))
                    ? []
                    : [segment];
    }

    // A pane's text in parts: its lines, and the parts of a line a comma and a space or a semicolon set apart.
    private static IEnumerable<string> Segments(string text) =>
        SegmentPattern().Split(text).Select(Collapse).Where(segment => segment.Length > 0);

    // A spoken line in clauses, each with its numbers and its words in lower case.
    private static IEnumerable<(HashSet<string> Numbers, HashSet<string> Words)> Clauses(string line) =>
        ClausePattern().Split(line).Select(clause => (
            Numbers(clause).ToHashSet(StringComparer.Ordinal), Words(clause).ToHashSet(StringComparer.Ordinal)));

    // The words of a text that label its values: runs of two or more letters, in lower case.
    private static IEnumerable<string> Words(string text) =>
        WordPattern().Matches(text).Select(match => match.Value.ToLowerInvariant());

    internal static IEnumerable<string> Numbers(string text) =>
        NumberPattern().Matches(text).Select(match => match.Value.Replace(",", "", StringComparison.Ordinal));

    private static bool IsNumber(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    private static bool IsName(string text) => Collapse(text).Length >= 2 && text.Any(char.IsLetter);

    internal static string Collapse(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // A number as the game and the mod write it: digits, with thousands separated by commas or not.
    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?!\d)|\d+")]
    private static partial Regex NumberPattern();

    // A list position as the mod says it ("3 of 9", "page 2 of 4"): a clause of its own, not a value ("1140 of 1440 HP").
    [GeneratedRegex(@"(?<=^\s*|[,;:.!?]\s*|\b(?:page|bookmark)\s+)\d+ of \d+(?=\s*(?:[,;:.!?]|$))", RegexOptions.IgnoreCase)]
    private static partial Regex PositionPattern();

    [GeneratedRegex(@"\r?\n|,\s|;")]
    private static partial Regex SegmentPattern();

    [GeneratedRegex(@"[,;:.!?](?=\s|$)|\n")]
    private static partial Regex ClausePattern();

    [GeneratedRegex(@"\p{L}{2,}")]
    private static partial Regex WordPattern();
}
