using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metaphor.Core.Menus;

/// <summary>The level-up point screen's fields (#624), from the bytes of its choice (<see cref="ScreenClass"/>) at
/// <see cref="Offset"/>: the member's character ID, the five stats' shown values, the points put in each and the points
/// left. A static reading of game build 548ddc95… (Steam build 18330018), <c>[NEEDS VERIFICATION]</c> live until a
/// session's owner-state log shows them (docs/findings/level-up-point-distribution-choice-static.md). A read whose two
/// arrays don't count five, whose values aren't stats (1 to 99) or whose points are impossible isn't taken, except that
/// five shown values of 0 are taken as none shown (<see cref="ValuesShown"/>): the Status menu's own point screen
/// (<see cref="StatusScreenClass"/>) holds the same fields and never writes them
/// (docs/findings/status-point-distribution-choice-static.md). Two reads with the same fields are equal.</summary>
public sealed class LevelUpPoints : IEquatable<LevelUpPoints>
{
    /// <summary>The point screen's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ResultDistributionPointChoice@ope@ui@app";

    /// <summary>The Status menu's point screen (#1917's census), a sibling of <see cref="ScreenClass"/> on the same
    /// base, with the fields at the same offsets.</summary>
    public const string StatusScreenClass = "StatusDistributionPointChoice@ope@ui@app";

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

    // Also how a recording reads the fields back (#2008): one made before they were written whole has no values, which a
    // replay names rather than say none.
    [JsonConstructor]
    private LevelUpPoints(
        int member, bool distributing, IReadOnlyList<int> shownValues, IReadOnlyList<int> pointsPutIn, int pointsField)
    {
        if (shownValues?.Count != Stats || pointsPutIn?.Count != Stats)
        {
            throw new JsonException($"a level-up's points need {Stats} values and {Stats} points put in");
        }
        Member = member;
        Distributing = distributing;
        ShownValues = [.. shownValues];
        PointsPutIn = [.. pointsPutIn];
        PointsField = pointsField;
        ValuesShown = ShownValues.Any(value => value != 0);
    }

    /// <summary>The five stats' shown values as read, in the rows' order; <see cref="Value"/> says which count.</summary>
    public IReadOnlyList<int> ShownValues { get; }

    /// <summary>The points put in each of the five stats, in the same order.</summary>
    public IReadOnlyList<int> PointsPutIn { get; }

    /// <summary>Whether the choice holds the shown values: false when all five read 0, as on
    /// <see cref="StatusScreenClass"/>, whose set-up (<c>0xdbf660</c>) writes only the points put in and the points
    /// left; <see cref="Value"/> is then null.</summary>
    public bool ValuesShown { get; }

    /// <summary>The points-left field as read, whatever <see cref="Distributing"/> says: the Status screen's set-up
    /// writes it on every refresh without reading the mode byte (<c>0xdbf660</c>).</summary>
    public int PointsField { get; }

    /// <summary>The member's character ID, the unit table's numbering (1 is the protagonist).</summary>
    public int Member { get; }

    /// <summary>Whether the screen hands out points: the mode in which confirming adds them to the stats and sets the
    /// points left (<c>vf73</c>, <c>vf19</c>); otherwise its first array is the level's gains and no points are left.
    /// </summary>
    public bool Distributing { get; }

    /// <summary>The points left to put in, or null outside <see cref="Distributing"/>.</summary>
    public int? PointsLeft => Distributing ? PointsField : null;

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
        }
        // All five 0 is the Status screen's never-written array; otherwise each must be a stat.
        if (values.Any(value => value != 0) && values.Any(value => value is < 1 or > 99))
        {
            return null;
        }
        return new LevelUpPoints(BitConverter.ToInt32(bytes.Slice(0, 4)), bytes[ModeAt] != 0, values, added, points);
    }

    /// <summary>Stat <paramref name="stat"/>'s shown value, with the points put in it; null outside the five.</summary>
    public int? Value(int stat) => ValuesShown && stat is >= 0 and < Stats ? ShownValues[stat] : null;

    /// <summary>The points put in stat <paramref name="stat"/> (the level's gain outside <see cref="Distributing"/>);
    /// null outside the five.</summary>
    public int? Added(int stat) => stat is >= 0 and < Stats ? PointsPutIn[stat] : null;

    /// <summary>The first stat whose value or points differ from <paramref name="before"/>'s, or null when none do.
    /// </summary>
    public int? ChangedStat(LevelUpPoints before)
    {
        ArgumentNullException.ThrowIfNull(before);
        for (var stat = 0; stat < Stats; stat++)
        {
            if (ShownValues[stat] != before.ShownValues[stat] || PointsPutIn[stat] != before.PointsPutIn[stat])
            {
                return stat;
            }
        }
        return null;
    }

    public bool Equals(LevelUpPoints? other) =>
        other is not null && Member == other.Member && Distributing == other.Distributing && PointsField == other.PointsField
        && ShownValues.SequenceEqual(other.ShownValues) && PointsPutIn.SequenceEqual(other.PointsPutIn);

    public override bool Equals(object? obj) => Equals(obj as LevelUpPoints);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Member);
        hash.Add(Distributing);
        hash.Add(PointsField);
        foreach (var value in ShownValues)
        {
            hash.Add(value);
        }
        foreach (var put in PointsPutIn)
        {
            hash.Add(put);
        }
        return hash.ToHashCode();
    }
}
