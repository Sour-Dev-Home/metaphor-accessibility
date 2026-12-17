using System.Globalization;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>How a screen says the items a choice uses (#2124): "uses 2 Flour, 1 Egg".</summary>
internal static class NeededItemWords
{
    /// <summary>The items of <paramref name="needs"/>, each <paramref name="times"/> over, by
    /// <paramref name="itemName"/>; null when there are none or a name isn't known, so a part is never passed off as
    /// the whole cost.</summary>
    internal static string? Uses(IReadOnlyList<NeededItem> needs, Func<int, string?>? itemName, int times = 1)
    {
        var said = needs.Select(need => itemName?.Invoke(need.Item) is { } name
            ? string.Create(CultureInfo.InvariantCulture, $"{need.Count * times} {name}") : null).ToList();
        return said.Count == 0 || said.Contains(null) ? null : "uses " + string.Join(", ", said);
    }
}
