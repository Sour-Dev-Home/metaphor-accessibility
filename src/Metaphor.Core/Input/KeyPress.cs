namespace Metaphor.Core.Input;

/// <summary>How a binding matches what is held (#722).</summary>
public enum BindingMatch
{
    /// <summary>Every button of the binding is held, with any others, so a chord can include it; a key is among the keys
    /// held. Never when unbound, unless <see cref="KeyPress.ZeroSlotHoldsUnboundKey"/>.</summary>
    Chord,

    /// <summary>The binding is all that is held: exactly its buttons, or its key as the only key; never when unbound.
    /// The battle keys' match (#631).</summary>
    Alone,
}

/// <summary>One binding's press (#722): which sources (each pad, and the keyboard as <see cref="KeyboardSource"/>) hold
/// it now, so a press is its up-to-down edge across all of them and a second pad mirroring the first can't fire it
/// again; and how it matches what is held. The binding itself is read by its owner on each input read, so a rebinding
/// applies at once (#661). Not thread-safe: its owner locks around <see cref="Update"/>.</summary>
public sealed class KeyPress(BindingMatch match = BindingMatch.Chord)
{
    /// <summary>The source the keyboard's reads count as; pads are 0 and up.</summary>
    public const int KeyboardSource = -1;

    private readonly HashSet<int> holding = [];

    /// <summary>Whether a zero slot in the key list holds an unbound (zero) key, with <see cref="BindingMatch.Chord"/>:
    /// the menus' details key, the dialogue controls' and the field's keys have always read the key list so, and keep
    /// it (#722). False by default.</summary>
    public bool ZeroSlotHoldsUnboundKey { get; init; }

    /// <summary>Whether any source holds it now.</summary>
    public bool Held => holding.Count > 0;

    /// <summary>Whether <paramref name="buttons"/> hold <paramref name="binding"/>, by this press's match; an unbound
    /// (zero) binding never is.</summary>
    public bool Holds(int buttons, int binding) =>
        match == BindingMatch.Alone ? binding != 0 && buttons == binding : HoldsChord(buttons, binding);

    /// <summary>Whether <paramref name="keys"/> hold <paramref name="key"/>, by this press's match.</summary>
    public bool Holds(IReadOnlyList<int> keys, int key)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return match == BindingMatch.Alone
            ? key != 0 && keys.Count == 1 && keys[0] == key
            : (key != 0 || ZeroSlotHoldsUnboundKey) && keys.Contains(key);
    }

    /// <summary>Whether <paramref name="buttons"/> hold every button of <paramref name="binding"/>, with any others; an
    /// unbound (zero) binding never is. For a binding with no press of its own, such as a chord's hold buttons.</summary>
    public static bool HoldsChord(int buttons, int binding) => binding != 0 && (buttons & binding) == binding;

    /// <summary>Records whether <paramref name="source"/> holds the binding, and says whether that made it go from held
    /// nowhere to held somewhere: a press.</summary>
    public bool Update(int source, bool held)
    {
        var before = holding.Count > 0;
        if (held)
        {
            holding.Add(source);
        }
        else
        {
            holding.Remove(source);
        }
        return !before && holding.Count > 0;
    }
}
