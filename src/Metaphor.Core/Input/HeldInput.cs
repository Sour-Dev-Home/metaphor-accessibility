namespace Metaphor.Core.Input;

/// <summary>What is held on each pad and the keyboard, for a screen of the mod's own that keeps the game's input while
/// it is open (<see cref="IInputBlock"/>): which of a read's buttons and keys went down on it, and which were held as the
/// screen closed, kept until each is let go so the game never sees half a press (#754). The settings menu, the
/// first-launch setup and the key list (#2074) keep input through it. A kept button is kept on every pad, as Steam
/// Input's second pad can mirror the first (#225), and is let go once no pad holds it; a pad that goes away holds
/// nothing, so its last buttons can't keep the controls from the player for good. In the game's own short input gaps,
/// about 200 ms with no read made (docs/raw-sources/pad-read-return-session5-2026-11-17.md, build 548ddc95), what was
/// held still is, so a button held through one is no new press. Not thread-safe: its owner locks
/// around it.</summary>
public sealed class HeldInput
{
    /// <summary>How long, in milliseconds, a pad's reads must fail before it counts as gone: well past the longest gap
    /// logged, 207 ms.</summary>
    public const long GoneAfter = 1000;

    private readonly Dictionary<int, int> padsBefore = [];
    private readonly Dictionary<int, long> unreadSince = [];
    private readonly HashSet<int> keysBefore = [];
    private readonly HashSet<int> keysKept = [];
    private int padKept;
    private bool keysUnread;

    /// <summary>Whether a pad button is still kept since the screen closed.</summary>
    public bool KeepsPad => padKept != 0;

    /// <summary>Whether a key is still kept since the screen closed.</summary>
    public bool KeepsKeys => keysKept.Count > 0;

    /// <summary>Takes one made read of <paramref name="pad"/>, and returns the buttons that went down on it.</summary>
    public int Pad(int pad, int buttons)
    {
        unreadSince.Remove(pad);
        var down = buttons & ~padsBefore.GetValueOrDefault(pad);
        padsBefore[pad] = buttons;
        padKept &= HeldOnAnyPad();
        return down;
    }

    /// <summary>Takes a read of <paramref name="pad"/> the game reports as not made, at <paramref name="now"/>
    /// milliseconds. True once the pad counts as gone (<see cref="GoneAfter"/>), and from then it holds nothing; a pad
    /// never read is not gone.</summary>
    public bool Unread(int pad, long now)
    {
        if (!padsBefore.ContainsKey(pad))
        {
            return false;
        }
        if (!unreadSince.TryGetValue(pad, out var since))
        {
            unreadSince[pad] = since = now;
        }
        if (now - since < GoneAfter)
        {
            return false;
        }
        unreadSince.Remove(pad);
        padsBefore.Remove(pad);
        padKept &= HeldOnAnyPad();
        return true;
    }

    /// <summary>The next keyboard read is one the game reports as not made: it tells nothing of what is held.</summary>
    public void KeysUnread() => keysUnread = true;

    /// <summary>Takes one read of the keys held down, and returns those that went down on it, in their order.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keysUnread)
        {
            keysUnread = false;
            return [];
        }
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
