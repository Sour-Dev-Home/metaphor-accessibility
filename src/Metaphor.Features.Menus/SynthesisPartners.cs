using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>Says a Synthesis's partner needs (#1104) by archetype line, in the mod's own English words: "Needs a partner
/// from Seeker, Mage or Healer, and one from Knight or Warrior", and each other way of casting it after "Or". The lines
/// come from <c>Synthesis.TBL</c> (docs/findings/synthesis-partners-from-synthesis-table.md); whether the camp screen
/// shows the same needs, and in this order, is <c>[NEEDS VERIFICATION]</c> by ear (game build 548ddc95, Steam
/// 18330018).</summary>
public static class SynthesisPartners
{
    /// <summary>The needs said with each line's name from <see cref="MessageSerials.ArchetypeNames"/>, or null for none,
    /// or when a partner has no line whose name is known.</summary>
    public static string? Says(IReadOnlyList<SynthesisNeed> needs, MessageSerials serials, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(needs);
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        return Says(needs, line => ClassNames.LineName(serials, line, cleaner));
    }

    private static string? Says(IReadOnlyList<SynthesisNeed> needs, Func<int, string?> lineName)
    {
        List<string> ways = [];
        foreach (var need in needs)
        {
            List<string> partners = [];
            foreach (var lines in need.Partners)
            {
                var names = lines.Select(lineName).OfType<string>().Distinct().ToList();
                if (names.Count == 0)
                {
                    return null;
                }
                partners.Add(names.Count == 1
                    ? names[0]
                    : $"{string.Join(", ", names.Take(names.Count - 1))} or {names[^1]}");
            }
            ways.Add(partners.Count == 1
                ? $"a partner from {partners[0]}"
                : $"a partner from {string.Join(", one from ", partners.Take(partners.Count - 1))}, and one from {partners[^1]}");
        }
        return ways.Count == 0 ? null : "Needs " + string.Join(". Or ", ways);
    }
}
