namespace Metaphor.Core.Menus;

/// <summary>Reads the Royal Virtues screen's state and the virtues it shows (#1917).</summary>
public interface IRoyalVirtues
{
    /// <summary>Whether the Royal Virtues screen opened from the field is up; false when it isn't or the read failed.
    /// </summary>
    bool ScreenOpen();

    /// <summary>Virtue <paramref name="virtue"/>'s points, or null when unknown.</summary>
    int? Points(int virtue);

    /// <summary>The points virtue <paramref name="virtue"/> needs for rank <paramref name="stage"/> + 2 (stage 0 to 3),
    /// or null when unknown.</summary>
    int? Threshold(int virtue, int stage);
}

/// <summary>The five Royal Virtues' ranks as the game works them out, kept here so they are tested without the game.
/// On build 548ddc95… (Steam build 18330018), <c>0x3b3610</c> reads virtue <c>id</c>'s points, a <c>short</c> in the
/// game data block at <see cref="PointsOffset"/> + id × 2, against four <c>short</c> thresholds in
/// <c>PCParamTable.bin</c>'s entry <c>id</c>: the rank is 1 plus the highest step whose threshold the points reach, so
/// 1 when none is (docs/findings/virtue-and-follower-detail-screens-have-no-rows-static.md,
/// docs/findings/royal-virtues-screen-is-field-scene-4-static.md).</summary>
public static class RoyalVirtueRanks
{
    /// <summary>How many Royal Virtues there are.</summary>
    public const int Count = 5;

    /// <summary>How many thresholds each virtue has, one per rank past the first.</summary>
    public const int Steps = 4;

    /// <summary>The highest rank.</summary>
    public const int MaxRank = Steps + 1;

    /// <summary>Where virtue 0's points lie in the game data block.</summary>
    public const int PointsOffset = 0x24668;

    /// <summary>The size of one <c>PCParamTable.bin</c> entry, counted from the table's first entry.</summary>
    public const int EntrySize = 0x16;

    /// <summary>Where step 0's threshold lies in an entry: <c>0x3b3610</c> reads <c>[table]+0x1e+id×0x16</c>, and the
    /// first entry starts at <c>+0x10</c>.</summary>
    public const int ThresholdOffset = 0x0e;

    /// <summary>The rank <paramref name="points"/> reach against <paramref name="thresholds"/> (step 0 first), as
    /// <c>0x3b3610</c> works it out: checked from the last step down, the first threshold reached gives its step + 2.
    /// </summary>
    public static int Rank(int points, IReadOnlyList<int> thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        for (var step = Math.Min(thresholds.Count, Steps) - 1; step >= 0; step--)
        {
            if (thresholds[step] <= points)
            {
                return step + 2;
            }
        }
        return 1;
    }

    /// <summary>The points still needed for the next rank, or null at <see cref="MaxRank"/>.</summary>
    public static int? ToNext(int points, IReadOnlyList<int> thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        var rank = Rank(points, thresholds);
        return rank >= MaxRank || rank - 1 >= thresholds.Count ? null : Math.Max(thresholds[rank - 1] - points, 0);
    }
}
