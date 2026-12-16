using System.Security.Cryptography;
using System.Text;

namespace Metaphor.Core.Settings;

/// <summary>The "what's new" text for one release (#2078): <c>whats-new.txt</c>, embedded in the mod, one file written
/// by hand per release. Lines are <c>version:</c>, <c>approved:</c> (<c>yes</c> or <c>no</c>) and <c>text:</c>; a line
/// starting with <c>#</c> is a comment. <c>{name}</c> in the text stands for an action, which the speaking side
/// replaces with the player's own button.</summary>
public sealed record WhatsNewFile(string Version, bool Approved, string Text)
{
    /// <summary>The most words the release check allows.</summary>
    public const int MaxWords = 40;

    /// <summary>Tip ids of what's-new lines start with this, and <see cref="TipStore.Replay"/> keeps them.</summary>
    public const string IdPrefix = "whatsnew-";

    private const string ResourceName = "Metaphor.Core.whats-new.txt";

    /// <summary>The words in the text, an action such as <c>{help}</c> counting as one.</summary>
    public int Words => Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>The tip id this text is heard under: the version and a short hash of the words, so a development build
    /// whose text changed says it again and one whose text didn't says nothing.</summary>
    public string Id
    {
        get
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text)), 0, 4);
            return $"{IdPrefix}{Version}-{hash}";
        }
    }

    /// <summary>The file in the mod, or null when it can't be read; no file means nothing is said.</summary>
    public static WhatsNewFile? Embedded()
    {
        try
        {
            return Parse(JsonList.ReadResource(ResourceName));
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Reads a file's content; null when it has no version or no text.</summary>
    public static WhatsNewFile? Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string? version = null;
        string? text = null;
        var approved = false;
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || line.IndexOf(':', StringComparison.Ordinal) is not (> 0 and var colon))
            {
                continue;
            }
            var value = line[(colon + 1)..].Trim();
            switch (line[..colon].Trim().ToLowerInvariant())
            {
                case "version":
                    version = value;
                    break;
                case "approved":
                    approved = value.Equals("yes", StringComparison.OrdinalIgnoreCase);
                    break;
                case "text":
                    text = value;
                    break;
            }
        }
        return string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(text)
            ? null
            : new WhatsNewFile(version, approved, text);
    }

    /// <summary>The version a what's-new tip id was heard for, or null when <paramref name="id"/> is another tip.</summary>
    public static string? VersionOf(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var cut = id.LastIndexOf('-');
        return id.StartsWith(IdPrefix, StringComparison.Ordinal) && cut > IdPrefix.Length - 1
            ? id[IdPrefix.Length..cut]
            : null;
    }

    /// <summary>Orders two versions as <c>1.2.3</c> or <c>1.2.3-beta.1</c>: by the three numbers, a release after its
    /// pre-releases, then the suffix as plain text. Negative when <paramref name="a"/> is older.</summary>
    public static int Compare(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var (numbersA, suffixA) = Split(a);
        var (numbersB, suffixB) = Split(b);
        for (var i = 0; i < 3; i++)
        {
            var order = numbersA[i].CompareTo(numbersB[i]);
            if (order != 0)
            {
                return order;
            }
        }
        if (suffixA.Length == 0 || suffixB.Length == 0)
        {
            return suffixA.Length == suffixB.Length ? 0 : suffixA.Length == 0 ? 1 : -1;
        }
        return string.CompareOrdinal(suffixA, suffixB);
    }

    private static (long[] Numbers, string Suffix) Split(string version)
    {
        var text = version.TrimStart('v');
        var dash = text.IndexOf('-', StringComparison.Ordinal);
        var suffix = dash < 0 ? "" : text[(dash + 1)..];
        var parts = (dash < 0 ? text : text[..dash]).Split('.');
        var numbers = new long[3];
        for (var i = 0; i < 3 && i < parts.Length; i++)
        {
            _ = long.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i]);
        }
        return (numbers, suffix);
    }
}
