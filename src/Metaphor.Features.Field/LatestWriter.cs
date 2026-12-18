namespace Metaphor.Features.Field;

/// <summary>Writes the newest text handed to <see cref="Save"/>, one write at a time, off the caller's thread. Texts
/// handed over while a write runs are replaced by the newest, so an older snapshot is never written after a newer one.
/// Safe to call from any thread.</summary>
public sealed class LatestWriter(Action<string> write)
{
    private readonly Lock gate = new();
    private string? latest;
    private Task idle = Task.CompletedTask;
    private bool running;

    /// <summary>Queues <paramref name="text"/> as the text to write next.</summary>
    public void Save(string text)
    {
        lock (gate)
        {
            latest = text;
            if (!running)
            {
                running = true;
                idle = Task.Run(Drain);
            }
        }
    }

    /// <summary>A task that completes once every text saved so far has been written.</summary>
    public Task WhenIdle()
    {
        lock (gate)
        {
            return idle;
        }
    }

    // Takes and clears the newest text in one lock, so a Save always sees either a running drain that will take it or
    // none, and only one drain ever runs.
    private void Drain()
    {
        try
        {
            while (true)
            {
                string text;
                lock (gate)
                {
                    if (latest is null)
                    {
                        running = false;
                        return;
                    }
                    text = latest;
                    latest = null;
                }
                write(text);
            }
        }
        catch
        {
            lock (gate)
            {
                running = false;
            }
            throw;
        }
    }
}
