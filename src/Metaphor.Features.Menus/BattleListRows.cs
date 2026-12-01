using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>Which name serial is each row of a battle list (#247, #737): the rows kept from the names the game fetched,
/// and the names fetched since the last focus, waiting for the next focus to place them. It owns the placing rules the
/// <see cref="BattleListFocus"/> doc describes; the focus owns the screen, the clock, the descriptions and the speech.
/// Not thread-safe: <see cref="BattleListFocus"/> calls it under its gate.</summary>
internal sealed class BattleListRows(Func<bool> viewsOn)
{
    // The most rows kept: the longest list taken as a count (ScreenEvent.LongestList).
    private const int MaxRows = ScreenEvent.LongestList;

    // Each row's name serial by the row's place in the whole list, from 0.
    private readonly Dictionary<int, int> rows = [];
    // Names fetched since the last focus once the first page's run is over, for the next focus to place.
    private readonly List<int> pending = [];
    // Where each fetch burst begins in pending (#737).
    private readonly List<int> bursts = [];
    // How many names the first page's run fetched: the view's rows, once the list is longer (#737).
    private int pageSize;
    // Where the names fetched after the last gap begin in pending: those before came from something else, such as the
    // Analyze screen (#920), when the list is entered.
    private int sinceGap;
    // While the first page's run is open, each name fetched is the next row; a focus move ends it.
    private bool runOpen;
    // Whether the pending names began after a gap: a fresh page, or a scroll's fetch.
    private bool pendingAfterGap;
    // Steps, so a Left can tell whether the rows were fetched for the visit it ends or after it.
    private long step;
    private long runStep;
    private long focusStep;

    /// <summary>How many rows are known.</summary>
    public int Count => rows.Count;

    /// <summary>Whether no row is known and no name waits to be placed.</summary>
    public bool IsEmpty => rows.Count == 0 && pending.Count == 0;

    /// <summary>Whether names fetched since the last focus wait to be placed.</summary>
    public bool HasPending => pending.Count > 0;

    /// <summary>Whether a focus came after the rows were last started: the rows were fetched for a visit that has
    /// since had a focus.</summary>
    public bool FocusedSinceRun => focusStep > runStep;

    /// <summary>The name serial of the row at <paramref name="index"/>, if known.</summary>
    public bool TryGet(int index, out int serial) => rows.TryGetValue(index, out serial);

    /// <summary>Notes that a focus was spoken or is now said, for <see cref="FocusedSinceRun"/>.</summary>
    public void MarkFocused() => focusStep = ++step;

    /// <summary>Forgets every row and every waiting name.</summary>
    public void Forget()
    {
        rows.Clear();
        ClearPending();
        runOpen = false;
    }

    /// <summary>Starts the rows afresh from the names fetched since the last gap, for a list just entered.</summary>
    public void StartRunSinceGap() => StartRun(pending.Skip(sinceGap));

    /// <summary>Starts the rows afresh from every name waiting, for a tab's switch.</summary>
    public void StartRunFromPending() => StartRun(pending);

    /// <summary>Takes a name the game fetched: as the next row while the first page's run is open, else to wait for the
    /// next focus. <paramref name="gap"/> is whether it came after a pause in the list's activity,
    /// <paramref name="newBurst"/> whether it began a new fetch burst.</summary>
    public void Fetched(int serial, bool gap, bool newBurst)
    {
        if (IsEmpty)
        {
            StartRun([serial]);
        }
        // A run a focus has already spoken takes no later burst: that is a move's fetch, such as a wrap's view
        // fetched within the run gap of a tab's first page (#737).
        else if (runOpen && !gap && pending.Count == 0 && !(newBurst && focusStep > runStep && viewsOn()))
        {
            if (rows.Count < MaxRows && !rows.ContainsValue(serial))
            {
                rows[rows.Count] = serial;
            }
        }
        else
        {
            Hold(serial, gap, newBurst);
        }
    }

    // Keeps a name for the next focus to place.
    private void Hold(int serial, bool gap, bool newBurst)
    {
        if (pending.Count == 0)
        {
            pendingAfterGap = gap;
        }
        else if (gap)
        {
            sinceGap = pending.Count;
        }
        if (pending.Count >= MaxRows)
        {
            return;
        }
        if (pending.Count == 0 || newBurst)
        {
            bursts.Add(pending.Count);
        }
        pending.Add(serial);
    }

    // Takes names, in the order fetched, as the rows from the top, and keeps the run open for more.
    private void StartRun(IEnumerable<int> names)
    {
        var fresh = names.Distinct().Take(MaxRows).ToList();
        rows.Clear();
        ClearPending();
        foreach (var name in fresh)
        {
            rows[rows.Count] = name;
        }
        runOpen = true;
        runStep = ++step;
    }

    private void ClearPending()
    {
        pending.Clear();
        bursts.Clear();
        sinceGap = 0;
    }

    /// <summary>Places the names fetched since the last focus, for this focus. A move by one row takes the row it
    /// scrolled in from them, unless another row has that name; a page fetched afresh (on entering, or after a gap or on
    /// a list of another length with the focus on the top row, as on another tab or a wrap to the top) starts the rows
    /// over; any other jump to a list of another length forgets them. Returns whether it forgot them.</summary>
    public bool Place(ScreenEvent focus, ScreenEvent? lastFocus)
    {
        var moved = focus.Change == ScreenChange.FocusMoved;
        var otherLength = moved && lastFocus is { } before && focus.Count != before.Count;
        var byOne = moved && !otherLength && lastFocus is { } last && Math.Abs(focus.Index - last.Index) == 1;
        if (moved && runOpen)
        {
            runOpen = false;
            pageSize = rows.Count;
        }
        if (TryRestart(focus, byOne, otherLength))
        {
            return false;
        }
        if (otherLength)
        {
            Forget();
            return true;
        }
        if (moved && viewsOn())
        {
            PlaceView(focus, byOne, fromTop: lastFocus is { Index: 0 });
        }
        if (byOne)
        {
            ScrollIn(focus, lastFocus!);
        }
        ClearPending();
        return false;
    }

    // Starts the rows over when the names waiting are a page fetched afresh.
    private bool TryRestart(ScreenEvent focus, bool byOne, bool otherLength)
    {
        if (pending.Count == 0)
        {
            return false;
        }
        if (focus.Change == ScreenChange.Entered)
        {
            // The list fetches its names just before its cursor settles: only those after the last gap are its own.
            StartRunSinceGap();
            return true;
        }
        if (!byOne && focus.Index == 0 && (pendingAfterGap || otherLength))
        {
            StartRun(pending);
            return true;
        }
        if (otherLength && pendingAfterGap && viewsOn())
        {
            AnotherTab(focus);
            return true;
        }
        return false;
    }

    // The row a move by one scrolled in is the last name fetched going down, the first going up.
    private void ScrollIn(ScreenEvent focus, ScreenEvent lastFocus)
    {
        if (pending.Count == 0 || rows.ContainsKey(focus.Index))
        {
            return;
        }
        var down = focus.Index > lastFocus.Index;
        var brought = down ? pending[^1] : pending[0];
        if (!rows.ContainsValue(brought) && Matches(focus.Index, down))
        {
            rows[focus.Index] = brought;
        }
    }

    // A move on another tab whose own switch the game reported no focus for, as its cursor stayed on the top row with
    // only the count changed (#737: the HP recovery tab of 2026-11-23). The first burst fetched after the gap is the
    // tab's first page, its rows from the top; the last burst, if another, is this move's fetch, placed as a view
    // fetched from the top row.
    private void AnotherTab(ScreenEvent focus)
    {
        var pageEnd = bursts.Count > 1 ? bursts[1] : pending.Count;
        var moveFetch = bursts.Count > 1 ? pending.Skip(bursts[^1]).ToList() : [];
        StartRun(pending.Take(pageEnd));
        runOpen = false;
        pageSize = rows.Count;
        pending.AddRange(moveFetch);
        PlaceView(focus, byOne: false, fromTop: true);
        ClearPending();
    }

    // Names a view fetched again (#737): as many names as the first page, taken as that many rows in a row, in list
    // order (by ear on 2026-11-22, the 14- and 40-item tabs; a partial fetch can skip rows, so only a whole view is
    // placed). It lines up by the rows it holds that are already known, all at one offset; holding none, after a jump to
    // the last row (a wrap up), it ends there. A wrap up from the top row of a list shorter than two views fetches only
    // the rows it brings into view, none known (the 11-item tab of 2026-11-23,
    // docs/raw-sources/battle-item-tabs-wrap-log-2026-11-23.md): exactly that many names end at the last row. A view
    // that would put a name on another known row, or out of the list, names nothing.
    private void PlaceView(ScreenEvent focus, bool byOne, bool fromTop)
    {
        if (!IsWholeView(focus, byOne, fromTop) || focus.Total is not { } total
            || ViewStart(focus, byOne, total) is not { } first || ViewConflicts(first))
        {
            return;
        }
        for (var at = 0; at < pending.Count; at++)
        {
            rows[first + at] = pending[at];
        }
    }

    // Whether the names waiting are a whole view, or the rows a wrap up brought in, with none already a known row.
    private bool IsWholeView(ScreenEvent focus, bool byOne, bool fromTop)
    {
        if (pageSize < 2 || pending.Distinct().Count() != pending.Count || focus.Total is not { } total)
        {
            return false;
        }
        var brought = fromTop && !byOne && focus.Index == total - 1 && total > pageSize
            && pending.Count == Math.Min(pageSize, total - pageSize);
        if (pending.Count == pageSize)
        {
            return true;
        }
        return brought && !pending.Any(rows.ContainsValue);
    }

    // The row the view's first name is, by the rows it holds that are known, or by ending at the last row; null when
    // those disagree or it would run out of the list.
    private int? ViewStart(ScreenEvent focus, bool byOne, int total)
    {
        int? offset = null;
        for (var at = 0; at < pending.Count; at++)
        {
            var known = KnownRow(pending[at]);
            if (known < 0)
            {
                continue;
            }
            if (offset is { } other && other != known - at)
            {
                return null;
            }
            offset = known - at;
        }
        if (offset is null && !byOne && focus.Index == total - 1)
        {
            offset = total - pending.Count;
        }
        return offset is { } first && first >= 0 && first + pending.Count <= total ? first : null;
    }

    // Whether the view would put a name on a row that holds another.
    private bool ViewConflicts(int first)
    {
        for (var at = 0; at < pending.Count; at++)
        {
            if (rows.TryGetValue(first + at, out var held) && held != pending[at])
            {
                return true;
            }
        }
        return false;
    }

    // The row whose name serial this is, or -1.
    private int KnownRow(int name) => rows.FirstOrDefault(row => row.Value == name, new KeyValuePair<int, int>(-1, 0)).Key;

    // Whether the names fetched can be matched to the focused row (#737). One name fetched is the row scrolled in. When
    // the game fetched several, as on re-fetching the whole view after a wrap, the row brought in is the last going down
    // and the first going up only if the other names are rows already known lying on the side they should (above the
    // row going down, below it going up), and at least one is known; otherwise the first or last fetched may be the
    // view's top or bottom, not the focused row, and it is left unsaid.
    private bool Matches(int focusIndex, bool down)
    {
        if (pending.Count == 1)
        {
            return true;
        }
        var others = down ? pending.Take(pending.Count - 1) : pending.Skip(1);
        var known = 0;
        foreach (var name in others)
        {
            var at = KnownRow(name);
            if (at < 0)
            {
                continue;
            }
            if (down ? at >= focusIndex : at <= focusIndex)
            {
                return false;
            }
            known++;
        }
        return known > 0;
    }
}
