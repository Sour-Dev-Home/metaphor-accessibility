namespace Metaphor.Features.Menus;

/// <summary>The area map's rows by the serials their names are fetched with (#2525). The game fetches the names of the
/// rows on view, top first, before the cursor input that shows them, but leaves out those it still holds, and may fetch
/// more after the last row on view. So the names not placed yet are put in the rows on view not placed yet, in order, when there
/// is one for each; a row whose name isn't known gives null (docs/findings/area-map-rows-follow-the-cursor.md). Not safe
/// to use from several threads.</summary>
internal sealed class AreaMapRows
{
    /// <summary>How many rows the map shows at once, in both logs of a longer list.</summary>
    public const int OnView = 5;

    private readonly Dictionary<int, int> serials = [];
    private readonly List<int> batch = [];

    /// <summary>Forgets every row, as the map closes.</summary>
    public void Clear()
    {
        serials.Clear();
        batch.Clear();
    }

    /// <summary>Adds a row name the game fetched since the last <see cref="Settled"/>.</summary>
    public void Fetched(int serial)
    {
        if (batch.Count < OnView && !batch.Contains(serial))
        {
            batch.Add(serial);
        }
    }

    /// <summary>Takes the names fetched as those of the rows on view from <paramref name="first"/>, of
    /// <paramref name="count"/>.</summary>
    public void Settled(int first, int count)
    {
        var rows = Enumerable.Range(first, Math.Clamp(count - first, 0, OnView)).Where(row => !serials.ContainsKey(row))
            .ToList();
        var names = batch.Where(serial => !serials.ContainsValue(serial)).ToList();
        if (rows.Count == names.Count)
        {
            foreach (var (row, name) in rows.Zip(names))
            {
                serials[row] = name;
            }
        }
        batch.Clear();
    }

    /// <summary>The serial of the name of row <paramref name="index"/>, or null when it isn't known.</summary>
    public int? SerialAt(int index) => serials.TryGetValue(index, out var serial) ? serial : null;
}
