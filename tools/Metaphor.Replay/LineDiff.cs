namespace Metaphor.Replay;

/// <summary>A line only one of two runs said: <paramref name="Before"/> is its place in the first run's lines, or
/// <paramref name="After"/> in the second's; the other is null.</summary>
public readonly record struct LineChange(int? Before, int? After);

/// <summary>Two runs' lines side by side (#1991): the longest run of lines both said, in order, counts as the same, so
/// one missing line doesn't make every later one differ.</summary>
public static class LineDiff
{
    /// <summary>The lines only one run said, in order.</summary>
    public static IReadOnlyList<LineChange> Of(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var start = 0;
        while (start < before.Count && start < after.Count && before[start] == after[start])
        {
            start++;
        }
        var (rows, columns) = (before.Count - start, after.Count - start);
        // common[i][j]: how many lines the runs share from before[start + i] and after[start + j] on.
        var common = new int[rows + 1][];
        common[rows] = new int[columns + 1];
        for (var i = rows - 1; i >= 0; i--)
        {
            common[i] = new int[columns + 1];
            for (var j = columns - 1; j >= 0; j--)
            {
                common[i][j] = before[start + i] == after[start + j]
                    ? common[i + 1][j + 1] + 1
                    : Math.Max(common[i + 1][j], common[i][j + 1]);
            }
        }
        var changes = new List<LineChange>();
        for (var (i, j) = (0, 0); i < rows || j < columns;)
        {
            if (i < rows && j < columns && before[start + i] == after[start + j])
            {
                i++;
                j++;
            }
            else if (j == columns || (i < rows && common[i + 1][j] >= common[i][j + 1]))
            {
                changes.Add(new(start + i++, null));
            }
            else
            {
                changes.Add(new(null, start + j++));
            }
        }
        return changes;
    }
}
