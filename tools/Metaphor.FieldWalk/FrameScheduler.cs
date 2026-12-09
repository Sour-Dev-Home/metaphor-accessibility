namespace Metaphor.FieldWalk;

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

    /// <summary>Runs queued tasks until <paramref name="task"/> ends: the walk's way to wait. A blocking
    /// <c>Wait</c> runs a task of this scheduler's inline, but not the proxy <c>Unwrap</c> returns, whose work stays
    /// queued while the walk's thread blocks (#1880's review). Throws when the queue empties first.</summary>
    public void RunUntil(Task task)
    {
        ArgumentNullException.ThrowIfNull(task);
        while (!task.IsCompleted)
        {
            if (Next() is not { } next)
            {
                throw new InvalidOperationException("the task waited on isn't done and nothing queued here can finish it");
            }
            Run(next);
        }
    }

    protected override void QueueTask(Task task)
    {
        lock (gate)
        {
            queue.Enqueue(task);
        }
    }

    // A queued task the walk's thread waits on runs there and then; left queued, the wait would never end. Nothing else
    // runs inline: a continuation of a read that ended elsewhere waits for the next frame (#1880's review).
    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) =>
        taskWasPreviouslyQueued && Run(task);

    // Runs task with no synchronization context, as on the game's thread pool: an await in it then comes back to this
    // scheduler, not to the context of the thread that called RunPending (a test runner's).
    private bool Run(Task task)
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        bool done;
        try
        {
            done = TryExecuteTask(task);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }
        if (done)
        {
            Interlocked.Increment(ref ran);
        }
        return done;
    }

    protected override IEnumerable<Task> GetScheduledTasks()
    {
        lock (gate)
        {
            return [.. queue];
        }
    }

    private Task? Next()
    {
        lock (gate)
        {
            return queue.TryDequeue(out var task) ? task : null;
        }
    }
}
