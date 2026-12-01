using System.Globalization;

namespace Metaphor.Core.Battle;

/// <summary>How HP is said against its maximum (#1287): "550 max" when the two are equal, "N of M" when not, and
/// just "N" when the maximum isn't known.</summary>
public static class HpWording
{
    /// <summary>The words for <paramref name="hp"/> against <paramref name="max"/>; the caller adds any unit after.</summary>
    public static string Of(int hp, int? max) => max switch
    {
        { } known when known == hp => string.Create(CultureInfo.InvariantCulture, $"{hp} max"),
        { } known => string.Create(CultureInfo.InvariantCulture, $"{hp} of {known}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{hp}"),
    };

    /// <summary>Analyse's whole HP phrase (#255): "1320 HP, full" when every unit is full, else "HP 1140 and 1440 of
    /// 1440". "max" is avoided because it ran into the next row name ("max. Charge" heard as "maximum charge").</summary>
    public static string ForAnalyse(IReadOnlyList<int> hps, int max, Func<List<string>, string> join)
    {
        var values = join([.. hps.Select(hp => hp.ToString(CultureInfo.InvariantCulture))]);
        return hps.All(hp => hp == max)
            ? string.Create(CultureInfo.InvariantCulture, $"{values} HP, full")
            : string.Create(CultureInfo.InvariantCulture, $"HP {values} of {max}");
    }

    /// <summary>The words for several units' HP sharing one maximum, joined by <paramref name="join"/>: "1140 and 1440 of
    /// 1440", or "1440 and 1440 max" when every one is full.</summary>
    public static string Of(IReadOnlyList<int> hps, int max, Func<List<string>, string> join)
    {
        var values = join([.. hps.Select(hp => hp.ToString(CultureInfo.InvariantCulture))]);
        return hps.All(hp => hp == max)
            ? string.Create(CultureInfo.InvariantCulture, $"{values} max")
            : string.Create(CultureInfo.InvariantCulture, $"{values} of {max}");
    }
}
