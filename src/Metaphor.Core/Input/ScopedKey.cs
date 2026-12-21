namespace Metaphor.Core.Input;

/// <summary>A key that acts only in a scope, such as a battle (#631; the battle's own copy until #722):
/// <paramref name="button"/> on a pad or <paramref name="key"/> on the keyboard (each read on every input, 0 for unbound,
/// #661), pressed alone (<see cref="BindingMatch.Alone"/>), calls <paramref name="pressed"/> and is hidden from the game.
/// Outside the scope it reaches the game. Any other read, a chord with it included, reaches it unchanged. A press is a
/// <see cref="KeyPress"/> edge on any pad or the keyboard; whether the scope is on (<paramref name="inScope"/>) is asked
/// once, at that edge, and holds until every source lets go. Safe to call from any of the game's threads;
/// <paramref name="pressed"/> runs outside its lock. On a pad, <paramref name="hide"/> names the buttons hidden while it's
/// held, every one when null: a chord hides only its last button, so the game never sees the held one let go
/// (#767).</summary>
public sealed class ScopedKey(
    Func<int> button, Func<int> key, Func<bool> inScope, Action pressed, Func<int>? hide = null) : IInputControls
{
    private readonly Lock gate = new();
    private readonly KeyPress press = new(BindingMatch.Alone);
    private bool scoped;

    /// <summary>The key's second binding (#2407, <see cref="SecondKey"/>), read on every keyboard read; 0 for none.
    /// </summary>
    public Func<int> Second { get; init; } = () => 0;

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        return Read(pad, press.Holds(buttons, button())) ? buttons & ~(hide?.Invoke() ?? ~0) : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return Read(KeyPress.KeyboardSource, press.Holds(keys, SecondKey.Of(keys, key(), Second()))) ? [] : keys;
    }

    // Whether this read is the key held in the scope, so hidden from the game.
    private bool Read(int source, bool held)
    {
        bool fire;
        bool hidden;
        lock (gate)
        {
            fire = press.Update(source, held);
            if (fire)
            {
                scoped = inScope();
            }
            else if (!press.Held)
            {
                scoped = false;
            }
            fire &= scoped;
            hidden = held && scoped;
        }
        if (fire)
        {
            pressed();
        }
        return hidden;
    }
}
