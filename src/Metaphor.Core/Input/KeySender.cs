namespace Metaphor.Core.Input;

/// <summary>A control that sends the game keys of its own on a keyboard read (#1502): auto-walk's movement keys while no
/// controller is read. <see cref="InputFrame.Keys"/> asks it after every control has taken the read, and adds what it
/// sends to the keys the game gets, in the game's own key list (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
/// </summary>
public interface IKeySender
{
    /// <summary>The keys to add to a read whose keys the player <paramref name="held"/>, as the game read them; empty
    /// for none.</summary>
    IReadOnlyList<int> Sent(IReadOnlyList<int> held);
}
