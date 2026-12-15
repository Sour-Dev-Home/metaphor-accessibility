using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The rows of a list the game draws whole, by the serials it fetches their names by (#1972): each draw fetches
/// one name per row, row 0 first, whatever rows are on view, and a row's serial can repeat (every follower not met yet
/// has the same one). A draw that a settled cursor input on the list follows is its last rows' worth of fetches, so
/// names fetched before it (another layout's, or an earlier draw's) are passed over, and fewer than a whole draw leaves
/// the rows as they were. <see cref="FetchedRows"/> is for lists that fetch only the rows on view. Safe to use from
/// several threads.</summary>
/// <remarks>On build 548ddc95 the Followers list draws this way
/// (docs/findings/followers-list-draws-every-row-and-unmet-rows-static.md).</remarks>
internal sealed class WholeListRows(string screenClass)
{
    private readonly Lock gate = new();
    private readonly Queue<int> fetched = new();
    private int[] rows = [];
    private long? manager;

    /// <summary>Adds a row name the game fetched, a repeat too. Only the latest <see cref="ScreenEvent.LongestList"/>
    /// are kept.</summary>
    public void Fetched(int serial)
    {
        lock (gate)
        {
            if (fetched.Count == ScreenEvent.LongestList)
            {
                fetched.Dequeue();
            }
            fetched.Enqueue(serial);
        }
    }

    /// <summary>Takes a cursor input of any screen: a settled one on the list takes the last whole draw since the last
    /// input as its rows. A new visit (a manager not seen before) with no whole draw has no known rows.</summary>
    public void Cursor(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            if (string.Equals(input.ScreenClass, screenClass, StringComparison.Ordinal) && !input.IsMove)
            {
                if (input.Count is { } count and > 0 && count <= fetched.Count)
                {
                    rows = [.. fetched.Skip(fetched.Count - count)];
                }
                else if (manager != input.Manager)
                {
                    rows = [];
                }
                manager = input.Manager;
            }
            fetched.Clear();
        }
    }

    /// <summary>The serial of row <paramref name="index"/>'s name, or null when it isn't known.</summary>
    public int? SerialAt(int index)
    {
        lock (gate)
        {
            return index >= 0 && index < rows.Length ? rows[index] : null;
        }
    }
}
