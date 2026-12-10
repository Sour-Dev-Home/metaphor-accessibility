using System.Text.RegularExpressions;

namespace Metaphor.PromptCatalogue;

/// <summary>One message that carries a button placeholder (#1918): its file under the language folder, its id (the
/// label after <c>@</c>), its placeholders in text order as <c>KIND argument</c>, and whether the PC tutorial table
/// lists it, or the same id with <c>_PC</c>, as a page.</summary>
public sealed record KeyPrompt(
    string File, string Id, IReadOnlyList<string> Placeholders, bool InPcTutorials, bool PcVariantInPcTutorials);

/// <summary>Finds the messages with button placeholders in decompiled message text: a message starts at a line
/// <c>@label [kind n]</c> and holds tags written <c>&lt;NAME arguments&gt;</c>. Of the 33 tag names in the English files
/// on game build 548ddc95… (Steam build 18330018), which the command's summary lists, only <c>PAD_ICON</c> draws a
/// button or key (docs/findings/pad-icon-glyph-tables-static.md, and <c>GameTerms</c>, which says the rest as terms or
/// icons).</summary>
public static partial class KeyPromptScanner
{
    /// <summary>The tags that draw a button, or a key after keyboard input.</summary>
    public static IReadOnlyList<string> ButtonKinds { get; } = ["PAD_ICON"];

    [GeneratedRegex(@"<(?<name>[A-Z_]+)(?:\s+(?<args>[^>]*?))?\s*>")]
    private static partial Regex Tag();

    /// <summary>The messages in <paramref name="text"/> (the file at <paramref name="file"/>) that carry a button
    /// placeholder, in file order. <paramref name="tutorialPage"/> says whether a label is a page of the PC tutorial
    /// table.</summary>
    public static IEnumerable<KeyPrompt> Scan(string file, string text, Func<string, bool> tutorialPage)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(tutorialPage);
        string? id = null;
        var placeholders = new List<string>();
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith('@') && line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var label, ..])
            {
                if (Prompt(file, id, placeholders, tutorialPage) is { } prompt)
                {
                    yield return prompt;
                }
                id = label.TrimEnd('\r');
                placeholders = [];
                continue;
            }
            if (id is null)
            {
                continue;
            }
            foreach (Match tag in Tag().Matches(line))
            {
                if (ButtonKinds.Contains(tag.Groups["name"].Value))
                {
                    placeholders.Add($"{tag.Groups["name"].Value} {tag.Groups["args"].Value.Trim()}".TrimEnd());
                }
            }
        }
        if (Prompt(file, id, placeholders, tutorialPage) is { } last)
        {
            yield return last;
        }
    }

    /// <summary>Every tag name in <paramref name="text"/>, button or not, for the summary.</summary>
    public static IEnumerable<string> TagNames(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Tag().Matches(text).Select(tag => tag.Groups["name"].Value);
    }

    private static KeyPrompt? Prompt(string file, string? id, List<string> placeholders, Func<string, bool> tutorialPage) =>
        id is null || placeholders.Count == 0
            ? null
            : new KeyPrompt(file, id, placeholders, tutorialPage(id), tutorialPage(id + "_PC"));
}
