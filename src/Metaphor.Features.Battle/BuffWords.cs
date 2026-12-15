namespace Metaphor.Features.Battle;

/// <summary>The words for a unit's four buff stages inside a line: "attack up, hit and evasion down".</summary>
internal static class BuffWords
{
    public const int Attack = 0;
    public const int Defence = 1;
    public const int Evasion = 2;
    public const int Hit = 3;

    /// <summary>Each stage <paramref name="what"/> says something of (null for nothing), attack first; hit and evasion
    /// as one when the same is said of both, as the game sets both together
    /// (docs/findings/battle-unit-buffs-and-debuffs-static.md).</summary>
    public static IEnumerable<string> Each(Func<int, string?> what)
    {
        if (what(Attack) is { } attack)
        {
            yield return $"attack {attack}";
        }
        if (what(Defence) is { } defence)
        {
            yield return $"defence {defence}";
        }
        var (hit, evasion) = (what(Hit), what(Evasion));
        if (hit is not null && hit == evasion)
        {
            yield return $"hit and evasion {hit}";
            yield break;
        }
        if (hit is not null)
        {
            yield return $"hit {hit}";
        }
        if (evasion is not null)
        {
            yield return $"evasion {evasion}";
        }
    }
}
