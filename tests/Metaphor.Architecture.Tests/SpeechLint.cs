using System.Text.RegularExpressions;

namespace Metaphor.Architecture.Tests;

/// <summary>One thing a speech rule found. <see cref="Key"/> has no line number, so a baseline entry survives edits
/// above it.</summary>
internal sealed record SpeechFinding(string Rule, string File, int Line, string Text, string Detail)
{
    public string Key => $"{Rule}|{File}|{Text.Trim()}";

    public string Where => $"{File}:{Line}";
}

/// <summary>Static checks over every phrase template in the mod's source (#1947), built on <see cref="ModStrings"/>:
/// the phrases are assembled from interpolated strings all over <c>src/</c>, so the syntax is the one place that sees
/// them all without the game or a test run. A heuristic: it reads templates, not the numbers filled in. Words lost to
/// cuts and timing are tools/Metaphor.SpeechTimingReport's (#1462); this doesn't repeat them. How to fix or accept a
/// finding: docs/contributors/how-to/fix-a-speech-lint-finding.md.</summary>
internal static class SpeechLint
{
    public const string KeyFactLate = "key-fact-late";
    public const string InconsistentWording = "inconsistent-wording";
    public const string TooLongForFrequency = "too-long-for-frequency";
    public const string RedundantRepeat = "redundant-repeat";

    /// <summary>Label words allowed before a template's first value.</summary>
    public const int LabelWordsBeforeValue = 6;

    /// <summary>Words allowed in a line that fires on every cursor move, step or turn.</summary>
    public const int WordsInFrequentLine = 10;

    private static readonly Regex Hole = new(@"\{[^{}]*\}");

