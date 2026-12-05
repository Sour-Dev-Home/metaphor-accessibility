using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The Equipment item list's rows, named from the equipment names the game fetches for the rows coming into
/// view (#923). Not thread-safe: <see cref="EquipmentFocus"/> holds its lock around every call.</summary>
public sealed class EquipmentItemRows
{
    /// <summary>The item list's rows on view, an inference <c>[NEEDS VERIFICATION]</c> by ear (#923): on build
    /// 548ddc95 (Steam 18330018) an 18-row list opened at index 5 with row 0 first on view fetched five equipment names
    /// (flags 8), and moving to index 4 fetched none (2026-11-24 session, #923); a 7-row list opened on its worn item
    /// fetched five, all but the worn one's (docs/findings/item-equipment-menu-names-from-resolves.md). Six lines, less
    /// the worn row the list opens on, fit both. A batch that doesn't fit stops the naming for that visit, so a wrong
    /// guess falls back to positions instead of naming the wrong row.</summary>
    public const int ViewRows = 6;

    // The names fetched since the last cursor input, the rows named so far, the rows on view, the worn row (where the
    // list opened, when the slot has an item) and whether the fetches stopped fitting the view.
    private readonly List<int> batch = [];
    private readonly Dictionary<int, int> rows = [];
    private (int First, int End) view;
    private int? wornItem;
    private bool unknown;
    private bool visit;

    // The sort position the visit opened with, and whether it has changed since (#1368).
    private int? openingSort;
    private bool sorted;
    private int? lastSort;

    /// <summary>The sort position the last settled input changed the list to (a sort, not the opening), else null.</summary>
    public int? SortedTo { get; private set; }

    /// <summary>The row the list opened on, where the slot's worn item is; null when the slot has none or after a
    /// sort.</summary>
    public int? WornRow { get; private set; }

    /// <summary>Whether the row holds the slot's worn item: the row the list opened on until a sort, then the row whose
    /// item's name serial (<paramref name="rowName"/>, from its item ID) is the worn item's; null names no row (#1368).
    /// Whether the list can show a second row of the same item, which would also match, is
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public bool IsWorn(int index, int? rowName) =>
        sorted ? rowName is { } name && name == wornItem : index == WornRow;

    /// <summary>Takes an equipment name fetched outside a character's block as the next row's, once.</summary>
    public void Fetched(int serial)
    {
        if (!batch.Contains(serial))
        {
            batch.Add(serial);
        }
    }

    /// <summary>Drops the names fetched so far, as at the list's header.</summary>
    public void DropBatch() => batch.Clear();

    /// <summary>A cursor input on a screen other than the item list: drops the batch, and ends the visit unless
    /// <paramref name="keepVisit"/> (the swap opens over the item list and goes back to it).</summary>
    public void Elsewhere(bool keepVisit)
    {
        batch.Clear();
        if (!keepVisit)
        {
            visit = false;
        }
    }

    /// <summary>A cursor input on the item list: a move only drops the batch; a settled one names the rows that came
    /// into view. <paramref name="worn"/> is the item worn in the focused slot, taken when the visit starts.</summary>
    public void Settle(CursorInput input, int? worn)
    {
        var fetched = batch.ToList();
        batch.Clear();
        SortedTo = null;
        if (input.IsMove)
        {
            return;
        }
        SortedTo = visit && lastSort is { } before && input.Mode is { } after && after != before ? after : null;
        lastSort = visit ? input.Mode ?? lastSort : input.Mode;
        if (!visit)
        {
            visit = true;
            rows.Clear();
            view = (0, 0);
            unknown = false;
            wornItem = worn;
            WornRow = worn is null ? null : input.Index;
            openingSort = input.Mode;
            sorted = false;
        }
        else if (!sorted && openingSort is { } opened && input.Mode is { } now && now != opened)
        {
            Sort();
        }
        TakeView(input, fetched);
    }

    // A sort (LB/RB) reordered the rows (ScreenModes.EquipItemSortOffset): the worn item left the row the list opened on,
    // and names taken by row no longer fit, so the rows say positions unless their item IDs name them.
    private void Sort()
    {
        sorted = true;
        WornRow = null;
        unknown = true;
        rows.Clear();
    }

    /// <summary>The row's name serial, or null when it isn't known.</summary>
    public int? NameAt(int index) =>
        unknown ? null
        : index == WornRow ? wornItem
        : rows.TryGetValue(index, out var serial) ? serial
        : null;

    // Names the rows that came into view, in order, the worn row left out, when the batch fits them, or every row on view
    // when it fits those: a scroll, and the return from the swap, can fetch the whole view again
    // (docs/findings/equipment-item-list-refetches-its-view.md). Else stops naming.
    private void TakeView(CursorInput input, List<int> fetched)
    {
        var end = input.Row + ViewRows;
        if (input.Count is { } count)
        {
            end = Math.Min(end, count);
        }
        var (first, last) = view;
        var onView = Enumerable.Range(input.Row, Math.Max(0, end - input.Row)).Where(row => row != WornRow).ToList();
        var arrived = onView.Where(row => row < first || row >= last).ToList();
        view = (input.Row, end);
        if (fetched.Count == 0 || unknown)
        {
            return;
        }
        var named = fetched.Count == arrived.Count ? arrived : fetched.Count == onView.Count ? onView : null;
        if (named is null)
        {
            unknown = true;
            rows.Clear();
            return;
        }
        for (var at = 0; at < fetched.Count; at++)
        {
            rows[named[at]] = fetched[at];
        }
    }
}
