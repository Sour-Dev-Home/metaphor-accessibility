namespace Metaphor.Core.Input;

/// <summary>The one press the mod translates (#1106, ADR 0028's table): the pad's A, pressed while a name entry screen is
/// up, becomes one Enter press on the keyboard reads, so a player with only a controller can confirm the name. The pad
/// read sees the press (<see cref="Pad"/>) and the keyboard reads take it (<see cref="TakeEnter"/>): Enter held over
/// <see cref="HoldReads"/> reads, as a real press is, then let go; once a press, never again while A is held, and never
/// without a press. A press the keyboard read doesn't take within <see cref="TakeWithinMilliseconds"/>, or by then off
/// the screen, is dropped, so a late read can't press Enter on its own. The hold ends early on the first read that is
/// off the screen, with the setting off, kept from the game, or past <see cref="HoldWithinMilliseconds"/>. The read after
/// a hold's last always lets Enter go, and a press made during a hold or on that read is dropped, so two presses never
/// run together into one long one. Locked: the pad and keyboard reads may be on different threads.</summary>
public sealed class NameEntryEnter
{
    /// <summary>The game's own bit for A in the pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// </summary>
    public const int A = 0x4000;

    /// <summary>How long a press waits for a keyboard read: a few frames.</summary>
    public const long TakeWithinMilliseconds = 100;

    /// <summary>How many keyboard reads the Enter is held for: the shortest real Enter press the name entry took, while
    /// an Enter on one read alone was ignored (docs/findings/name-entry-enter-held-over-reads.md).</summary>
    public const int HoldReads = 22;

    /// <summary>The longest a hold lasts, however few reads came: about five times the 93 ms a real press's
    /// <see cref="HoldReads"/> reads took (the same finding), room for reads as slow as one a frame at 60 frames a
    /// second, so only reads that stall end the hold early rather than holding Enter on.</summary>
    public const long HoldWithinMilliseconds = 500;

    private readonly Func<bool> nameEntryUp;
    private readonly Func<bool> on;
    private readonly Func<long> milliseconds;
    private readonly HashSet<int> heldOn = [];
    private readonly Lock gate = new();
    private long? pressedAt;
    private long holdStartedAt;
    private int holdLeft;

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

    /// <summary>Whether this keyboard read hands the game an Enter: true on each read of a press's hold, while the
    /// screen is still up and the setting on. A read that doesn't <paramref name="reach"/> the game (not made, or kept
    /// by the block) gets none, and ends the hold or drops the press waiting for it.</summary>
    public bool TakeEnter(bool reach = true)
    {
        lock (gate)
        {
            if (holdLeft > 0)
            {
                // A press during the hold, or on its release read, would run on from it as one long press.
                pressedAt = null;
                return Hold(reach);
            }
            if (pressedAt is not { } at)
            {
                return false;
            }
            pressedAt = null;
            var now = milliseconds();
            if (now - at > TakeWithinMilliseconds)
            {
                return false;
            }
            holdStartedAt = now;
            // The held reads and the release read after them.
            holdLeft = HoldReads + 1;
            return Hold(reach);
        }
    }

    // One read of the hold, under the gate: Enter while every condition still holds and the release read isn't yet
    // due, else the hold ends here.
    private bool Hold(bool reach)
    {
        if (!reach || milliseconds() - holdStartedAt > HoldWithinMilliseconds || !on() || !nameEntryUp())
        {
            holdLeft = 0;
            return false;
        }
        holdLeft--;
        return holdLeft > 0;
    }
}
