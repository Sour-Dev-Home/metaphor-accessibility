namespace Metaphor.Core.Menus;

/// <summary>The level-up point screen's fields (#624), from the bytes of its choice (<see cref="ScreenClass"/>) at
/// <see cref="Offset"/>: the member's character ID, the five stats' shown values, the points put in each and the points
/// left. A static reading of game build 548ddc95… (Steam build 18330018), <c>[NEEDS VERIFICATION]</c> live until a
/// session's owner-state log shows them (docs/findings/level-up-point-distribution-choice-static.md). A read whose two
/// arrays don't count five, whose values aren't stats (1 to 99) or whose points are impossible isn't taken. Two reads
/// with the same fields are equal.</summary>
public sealed class LevelUpPoints : IEquatable<LevelUpPoints>
{
    /// <summary>The point screen's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ResultDistributionPointChoice@ope@ui@app";

    /// <summary>Where the read starts, from the choice: the member's ID.</summary>
    public const int Offset = 0x3e0;

    /// <summary>How many bytes the hook reads: up to the points left, inclusive.</summary>
    public const int Length = 0xb4;

    /// <summary>The five stats, in the rows' order.</summary>
    public const int Stats = 5;

    // From Offset: the mode byte (+0x425), the points-put-in array's count (+0x430) and values (+0x438), the shown
    // values' count (+0x458) and values (+0x460), and the points left (+0x490).
    private const int ModeAt = 0x45;
    private const int AddedCountAt = 0x50;
    private const int AddedAt = 0x58;
    private const int ValuesCountAt = 0x78;
    private const int ValuesAt = 0x80;
    private const int PointsAt = 0xb0;
    private const int MostPoints = 999;

    private readonly int[] values;
    private readonly int[] added;
    private readonly int points;

    private LevelUpPoints(int member, bool distributing, int[] values, int[] added, int points)
    {
        Member = member;
        Distributing = distributing;
        this.values = values;
        this.added = added;
        this.points = points;
    }

    /// <summary>The member's character ID, the unit table's numbering (1 is the protagonist).</summary>
    public int Member { get; }

    /// <summary>Whether the screen hands out points: the mode in which confirming adds them to the stats and sets the
    /// points left (<c>vf73</c>, <c>vf19</c>); otherwise its first array is the level's gains and no points are left.
    /// </summary>
    public bool Distributing { get; }

    /// <summary>The points left to put in, or null outside <see cref="Distributing"/>.</summary>
    public int? PointsLeft => Distributing ? points : null;

    /// <summary>The fields in <paramref name="bytes"/>, read from the choice's <see cref="Offset"/>, or null when they
    /// don't read as the screen's.</summary>
    public static LevelUpPoints? Of(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Length
            || BitConverter.ToInt32(bytes.Slice(AddedCountAt, 4)) != Stats
            || BitConverter.ToInt32(bytes.Slice(ValuesCountAt, 4)) != Stats)
        {
            return null;
        }
        var points = BitConverter.ToInt32(bytes.Slice(PointsAt, 4));
        if (points is < 0 or > MostPoints)
        {
            return null;
        }
        var values = new int[Stats];
        var added = new int[Stats];
        for (var stat = 0; stat < Stats; stat++)
        {
            values[stat] = BitConverter.ToInt32(bytes.Slice(ValuesAt + (4 * stat), 4));
            added[stat] = BitConverter.ToInt32(bytes.Slice(AddedAt + (4 * stat), 4));
            if (values[stat] is < 1 or > 99)
            {
                return null;
            }
        }
        return new LevelUpPoints(BitConverter.ToInt32(bytes.Slice(0, 4)), bytes[ModeAt] != 0, values, added, points);
    }

    /// <summary>Stat <paramref name="stat"/>'s shown value, with the points put in it; null outside the five.</summary>
    public int? Value(int stat) => stat is >= 0 and < Stats ? values[stat] : null;

    /// <summary>The points put in stat <paramref name="stat"/> (the level's gain outside <see cref="Distributing"/>);
    /// null outside the five.</summary>
    public int? Added(int stat) => stat is >= 0 and < Stats ? added[stat] : null;

    /// <summary>The first stat whose value or points differ from <paramref name="before"/>'s, or null when none do.
    /// </summary>
    public int? ChangedStat(LevelUpPoints before)
    {
        ArgumentNullException.ThrowIfNull(before);
        for (var stat = 0; stat < Stats; stat++)
        {
            if (values[stat] != before.values[stat] || added[stat] != before.added[stat])
            {
                return stat;
            }
        }
        return null;
    }

    public bool Equals(LevelUpPoints? other) =>
        other is not null && Member == other.Member && Distributing == other.Distributing && points == other.points
        && values.AsSpan().SequenceEqual(other.values) && added.AsSpan().SequenceEqual(other.added);

    public override bool Equals(object? obj) => Equals(obj as LevelUpPoints);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Member);
        hash.Add(Distributing);
        hash.Add(points);
        foreach (var value in values)
        {
            hash.Add(value);
        }
        foreach (var put in added)
        {
            hash.Add(put);
        }
        return hash.ToHashCode();
    }
}
