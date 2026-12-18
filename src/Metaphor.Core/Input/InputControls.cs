namespace Metaphor.Core.Input;

/// <summary>The game state the input frame asks about on each read (#301), which the hook layer reads from the globals
/// the loader locates (#300).</summary>
public interface IGameInputState
{
    /// <summary>The message the dialogue window holds: non-zero while a line or a choice is up, 0 when it's closed, null
    /// when it's unknown or couldn't be read (#232).</summary>
    long? DialogueWindow();

    /// <summary>Whether the game has its menus open; false when it's unknown or couldn't be read (#268).</summary>
    bool MenusOpen();
}

/// <summary>Controls that take each pad and keyboard read, act on a press, and say what to hand on.</summary>
public interface IInputControls
{
    /// <summary>Takes one read of <paramref name="pad"/>'s buttons that the game reports as made or not (#225), and
    /// returns the buttons to hand on.</summary>
    int Pad(int pad, int buttons, bool made);

    /// <summary>Takes one read of the keys held down, and returns the keys to hand on.</summary>
    IReadOnlyList<int> Keys(IReadOnlyList<int> keys);
}

/// <summary>Two input controls as one (#631): each read goes to the first, and what it hands on to the second.</summary>
public sealed class ChainedControls(IInputControls first, IInputControls second) : IInputControls
{
    public int Pad(int pad, int buttons, bool made) => second.Pad(pad, first.Pad(pad, buttons, made), made);

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => second.Keys(first.Keys(keys));
}

/// <summary>Input controls that act only while the dialogue window holds a message, so take each read of it.</summary>
public interface IWindowInputControls : IInputControls
{
    /// <summary>One read of the message the dialogue window holds, as <see cref="IGameInputState.DialogueWindow"/>.
    /// </summary>
    void WindowRead(long? currentMessage);
}

/// <summary>Watches each keyboard read without changing it, such as the name entry's Enter hint (#585).</summary>
public interface IKeyWatcher
{
    /// <summary>Takes one read of the keys held down, as the game read them.</summary>
    void Keys(IReadOnlyList<int> keys);
}

/// <summary>A key watcher as controls (#1565): it hears each keyboard read that reaches the controls and hands on every
/// read unchanged, so a feature module can watch keys without a hook of its own.</summary>
public sealed class WatchedKeys(IKeyWatcher watcher) : IInputControls
{
    /// <summary>The watcher each read goes to.</summary>
    public IKeyWatcher Watcher => watcher;

    public int Pad(int pad, int buttons, bool made) => buttons;

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        watcher.Keys(keys);
        return keys;
    }
}

/// <summary>Watches each pad read without changing it, such as the settings confirm questions (#562).</summary>
public interface IPadWatcher
{
    /// <summary>Takes one read of <paramref name="pad"/>'s buttons as the game read them, made or not (#225).</summary>
    void Pad(int pad, int buttons, bool made);
}

/// <summary>Hands each pad read to several watchers in order, since the hook takes one (#218: the settings confirm
/// questions and the Status page).</summary>
public sealed class PadWatchers(params IPadWatcher[] watchers) : IPadWatcher
{
    public void Pad(int pad, int buttons, bool made)
    {
        foreach (var watcher in watchers)
        {
            watcher.Pad(pad, buttons, made);
        }
    }
}

/// <summary>What keeps every read from the game (#754): the settings menu while it is open, and the keys or buttons
/// that closed it until they are let go. Asked after the controls have taken the read, so the read that opens the menu
/// is already kept.</summary>
public interface IInputBlock
{
    /// <summary>Whether the game gets no pad buttons.</summary>
    bool BlocksPad { get; }

    /// <summary>Whether the game gets no keys.</summary>
    bool BlocksKeys { get; }

    /// <summary>Whether the game's window gets no mouse button presses (#2160: a held movie); no unless a block says so.
    /// </summary>
    bool BlocksMouse => false;

    /// <summary>The game's window lost the keyboard focus (#2074): a block that shouldn't outlast it ends. Called on the
    /// window's thread, so it only takes a note and never waits.</summary>
    void WindowLeft()
    {
    }

    /// <summary>The keyboard read the controls get next is one the game reports as not made (#2074), so a key missing
    /// from it wasn't let go.</summary>
    void KeysUnread()
    {
    }
}

/// <summary>The blocks features add as they register (#2160: a held movie), asked live, so the block the menus provide
/// can take them in before the later modules have added theirs. Keeps reads from the game while any of them does.
/// </summary>
public sealed class AddedInputBlocks : IInputBlock
{
    private readonly List<IInputBlock> blocks = [];

    /// <summary>The blocks added, in order.</summary>
    public IReadOnlyList<IInputBlock> Blocks => blocks;

    /// <summary>Adds a block; done while the features register, before any input read.</summary>
    public void Add(IInputBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        blocks.Add(block);
    }

    public bool BlocksPad => blocks.Exists(block => block.BlocksPad);

    public bool BlocksKeys => blocks.Exists(block => block.BlocksKeys);

    public bool BlocksMouse => blocks.Exists(block => block.BlocksMouse);

    public void WindowLeft() => blocks.ForEach(block => block.WindowLeft());

    public void KeysUnread() => blocks.ForEach(block => block.KeysUnread());
}
