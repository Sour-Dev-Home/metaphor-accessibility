namespace Metaphor.Core.Input;

/// <summary>Calls <paramref name="start"/> on the first input read, pad or keys, and never again, handing every read on
/// unchanged: a feature's read of the player's archive waits until the game reads input, so a game the hooks didn't
/// load into never reads it (#923).</summary>
public sealed class StartOnFirstInput(Func<Task> start) : IInputControls
{
    private int started;

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made)
    {
        Start();
        return buttons;
    }

    /// <inheritdoc/>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Start();
        return keys;
    }

    private void Start()
    {
        if (Volatile.Read(ref started) == 0 && Interlocked.Exchange(ref started, 1) == 0)
        {
            _ = start();
        }
    }
}
