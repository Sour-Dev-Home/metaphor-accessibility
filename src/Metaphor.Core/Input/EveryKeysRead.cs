namespace Metaphor.Core.Input;

/// <summary>Calls <paramref name="read"/> on each keys read, handing every read on unchanged: for a dev-mode
/// log that polls the game and takes no key, such as the field trail (#652).</summary>
public sealed class EveryKeysRead(Action read) : IInputControls
{
    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <inheritdoc/>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        read();
        return keys;
    }
}
