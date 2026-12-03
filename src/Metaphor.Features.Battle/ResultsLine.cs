using System.Globalization;

namespace Metaphor.Features.Battle;

/// <summary>The words of a won battle's results line (#166, #1092): "Gained 1067 experience, 467 archetype experience,
/// 1559 MAG, and 444 money" (money last, as the screen shows it, #1410), each part only when it rose.</summary>
public static class ResultsLine
{
    /// <summary>The awarded EXP's word: NVDA read "EXP" as "express" (the maintainer's by-ear comment of 2026-12-01
    /// on #1092).</summary>
    private const string Experience = "experience";

    /// <summary>The awarded archetype EXP's word, for the same reason.</summary>
    private const string ArchetypeExperience = "archetype experience";

    /// <summary>The results line from the awarded EXP and archetype EXP (#1092), or null when none. Money and MAG are
    /// left to the purse's line (<see cref="Says"/>), so they are said once.</summary>
    public static string? ExpSays(int exp, int archetypeExp)
    {
        var parts = new List<string>();
        void Add(int amount, string what)
        {
            if (amount > 0)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{amount} {what}"));
            }
        }
        Add(exp, Experience);
        Add(archetypeExp, ArchetypeExperience);
        return parts.Count switch
        {
            0 => null,
            1 => "Gained " + parts[0],
            _ => "Gained " + string.Join(", ", parts[..^1]) + " and " + parts[^1],
        };
    }

    /// <summary>What a rise in the purse says, with the awarded
    /// <paramref name="exp"/> and <paramref name="archetypeExp"/> before it (#1092), or null when nothing rose.</summary>
    public static string? Says(int money, int mag, int exp = 0, int archetypeExp = 0)
    {
        var parts = new List<string>();
        void Add(bool rose, FormattableString part)
        {
            if (rose)
            {
                parts.Add(part.ToString(CultureInfo.InvariantCulture));
            }
        }
        Add(exp > 0, $"{exp} {Experience}");
        Add(archetypeExp > 0, $"{archetypeExp} {ArchetypeExperience}");
        Add(mag > 0, $"{mag} MAG");
        Add(money > 0, $"{money} money");
        return parts.Count switch
        {
            0 => null,
            1 => "Gained " + parts[0],
            _ => "Gained " + string.Join(", ", parts[..^1]) + (parts.Count > 2 ? ", and " : " and ") + parts[^1],
        };
    }
}
