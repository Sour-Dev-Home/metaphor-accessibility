using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>What a settled cursor input on a list told: whether it starts a new visit (a manager not seen before),
/// whether the list's view changed to another tab or opening (a new set of rows not reached by a move), whether that
/// happened on the row the focus was already on (so the menu screens tell no focus move for it), and whether the rows
/// came with the tab names (<see cref="FetchedRows.Marked"/>).</summary>
internal sealed record FetchedView(bool NewVisit, bool Switched, bool SameRow, bool Tabbed, IReadOnlyList<int> Rows);

/// <summary>A list's rows on view, by the serials the game fetches their names by (#216, #736). The game fetches the
/// view's row names top first, all of them just before the settled cursor input of an opening, a tab switch or a move,
/// or only the new row when a step scrolls the view by one; the cursor's <see cref="CursorInput.Row"/> is the view's first
/// row and <see cref="CursorInput.Top"/> the focus's line in it (docs/raw-sources/menus-by-ear-session-message-log-2026-11-22.md,
/// docs/raw-sources/item-equipment-menus-message-log-2026-11-22.md). So a batch is the names fetched since the last
/// cursor input of any screen, and a settled input on the list takes it as the view from its first row. A batch of every
/// row is the list from row 0 even when the view has scrolled: the Followers list fetched its 14 names from row 0 on the
/// move that scrolled it (Top 5, Row 1) in the 2026-12-04 by-ear session's message log (#199, mod at 7260c6f0). That
/// log isn't saved as a raw source, so the rule is [NEEDS VERIFICATION], for the Followers list and the others. Safe to use from several threads.</summary>
internal sealed class FetchedRows(string screenClass)
{
    private readonly Lock gate = new();
    private readonly List<int> batch = [];
    private List<int> visible = [];
    private bool batchOpen = true;
    private bool batchMarked;
    private long? manager;
    private int scroll;
    private int origin;
    private int? lastIndex;
    private int? count;
    private bool afterMove;

    /// <summary>Adds a row name the game fetched to the current batch.</summary>
    public void Fetched(int serial)
    {
        lock (gate)
        {
            Start();
            if (batch.Count < ScreenEvent.LongestList && !batch.Contains(serial))
            {
                batch.Add(serial);
            }
        }
    }

    /// <summary>Marks the current batch as one that fetched the list's tab names.</summary>
    public void Marked()
    {
        lock (gate)
        {
            Start();
            batchMarked = true;
        }
    }

    /// <summary>Takes a cursor input of any screen: one of another screen, or a move, starts the next batch; a settled one
    /// on the list takes the batch as its view and says what changed, else null.</summary>
    public FetchedView? Cursor(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            var hadBatch = !batchOpen && (batch.Count > 0 || batchMarked);
            var marked = hadBatch && batchMarked;
            batchOpen = true;
            if (!string.Equals(input.ScreenClass, screenClass, StringComparison.Ordinal))
            {
                return null;
            }
            if (input.IsMove)
            {
                afterMove = true;
                return null;
            }
            var newVisit = manager != input.Manager;
            manager = input.Manager;
            var switched = false;
            if (hadBatch)
            {
                switched = newVisit || (!afterMove && (input.Count != count || !batch.SequenceEqual(visible)));
                var shifted = switched ? null : Shifted(input.Row);
                visible = shifted ?? [.. batch];
                // A batch of every row (the Followers list's, #199) starts at the list's first row, whatever the view's.
                origin = shifted is null && batch.Count == input.Count ? 0 : input.Row;
            }
            else if (newVisit)
            {
                visible = [];
            }
            var sameRow = switched && !newVisit && lastIndex == input.Index;
            scroll = input.Row;
            count = input.Count;
            lastIndex = input.Index;
            afterMove = false;
            return new FetchedView(newVisit, switched, sameRow, marked, [.. visible]);
        }
    }

    /// <summary>The serial of row <paramref name="index"/>'s name, or null when it isn't on view.</summary>
    public int? SerialAt(int index)
    {
        lock (gate)
        {
            var line = index - origin;
            return line >= 0 && line < visible.Count ? visible[line] : null;
        }
    }

    private void Start()
    {
        if (batchOpen)
        {
            batch.Clear();
            batchMarked = false;
            batchOpen = false;
        }
    }

    // A one-name batch on a step that scrolled the view by one row is that row: the view keeps the rest.
    private List<int>? Shifted(int newScroll)
    {
        if (batch.Count != 1 || visible.Count < 2 || origin != scroll)
        {
            return null;
        }
        if (newScroll == scroll + 1)
        {
            return [.. visible.Skip(1), batch[0]];
        }
        return newScroll == scroll - 1 ? [batch[0], .. visible.SkipLast(1)] : null;
    }
}

