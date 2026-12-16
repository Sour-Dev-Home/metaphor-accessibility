namespace Metaphor.Core.Input;

/// <summary>What is held on each pad and the keyboard, for a screen of the mod's own that keeps the game's input while
/// it is open (<see cref="IInputBlock"/>): which of a read's buttons and keys went down on it, and which were held as the
/// screen closed, kept until each is let go so the game never sees half a press (#754). The settings menu, the
/// first-launch setup and the key list (#2074) keep input through it. A kept button is kept on every pad, as Steam
/// Input's second pad can mirror the first (#225), and is let go once no pad holds it; a pad that goes away holds
/// nothing, so its last buttons can't keep the controls from the player for good. Not thread-safe: its owner locks
/// around it.</summary>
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
        padKept &= HeldOnAnyPad();
        return down;
    }

    /// <summary>Takes a read of <paramref name="pad"/> the game reports as not made, as an unplugged pad's is: it holds
    /// nothing now.</summary>
    public void Gone(int pad)
    {
        if (padsBefore.Remove(pad))
        {
            padKept &= HeldOnAnyPad();
        }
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

    /// <summary>Keeps everything held at the last read of each pad and of the keyboard until each is let go.</summary>
    public void KeepAll()
    {
        padKept = HeldOnAnyPad();
        keysKept.UnionWith(keysBefore);
    }

    /// <summary>Keeps nothing any more.</summary>
    public void LetGo()
    {
        padKept = 0;
        keysKept.Clear();
    }

    /// <summary>The buttons to hand on: <paramref name="buttons"/> without those kept.</summary>
    public int Hand(int buttons) => buttons & ~padKept;

    /// <summary>The keys to hand on: <paramref name="keys"/> without those kept, or itself when none is.</summary>
    public IReadOnlyList<int> Hand(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return keysKept.Count == 0 ? keys : [.. keys.Where(key => !keysKept.Contains(key))];
    }

    private int HeldOnAnyPad() => padsBefore.Values.Aggregate(0, (held, buttons) => held | buttons);
}