    // HP said against a maximum by hand: the {hp} of {max} that HpWording (#1287) owns.
    private static readonly Regex HandRolledHp = new(
        @"\{[^{}]*(hp|health)[^{}]*\}\s*(of|out of|/)\s*\{|(?-i:\bHP\b)[^.]*\{[^{}]+\}\s*(of|out of|/)\s*\{"
        + @"|\{[^{}]+\}\s*(of|out of|/)\s*\{[^{}]*max[^{}]*\}\s*(?-i:HP\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Methods named for what triggers them: a handler for something that happens again and again while a player plays
    // (a cursor move, a step, a turn, a tick, a focus change). A property, a field or an attribute never is one.
    private static readonly Regex FrequentHandler = new(
        @"^(On)?(Focus|Cursor|Step|Tick|Turn|Hover|Move|Target|Nav)[A-Za-z]*$|(Focused|Changed|Moved|Stepped|Ticked)$",
        RegexOptions.CultureInvariant);

    // A line that opens with a name followed by a full stop or a comma: "Royal Virtues. ...". A colon makes it a label
    // ("Route ping: around a corner").
    private static readonly Regex LeadingPhrase = new(@"^\s*([^.,:;{}]+?)\s*[.,]");

    // A screen name is a short noun phrase: not a key list ("Enter or A"), a condition ("In battle") or a sentence.
    private const int MostWordsInAScreenName = 4;
    private static readonly Regex NotAScreenName = new(
        @"^(in|on|at|to|for|press|hold|the|a|an|when|if|your|you)\b|\bor\b", RegexOptions.IgnoreCase);

    // A quantity worded two ways in the mod: the sign or an abbreviation where the rest say the word.
    private static readonly Regex QuantityByHand = new(
        @"\{[^{}]+\}\s?%|\b(Lv|Lvl)\.?\s*\{", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Findings across <paramref name="strings"/>, in file then line order.</summary>
    public static IReadOnlyList<SpeechFinding> Check(IEnumerable<ModString> strings)
    {
        var phrases = strings.Where(s => s.Kind == StringKind.Sentence).ToList();
        var found = new List<SpeechFinding>();
        foreach (var phrase in phrases)
        {
            found.AddRange(CheckOne(phrase));
        }
        found.AddRange(RepeatedOpenings(phrases));
        return [.. found.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line)
            .ThenBy(f => f.Rule, StringComparer.Ordinal)];
    }

    private static IEnumerable<SpeechFinding> CheckOne(ModString phrase)
    {
        var first = Hole.Match(phrase.Text);
        if (first.Success)
        {
            var before = Words(phrase.Text[..first.Index]);
            if (before > LabelWordsBeforeValue)
            {
                yield return Finding(KeyFactLate, phrase,
                    $"{before} label words before the first value (limit {LabelWordsBeforeValue})");
            }
        }
        if (!phrase.File.EndsWith("HpWording.cs", StringComparison.Ordinal) && HandRolledHp.IsMatch(phrase.Text))
        {
            yield return Finding(InconsistentWording, phrase,
                "HP against its maximum said by hand; use HpWording.Of (full HP is \"550 max\", #1287)");
        }
        if (QuantityByHand.IsMatch(phrase.Text))
        {
            yield return Finding(InconsistentWording, phrase,
                "a quantity written with a sign or an abbreviation; the mod says \"percent\" and \"level\" in full");
        }
        var spoken = Words(Hole.Replace(phrase.Text, " x "));
        if (FrequentHandler.IsMatch(phrase.Member) && spoken > WordsInFrequentLine)
        {
            yield return Finding(TooLongForFrequency, phrase,
                $"{spoken} words in {phrase.Member}, which speaks on every move (limit {WordsInFrequentLine})");
        }
    }

    // A screen name opening several lines in one file is probably said again on every row, after the open line said it.
    private static IEnumerable<SpeechFinding> RepeatedOpenings(IEnumerable<ModString> phrases)
    {
        foreach (var file in phrases.GroupBy(p => p.File))
        {
            var byOpening = file
                .Select(p => (Phrase: p, Match: LeadingPhrase.Match(p.Text)))
                .Where(x => x.Match.Success && IsScreenName(x.Match.Groups[1].Value))
                .GroupBy(x => x.Match.Groups[1].Value, StringComparer.Ordinal);
            foreach (var group in byOpening.Where(g => g.Select(x => x.Phrase.Text).Distinct().Count() > 1))
            {
                foreach (var (phrase, match) in group.OrderBy(x => x.Phrase.Line).Skip(1))
                {
                    yield return new SpeechFinding(RedundantRepeat, phrase.File, phrase.Line, phrase.Text,
                        $"opens with \"{match.Groups[1].Value}\" as another line in the file does; say a screen name once, on open");
                }
            }
        }
    }

    private static bool IsScreenName(string opening) =>
        char.IsUpper(opening[0]) && Words(opening) is >= 2 and <= MostWordsInAScreenName
        && !NotAScreenName.IsMatch(opening);

    private static SpeechFinding Finding(string rule, ModString phrase, string detail) =>
        new(rule, phrase.File, phrase.Line, phrase.Text, detail);

    private static int Words(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Count(token => token.Any(char.IsLetterOrDigit));

    /// <summary>The baseline file's text: one <see cref="SpeechFinding.Key"/> per line, sorted, so a diff shows
    /// exactly what changed.</summary>
    public static string BaselineText(IEnumerable<SpeechFinding> findings, IReadOnlyDictionary<string, string> reasons) =>
        string.Concat(findings.Select(f => f.Key).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(key => $"# {(reasons.TryGetValue(key, out var why) ? why : ReasonNeeded)}\n{key}\n"));

    /// <summary>What an update writes above a baseline line that has no reason yet; the check refuses it.</summary>
    public const string ReasonNeeded = "reason needed";

    /// <summary>The baseline's entries: each key with the <c>#</c> comment line directly above it (empty when none).</summary>
    public static IReadOnlyList<(string Key, string Reason)> ParseBaseline(string text)
    {
        var entries = new List<(string Key, string Reason)>();
        var reason = "";
        foreach (var line in text.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                reason = line[2..].Trim();
            }
            else if (line.Length > 0)
            {
                entries.Add((line, reason));
                reason = "";
            }
            else
            {
                reason = "";
            }
        }
        return entries;
    }
}
