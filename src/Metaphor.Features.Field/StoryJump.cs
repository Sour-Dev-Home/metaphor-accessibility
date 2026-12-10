namespace Metaphor.Features.Field;

/// <summary>One objective row of <c>row-setters.json</c> (#1870) as the story jump needs it: its own flag, the flags
/// that end it, and what its setters need on and off.</summary>
/// <param name="Number">The row, from 1.</param>
/// <param name="Starts">The row's own flag.</param>
/// <param name="EndedBy">The next row's flag; null for the last row.</param>
/// <param name="Later">When no event sets <paramref name="EndedBy"/>, the first later row's flag some event sets.</param>
/// <param name="Needs">The flags any of its setters needs on.</param>
/// <param name="NeedsOff">The flags any of its setters needs off.</param>
public sealed record StoryRow(
    int Number, int Starts, int? EndedBy, int? Later, IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff);

/// <summary>The story flags to turn on and off, in ascending order.</summary>
public sealed record StoryJumpFlags(IReadOnlyList<int> On, IReadOnlyList<int> Off);

/// <summary>The flags that put a test save at an objective row (#1919), from the flag graph's rows. The objective shown
/// is the row of the highest set row flag (<see cref="MainMissionFlags.CurrentIndex"/>), so row n needs every row
/// flag up to its own on and every later one off. Its setters must be able to fire, so what they need on is on and
/// what they need off is off; a flag one setter needs on and another off is left alone. What earlier rows' setters
/// needed on is on too, since they fired, unless row n's setters need it off. Nothing else is touched: the graph names
/// no other flag a row's events set.</summary>
public static class StoryJump
{
    /// <summary>The flags for row <paramref name="row"/> of <paramref name="rows"/>; null when no row has that
    /// number.</summary>
    public static StoryJumpFlags? FlagsFor(IReadOnlyList<StoryRow> rows, int row)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.FirstOrDefault(r => r.Number == row) is not { } target)
        {
            return null;
        }
        var rowFlags = rows.SelectMany(r => new[] { r.Starts, r.EndedBy, r.Later }).OfType<int>().ToHashSet();
        var low = rowFlags.Where(f => f <= target.Starts).ToHashSet();
        var high = rowFlags.Where(f => f > target.Starts).ToHashSet();
        var conflict = target.Needs.Intersect(target.NeedsOff).ToHashSet();
        var needOff = target.NeedsOff.Where(f => !conflict.Contains(f) && !rowFlags.Contains(f)).ToHashSet();
        var needOn = target.Needs.Where(f => !conflict.Contains(f) && !rowFlags.Contains(f));
        var earlier = rows.Where(r => r.Number < row).SelectMany(r => r.Needs)
            .Where(f => !rowFlags.Contains(f) && !needOff.Contains(f) && !conflict.Contains(f));
        var on = low.Concat(needOn).Concat(earlier).Distinct().Order().ToList();
        var off = high.Concat(needOff).Distinct().Order().ToList();
        return new(on, off);
    }

    /// <summary>The row the save is at, as the objective shows it: the row whose own flag is the highest set one; null
    /// when none is set or a flag can't be read.</summary>
    public static int? Current(IReadOnlyList<StoryRow> rows, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(storyFlag);
        foreach (var row in rows.OrderByDescending(r => r.Starts))
        {
            switch (storyFlag(row.Starts))
            {
                case null:
                    return null;
                case true:
                    return row.Number;
            }
        }
        return null;
    }

    /// <summary>The row after <paramref name="current"/> (null for none yet: the first), or before it when
    /// <paramref name="forward"/> is false; null past either end.</summary>
    public static int? Step(IReadOnlyList<StoryRow> rows, int? current, bool forward)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var numbers = rows.Select(r => r.Number).Order().ToList();
        if (numbers.Count == 0)
        {
            return null;
        }
        if (current is not { } now)
        {
            return forward ? numbers[0] : null;
        }
        return forward
            ? numbers.Where(n => n > now).Cast<int?>().FirstOrDefault()
            : numbers.Where(n => n < now).Cast<int?>().LastOrDefault();
    }
}