/// <summary>The equipment kind an equipment name's label says, in the order of the Item and Sell lists' equipment tabs
/// (Weapons, Armour, Gear, Accessories): <c>WeaponName_</c>, <c>ArmorName_</c>, <c>SubarmorName_</c> and
/// <c>AccessoryName_</c> in <c>Equip_Message_1.msg</c>, whose rows the 2026-11-22 session's equipment tabs fetched in
/// that order (docs/findings/equipment-character-archetype-serials-static.md).</summary>
internal static class EquipmentKinds
{
    private static readonly string[] Prefixes = ["WeaponName_", "ArmorName_", "SubarmorName_", "AccessoryName_"];

    /// <summary>The kind's place (0 to 3) for an equipment name's serial, or null for any other.</summary>
    public static int? Of(MessageSerials serials, int serial)
    {
        if (!serials.InFile(serial, MessageSerials.EquipmentNames) || serials.FindBySerial(serial)?.Label is not { } label)
        {
            return null;
        }
        var kind = Array.FindIndex(Prefixes, prefix => label.StartsWith(prefix, StringComparison.Ordinal));
        return kind < 0 ? null : kind;
    }
}

/// <summary>Which tab of a tabbed list is showing (#216, #736): the tab its rows' names say
/// (<paramref name="tabOfRow"/>, null for a row that says none), else, for a tab whose rows say none (the equipment
/// tabs), the one tab next to the last that hasn't shown other rows first, as a switch moves one tab either way
/// (docs/raw-sources/menus-by-ear-session-message-log-2026-11-22.md). <paramref name="named"/> are the tabs the rows
/// can say. A tab first seen with no named tab next to it, or an empty one, isn't known.</summary>
internal sealed class ListTabs(int count, IReadOnlySet<int> named, Func<int, int?> tabOfRow)
{
    private readonly Dictionary<int, int> tabOfFirstRow = [];

    /// <summary>The tab last shown, or null when it isn't known.</summary>
    public int? Current { get; private set; }

    /// <summary>Forgets the tabs seen, as on a new visit, when the rows may have changed.</summary>
    public void Reset()
    {
        tabOfFirstRow.Clear();
        Current = null;
    }

    /// <summary>The tab showing <paramref name="rows"/> after an opening or a switch, or null when it isn't known.</summary>
    public int? Showing(IReadOnlyList<int> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var tab = rows.Select(tabOfRow).FirstOrDefault(found => found is not null);
        if (tab is null && rows.Count > 0)
        {
            if (tabOfFirstRow.TryGetValue(rows[0], out var seen))
            {
                tab = seen;
            }
            else if (Current is { } from)
            {
                var next = new[] { (from + 1) % count, (from + count - 1) % count }
                    .Distinct()
                    .Where(candidate => !named.Contains(candidate) && !tabOfFirstRow.ContainsValue(candidate))
                    .ToList();
                tab = next.Count == 1 ? next[0] : null;
            }
            if (tab is { } found)
            {
                tabOfFirstRow[rows[0]] = found;
            }
        }
        Current = tab;
        return tab;
    }
}
