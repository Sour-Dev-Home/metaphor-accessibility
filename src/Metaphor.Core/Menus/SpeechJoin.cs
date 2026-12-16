namespace Metaphor.Core.Menus;

/// <summary>Joins the parts of one spoken line (#2019). Parts are separated by ", ", except after a part that already
/// ends a sentence (".", "!", "?" or "…"), which gets a space alone, so the voice never hears two marks in a row
/// ("Yes., 1 of 2"). A name that ends in a full stop is such a part too.</summary>
public static class SpeechJoin
{
    /// <summary>The separator that follows <paramref name="part"/>: a space after a sentence's end, else ", ".</summary>
    public static string After(string part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Length > 0 && part[^1] is '.' or '!' or '?' or '…' ? " " : ", ";
    }

    /// <summary>The non-empty <paramref name="parts"/>, in order, each after the first joined by <see cref="After"/>.
    /// </summary>
    public static string Parts(IEnumerable<string?> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var said = new System.Text.StringBuilder();
        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part))
            {
                continue;
            }
            if (said.Length > 0)
            {
                said.Append(After(said.ToString()));
            }
            said.Append(part);
        }
        return said.ToString();
    }
}
