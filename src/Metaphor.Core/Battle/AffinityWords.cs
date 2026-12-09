namespace Metaphor.Core.Battle;

/// <summary>Affinities in words, grouped: "weak to Fire, resists Wind and Dark" (#164 for enemies, #160 for
/// archetypes). The screens show them only as icons.</summary>
public static class AffinityWords
{
    /// <summary>Every damage element's bit, for <see cref="Describe(Func{AffinityElement, AffinityFlags}, int)"/>'s mask.</summary>
    public const int AllElements = (1 << 10) - 1;

    /// <summary>The affinities <paramref name="flagsOf"/> gives among the elements set in <paramref name="mask"/> (bit n
    /// for element n), grouped: weak, resists, nulls, repels, drains; null when none.</summary>
    public static string? Describe(Func<AffinityElement, AffinityFlags> flagsOf, int mask)
    {
        ArgumentNullException.ThrowIfNull(flagsOf);
        var groups = new List<(string Verb, List<string> Elements)>
        {
            ("weak to", []), ("resists", []), ("nulls", []), ("repels", []), ("drains", []),
        };
        foreach (var element in Enum.GetValues<AffinityElement>())
        {
            if ((mask & (1 << (int)element)) == 0)
            {
                continue;
            }
            var flags = flagsOf(element);
            // One verb per element, the strongest first.
            int? group = (flags & AffinityFlags.Drain) != 0 ? 4
                : (flags & AffinityFlags.Repel) != 0 ? 3
                : (flags & AffinityFlags.Null) != 0 ? 2
                : (flags & AffinityFlags.Weak) != 0 ? 0
                : (flags & AffinityFlags.Resist) != 0 ? 1
                : null;
            if (group is { } at)
            {
                groups[at].Elements.Add(element.ToString());
            }
        }
        var parts = groups.Where(g => g.Elements.Count > 0).Select(g => $"{g.Verb} {Join(g.Elements)}").ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The affinities of a row of entries in element order (an archetype's), all ten elements; null when
    /// none.</summary>
    public static string? Describe(IReadOnlyList<AffinityEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return Describe(element => (int)element < entries.Count ? entries[(int)element].Flags : AffinityFlags.None,
            AllElements);
    }

    private static string Join(List<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];
}
