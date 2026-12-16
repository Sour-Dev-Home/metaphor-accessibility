using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>What the quest list fetched for one row besides its name (#194): the serial of its state ("Accepted"), of
/// its type ("Investigation") and of "No Deadline", the last null for a row that has none fetched.</summary>
internal sealed record QuestRowFacts(int State, int Type, int? NoDeadline);

/// <summary>Ties the state, type and "No Deadline" the quest list fetches to the row they follow (#194). On build
/// 548ddc95 the list's view fetches, per row and in row order, the name (flags 9), the state (flags 7), the type (flags 9)
/// and, for a row without a deadline, "No Deadline" (flags 7), before the next row's name: four rows in the 2026-12-15
/// session's mark 11, and the same grouping behind the names on other tabs in the 2026-11-23 evening log. The game text
/// is by label, not serial: <c>System_QUEST_13</c> to <c>_17</c> are states, <c>_07</c> to <c>_12</c> and <c>_20</c>
/// types, <c>System_Quest_list_15</c> "No Deadline"; only <c>_14</c>, <c>_16</c> and the "No Deadline" label were seen in a row, the rest of each set is <c>[NEEDS VERIFICATION]</c> (docs/findings/quest-message-serials-static.md). The grouping was
/// seen on one opening of four rows with one state, so a row is told only when the whole view fits it: every row of the
/// list is in the batch, each with exactly one state and one type and at most one "No Deadline". Anything else, a missing
/// fetch, a count that differs, a scrolled view, says the names alone. Safe to use from several threads.</summary>
internal sealed class QuestRowGroups(MessageSerials serials, string listClass)
{
    private static readonly HashSet<string> States =
        ["System_QUEST_13", "System_QUEST_14", "System_QUEST_15", "System_QUEST_16", "System_QUEST_17"];

    private static readonly HashSet<string> Types =
    [
        "System_QUEST_07", "System_QUEST_08", "System_QUEST_09", "System_QUEST_10", "System_QUEST_11", "System_QUEST_12",
        "System_QUEST_20",
    ];

    private const string NoDeadlineLabel = "System_Quest_list_15";

    private readonly Lock gate = new();
    private readonly List<Group> batch = [];
    private Dictionary<int, QuestRowFacts> accepted = [];
    private Group? current;
    private bool open = true;

    /// <summary>A row's name was fetched: its group starts.</summary>
    public void Name(int serial)
    {
        lock (gate)
        {
            if (open)
            {
                batch.Clear();
                open = false;
            }
            current = new Group(serial);
            batch.Add(current);
        }
    }

    /// <summary>A fetch of another message: it belongs to the row whose name came last, if one is still open.</summary>
    public void Fetched(int serial, int flags)
    {
        lock (gate)
        {
            if (current is null || serials.FindBySerial(serial)?.Label is not { } label)
            {
                return;
            }
            if (flags == QuestFocus.StateFlags && States.Contains(label))
            {
                current.States.Add(serial);
            }
            else if (flags == QuestFocus.RowNameFlags && Types.Contains(label))
            {
                current.Types.Add(serial);
            }
            else if (flags == QuestFocus.StateFlags && label == NoDeadlineLabel)
            {
                current.NoDeadlines.Add(serial);
            }
        }
    }

    /// <summary>Ends the open row's group, as any fetch that isn't a row's (an opened quest's name) does.</summary>
    public void Detach()
    {
        lock (gate)
        {
            current = null;
        }
    }

    /// <summary>Takes a cursor input of any screen: it ends the open group and starts the next batch; a settled one on
    /// the list takes the batch fetched since the last input as the list's rows, or forgets them when it doesn't fit.
    /// </summary>
    public void Cursor(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            var hadBatch = !open && batch.Count > 0;
            open = true;
            current = null;
            if (!string.Equals(input.ScreenClass, listClass, StringComparison.Ordinal) || input.IsMove || !hadBatch)
            {
                return;
            }
            accepted = Fits(input.Count) ? batch.ToDictionary(
                group => group.Name, group => new QuestRowFacts(
                    group.States[0], group.Types[0], group.NoDeadlines.Count == 1 ? group.NoDeadlines[0] : null)) : [];
        }
    }

    /// <summary>What the list fetched for the row named by <paramref name="name"/>, or null when it isn't known.</summary>
    public QuestRowFacts? Of(int name)
    {
        lock (gate)
        {
            return accepted.GetValueOrDefault(name);
        }
    }

    private bool Fits(int? count) =>
        count == batch.Count
        && batch.Select(group => group.Name).Distinct().Count() == batch.Count
        && batch.All(group => group.States.Count == 1 && group.Types.Count == 1 && group.NoDeadlines.Count <= 1);

    private sealed class Group(int name)
    {
        public int Name { get; } = name;

        public List<int> States { get; } = [];

        public List<int> Types { get; } = [];

        public List<int> NoDeadlines { get; } = [];
    }
}
