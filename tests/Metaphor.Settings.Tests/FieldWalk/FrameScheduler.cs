namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Where a virtual walk's mod runs its background reads (<see cref="Composition.GameReads.Background"/>,
/// #1871): each waits in a queue until the walk runs them all between two frames, so a read the mod starts always ends
/// before the next key reaches it, however slow the machine. Thread-safe; a task waited on runs at once.</summary>
public sealed class FrameScheduler : TaskScheduler
{
    private readonly Lock gate = new();
    private readonly Queue<Task> queue = new();
    private int ran;

    /// <summary>How many tasks have run here.</summary>
    public int Ran => Volatile.Read(ref ran);

    /// <summary>Runs every queued task, and every task those queue, until none is left.</summary>
    public void RunPending()
    {
        while (Next() is { } task)
        {
            Run(task);
        }
    }

    protected override void QueueTask(Task task)
    {
        lock (gate)
        {
            queue.Enqueue(task);
        }
    }

    // A task the walk's thread waits on runs there and then; left queued, the wait would never end.
    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => Run(task);

    protected override IEnumerable<Task> GetScheduledTasks()
    {
        lock (gate)
        {
            return [.. queue];
        }
    }

    private bool Run(Task task)
    {
        var done = TryExecuteTask(task);
        if (done)
        {
            Interlocked.Increment(ref ran);
        }
        return done;
    }

    private Task? Next()
    {
        lock (gate)
        {
            return queue.TryDequeue(out var task) ? task : null;
        }
    }
}
