namespace Metaphor.Hooks;

/// <summary>The Key Configuration choice the menu cursor hook last saw, for the capture build's poll (#564): the game
/// runs no cursor input while it waits for a key, so only a poll sees that state. Set only in Debug builds, which log;
/// 0 until then. An address the poll reads through <see cref="ModuleMemoryReader"/> only, which fails instead of
/// faulting once the page is gone. Safe to call from several threads.</summary>
internal sealed class KeyConfigChoice
{
    private readonly Lock gate = new();
    private nint current;

    /// <summary>The choice's address, or 0 when none was seen.</summary>
    public nint Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }

        set
        {
            lock (gate)
            {
                current = value;
            }
        }
    }
}
