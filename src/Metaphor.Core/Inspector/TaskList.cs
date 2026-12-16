namespace Metaphor.Core.Inspector;

/// <summary>A task the game is running: where it is, the number the engine gave it when it started, by
/// which a new task under an old name is told apart, and its name, cleaned for one line of ASCII.</summary>
public sealed record GameTask(long Address, long Uid, string Name);

/// <summary>Reads the engine's lists of running tasks (#2058), by memory reads only: the tasks being updated each frame,
/// from the pointer at <paramref name="updating"/> on, then those waiting to start, from the pointer 0x10 before it, as
/// the game's own find-by-name (<c>0x1070220</c>, <c>.ecode</c>) walks them. Game build 548ddc95… (Steam build 18330018);
/// docs/findings/engine-task-list-static.md. The task's layout was first described by OpenGFD (rirurin/opengfd,
/// LGPL-3.0, commit 16773940, opengfd/src/kernel/task.rs), and the idea of finding screens by it is Unseen Desire's
/// (AquaRose7/unseen-desire, GPL-3.0, commit a849efc9, p5r.accessibility/Native/TaskRegistry.cs); no code from either is
/// used (CREDITS.md).
/// <para>The game changes the lists while this reads them, and its lock can't be taken without writing. So nothing read
/// is trusted: a copy fails instead of faulting, each task must link back to the one before it, and a list counts only
/// when two walks in a row read the same tasks.</para></summary>
public sealed class TaskList(MemoryText.ReadAddress read, long updating)
{
    /// <summary>The most tasks a walk follows.</summary>
    public const int MaxTasks = 1024;

    /// <summary>The most characters of a name; a longer one ends in <c>...</c>.</summary>
    public const int MaxNameLength = 64;

    /// <summary>How many walks one <see cref="Read"/> makes before it gives up.</summary>
    public const int MaxWalks = 8;

    private const int WaitingBeforeUpdating = 0x10;
    private const int TaskBytes = 0xb8;
    private const int State = 0x0;
    private const int NamePointer = 0x18;
    private const int WaitingNext = 0x68;
    private const int WaitingBack = 0x70;
    private const int UpdatingNext = 0x78;
    private const int UpdatingBack = 0x80;
    private const int Uid = 0xb0;

    /// <summary>The running tasks, or null and why not.</summary>
    public (IReadOnlyList<GameTask>? Tasks, string? WhyNot) Read()
    {
        List<GameTask>? before = null;
        string? whyNot = null;
        for (var walk = 0; walk < MaxWalks; walk++)
        {
            var tasks = new List<GameTask>();
            var seen = new HashSet<long>();
            whyNot = Walk(updating, UpdatingNext, UpdatingBack, tasks, seen) ??
                Walk(updating - WaitingBeforeUpdating, WaitingNext, WaitingBack, tasks, seen);
            if (whyNot is null && before is not null && tasks.SequenceEqual(before))
            {
                return (tasks, null);
            }
            before = whyNot is null ? tasks : null;
        }
        return (null, whyNot ?? "the task list kept changing; ask again");
    }

    /// <summary>Adds the tasks of one list to <paramref name="tasks"/>; why it stopped early, or null at the list's end.</summary>
    private string? Walk(long start, int next, int back, List<GameTask> tasks, HashSet<long> seen)
    {
        var pointer = new byte[sizeof(long)];
        if (!read(start, pointer))
        {
            return "the task list's start is unreadable";
        }
        var task = new byte[TaskBytes];
        var previous = 0L;
        for (var at = BitConverter.ToInt64(pointer); at != 0; at = BitConverter.ToInt64(task, next))
        {
            if (!seen.Add(at))
            {
                return $"the task list loops at 0x{at:x}";
            }
            if (tasks.Count == MaxTasks)
            {
                return $"more than {MaxTasks} tasks";
            }
            if (!read(at, task))
            {
                return $"unreadable task at 0x{at:x}";
            }
            // 1 waiting to start, 2 updating, 3 ending.
            if (BitConverter.ToInt32(task, State) is < 1 or > 3 || BitConverter.ToInt64(task, back) != previous)
            {
                return $"not a task at 0x{at:x}";
            }
            tasks.Add(new(at, BitConverter.ToInt64(task, Uid), Name(BitConverter.ToInt64(task, NamePointer))));
            previous = at;
        }
        return null;
    }

    private string Name(long address)
    {
        if (address == 0)
        {
            return "(no name)";
        }
        if (MemoryText.ReadAnsi(read, address, MaxNameLength + 1) is not { } name)
        {
            return "(unreadable name)";
        }
        // Names are quoted in the reply, so a quote in one is changed too.
        var clean = string.Concat(name.Take(MaxNameLength).Select(c => c switch { '"' => '\'', < ' ' or > '~' => '?', _ => c }));
        return name.Length > MaxNameLength ? clean + "..." : clean;
    }
}
