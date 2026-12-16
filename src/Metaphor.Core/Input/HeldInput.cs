namespace Metaphor.Core.Input;

/// <summary>What is held on each pad and the keyboard, for a screen of the mod's own that keeps the game's input while
/// it is open (<see cref="IInputBlock"/>): which of a read's buttons and keys went down on it, and which were held as the
/// screen closed, kept until each is let go so the game never sees half a press (#754). The settings menu and the
/// first-launch setup keep input through it. Not thread-safe: its owner locks around it.</summary>
public sealed class HeldInput
{
    private readonly Dictionary<int, int> padsBefore = [];
    private readonly HashSet<int> keysBefore = [];
    private readonly HashSet<int> keysKept = [];
    private int padKept;

    /// <summary>Whether a pad button is still kept since the screen closed.</summary>
    public bool KeepsPad => padKept != 0;

    /// <summary>Whether a key is still kept since the screen closed.</summary>
    public bool KeepsKeys => keysKept.Count > 0;

    /// <summary>Takes one made read of <paramref name="pad"/>, and returns the buttons that went down on it.</summary>
    public int Pad(int pad, int buttons)
    {
        var down = buttons & ~padsBefore.GetValueOrDefault(pad);
        padsBefore[pad] = buttons;
        padKept &= buttons;
        return down;
    }

    /// <summary>Takes one read of the keys held down, and returns those that went down on it, in their order.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var down = keys.Where(key => !keysBefore.Contains(key)).ToList();
        keysBefore.Clear();
        keysBefore.UnionWith(keys);
        keysKept.IntersectWith(keys);
        return down;
    }

    /// <summary>Keeps <paramref name="buttons"/> until each is let go.</summary>
    public void KeepPad(int buttons) => padKept = buttons;

    /// <summary>Keeps <paramref name="keys"/> until each is let go.</summary>
    public void KeepKeys(IReadOnlyList<int> keys) => keysKept.UnionWith(keys);

    /// <summary>The buttons to hand on: <paramref name="buttons"/> without those kept.</summary>
    public int Hand(int buttons) => buttons & ~padKept;

    /// <summary>The keys to hand on: <paramref name="keys"/> without those kept, or itself when none is.</summary>
    public IReadOnlyList<int> Hand(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return keysKept.Count == 0 ? keys : [.. keys.Where(key => !keysKept.Contains(key))];
    }
}
