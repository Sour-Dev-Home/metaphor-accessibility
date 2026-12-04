using System.Numerics;

namespace Metaphor.Core.Input;

/// <summary>Counts the player's presses for the speech timing log (#1462), so a report can show where speech falls
/// behind a fast player: each read tells <paramref name="pressed"/> how many buttons or keys went down since the read
/// before, never which. A pad read the game reports as not made is skipped, as <c>PadSpeechStop</c> does (#225). Every
/// read is handed on unchanged. Thread-safe.</summary>
/// <param name="pressed">Told the number of new presses in a read, when there are any.</param>
public sealed class PressCounter(Action<int> pressed) : IInputControls
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> padsBefore = [];
    private HashSet<int> keysBefore = [];

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        int down;
        lock (gate)
        {
            down = buttons & ~padsBefore.GetValueOrDefault(pad);
            padsBefore[pad] = buttons;
        }
        Tell(BitOperations.PopCount((uint)down));
        return buttons;
    }

    /// <inheritdoc/>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        int down;
        lock (gate)
        {
            if (keys.Count == 0 && keysBefore.Count == 0)
            {
                return keys; // Most reads: nothing held, nothing to keep.
            }
            var now = keys.ToHashSet();
            down = now.Count(key => !keysBefore.Contains(key));
            keysBefore = now;
        }
        Tell(down);
        return keys;
    }

    private void Tell(int count)
    {
        if (count > 0)
        {
            pressed(count);
        }
    }
}
