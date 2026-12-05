using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Metaphor.Core.Announcements;

/// <summary>Cleans a scene description's text (#1563, ADR 0027): the dialogue's <see cref="TextCleaner"/>, with one
/// rule of its own for <c>&lt;HERO_NAME&gt;</c>, the only tag the descriptions carry. In dialogue the game shows the name
/// itself, so the shared rules may drop the tag; a description has no screen behind it, so the tag is never dropped: it
/// says the typed hero name, or "the protagonist" when none is typed or the read fails, capitalised at the start of the
/// text or after <c>.</c>, <c>!</c> or <c>?</c>. The shared rules are left as they are.</summary>
public sealed class DescriptionText
{
    /// <summary>The tag as the descriptions carry it.</summary>
    public const string HeroTag = "<HERO_NAME>";

    /// <summary>What the tag says when no name can be read.</summary>
    public const string StandIn = "the protagonist";

    // Marks the tag's place through the cleaner, which keeps a private-use character as it is, so the place is known
    // in the cleaned, single-spaced text and the name is never read as a tag.
    private const char Mark = '';

    private readonly TextCleaner cleaner;
    private readonly Func<string?> heroName;

    /// <param name="cleaner">The dialogue's cleaner, for every other tag and the spacing.</param>
    /// <param name="heroName">The typed hero name, or null when none is typed; read once per text that has the tag.
    /// A read that throws counts as none.</param>
    public DescriptionText(TextCleaner cleaner, Func<string?> heroName)
    {
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(heroName);
        this.cleaner = cleaner;
        this.heroName = heroName;
    }

    /// <summary>The text as it should be said.</summary>
    public string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Contains(HeroTag, StringComparison.Ordinal))
        {
            return cleaner.Clean(text);
        }
        var cleaned = cleaner.Clean(text.Replace(HeroTag, Mark.ToString(), StringComparison.Ordinal));
        var name = Name();
        var said = new StringBuilder(cleaned.Length + 16);
        for (var i = 0; i < cleaned.Length; i++)
        {
            if (cleaned[i] != Mark)
            {
                said.Append(cleaned[i]);
            }
            else if (name is not null)
            {
                said.Append(name);
            }
            else
            {
                said.Append(StartsASentence(said) ? "The protagonist" : StandIn);
            }
        }
        return said.ToString();
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read says the stand-in: the tag is never dropped.")]
    private string? Name()
    {
        try
        {
            return heroName() is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The start of the text, or a sentence end before it with only spaces between.
    private static bool StartsASentence(StringBuilder before)
    {
        for (var i = before.Length - 1; i >= 0; i--)
        {
            if (!char.IsWhiteSpace(before[i]))
            {
                return before[i] is '.' or '!' or '?';
            }
        }
        return true;
    }
}
