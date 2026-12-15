namespace Metaphor.ChoiceCatalogue;

/// <summary>One choice message (#1946): its file under the language folder, its id (the label after <c>@</c>) and how
/// many options it offers.</summary>
public sealed record ChoiceMessage(string File, string Id, int Options);

/// <summary>Finds the choice messages in decompiled message text. A message starts at a line <c>@label [kind n]</c>;
/// a choice is declared <c>SEL</c>, and its body between <c>{</c> and <c>}</c> holds one option a line, then a line
/// <c>&lt;WAIT&gt;</c>. On game build 548ddc95… all 2,387 English choices end so, and the yes/no choice's two lines
/// are its two options (docs/raw-sources/yes-no-dialog-labels-2026-11-20.md,
/// docs/findings/choice-catalogue.md).</summary>
public static class ChoiceMessages
{
    private const string Wait = "<WAIT>";

    /// <summary>The choice messages in <paramref name="text"/> (the file at <paramref name="file"/>), in file order.
    /// </summary>
    public static IEnumerable<ChoiceMessage> Scan(string file, string text)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(text);
        string? id = null;
        var inBody = false;
        var lines = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            // Inside a choice's body a line is an option, even one that starts with '@' (two English choices on build
            // 548ddc95 have such an option).
            if (line.StartsWith('@') && !inBody)
            {
                var parts = line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                id = parts is [var label, "SEL", ..] ? label : null;
                inBody = false;
                lines.Clear();
                continue;
            }
            if (id is null)
            {
                continue;
            }
            if (!inBody)
            {
                inBody = line == "{";
                continue;
            }
            if (line == "}")
            {
                if (lines.Count > 0 && lines[^1] == Wait)
                {
                    lines.RemoveAt(lines.Count - 1);
                }
                yield return new ChoiceMessage(file, id, lines.Count);
                id = null;
                inBody = false;
                continue;
            }
            lines.Add(line);
        }
    }
}
