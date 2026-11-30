namespace Metaphor.Core.Input;

/// <summary>The one press the mod translates (#1106, ADR 0028's table): the pad's A, pressed while a name entry screen is
/// up, becomes one Enter on the next keyboard read, so a player with only a controller can confirm the name. The pad
/// read sees the press (<see cref="Pad"/>) and the keyboard read takes it (<see cref="TakeEnter"/>): once a press, never
/// again while A is held, and never without a press. A press the keyboard read doesn't take within
/// <see cref="TakeWithinMilliseconds"/>, or by then off the screen, is dropped, so a late read can't press Enter on its
/// own. Locked: the pad and keyboard reads may be on different threads.</summary>
public sealed class NameEntryEnter
{
    /// <summary>The game's own bit for A in the pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// </summary>
    public const int A = 0x4000;

    /// <summary>How long a press waits for a keyboard read: a few frames.</summary>
    public const long TakeWithinMilliseconds = 100;

    private readonly Func<bool> nameEntryUp;
    private readonly Func<bool> on;
    private readonly Func<long> milliseconds;
    private readonly HashSet<int> heldOn = [];
    private readonly Lock gate = new();
    private long? pressedAt;

    /// <summary>Translates while <paramref name="on"/> (its setting) and <paramref name="nameEntryUp"/> both say so,
    /// timed by <paramref name="milliseconds"/>.</summary>
    public NameEntryEnter(Func<bool> nameEntryUp, Func<bool> on, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(nameEntryUp);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.nameEntryUp = nameEntryUp;
        this.on = on;
        this.milliseconds = milliseconds;
    }

    /// <summary>Takes one read of <paramref name="pad"/>'s <paramref name="buttons"/> as the game gets them: A going
    /// down on a made read, on the screen, is a press. A read not made (#225) changes nothing. A read the game is
    /// <paramref name="kept"/> from (the settings menu's block, #754) is no press, but its A counts as held, so an A
    /// held through the block isn't a new press once it lifts.</summary>
    public void Pad(int pad, int buttons, bool made, bool kept = false)
    {
        if (!made)
        {
            return;
        }
        lock (gate)
        {
            if ((buttons & A) == 0)
            {
                heldOn.Remove(pad);
                return;
            }
            if (heldOn.Add(pad) && !kept && on() && nameEntryUp())
            {
                pressedAt = milliseconds();
            }
        }
    }

    /// <summary>Whether this keyboard read hands the game an Enter: true once for each press, while the screen is still
    /// up and the setting on.</summary>
    public bool TakeEnter()
    {
        lock (gate)
        {
            if (pressedAt is not { } at)
            {
                return false;
            }
            pressedAt = null;
            return milliseconds() - at <= TakeWithinMilliseconds && on() && nameEntryUp();
        }
    }
}
