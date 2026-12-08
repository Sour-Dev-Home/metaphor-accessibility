using System.Numerics;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>The player's own pad chords at work (#1188): taken ahead of every other control, a held chord of an action
/// whose feature is on is handed on as the action's own pad binding, so each control reads it as it reads that binding,
/// with no change of its own. Its buttons are taken from the game once the whole chord is held, each until let go, so
/// the last one let go is no press of the game's; the first one pressed still reaches the game as it goes down, which
/// the clash question in F2 says. The action's own binding, never taken, keeps working. An action with no pad binding gets its key on the next keyboard
/// read instead, as if pressed. The widest chord held wins. Nothing changes while <paramref name="paused"/> says so (the
/// settings menu is open, so a chord can be captured there) or for a read the game reports as not made. A chord works
/// only where its action does (#1754): with <paramref name="where"/> given, an action's chord is handed on only while
/// <paramref name="where"/> overlaps its places, so a battle action's chord of LB+Y no longer takes the field's walk
/// chord; given none, or <see cref="KeyPlaces.None"/>, every chord works everywhere.</summary>
public sealed class PadChordAliases(
    Func<IReadOnlyList<KeyEntry>> entries, Func<ModSettings> settings, Func<bool> paused,
    Func<KeyPlaces>? where = null) : IInputControls
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> keysHeld = [];
    private readonly Dictionary<int, int> keptButtons = [];
    private IReadOnlyList<KeyEntry>? listed;
    private int listedCount = -1;
    private IReadOnlyList<PadChordAction> actions = [];

    public int Pad(int pad, int buttons, bool made)
    {
        lock (gate)
        {
            // A key-only action's key is held only while a made read holds its chord.
            keysHeld.Remove(pad);
            if (!made)
            {
                return buttons;
            }
            // A chord's buttons stay taken until each is let go, so the one let go last isn't a press of the game's.
            var kept = keptButtons.GetValueOrDefault(pad) & buttons;
            keptButtons[pad] = kept;
            if (paused())
            {
                return buttons;
            }
            var now = settings();
            var (action, chord) = Widest(buttons, now);
            if (action is null)
            {
                return buttons & ~kept;
            }
            keptButtons[pad] = kept | chord;
            var own = action.Pad(now);
            if (own == 0)
            {
                keysHeld[pad] = action.KeyCode(now);
            }
            return (buttons & ~(kept | chord)) | own;
        }
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (gate)
        {
            if (keysHeld.Count == 0 || paused())
            {
                return keys;
            }
            var added = keysHeld.Values.Where(key => key != 0 && !keys.Contains(key)).Distinct().ToList();
            // Concat, not a spread: a spread into a list compiles to CollectionsMarshal, which the raw-memory rule
            // keeps out of Metaphor.Core.
            return added.Count == 0 ? keys : keys.Concat(added).ToList();
        }
    }

    // The action whose chord, of those held, has the most buttons; the first listed on a tie.
    private (PadChordAction? Action, int Chord) Widest(int buttons, ModSettings now)
    {
        PadChordAction? best = null;
        var bestChord = 0;
        var here = where?.Invoke() ?? KeyPlaces.None;
        foreach (var action in Actions())
        {
            if (!action.IsOn(now) || (here != KeyPlaces.None && !KeyClashes.Overlap(action.Places, here)))
            {
                continue;
            }
            foreach (var chord in action.Set(now))
            {
                if (PadChords.IsChord(chord) && KeyPress.HoldsChord(buttons, chord) &&
                    BitOperations.PopCount((uint)chord) > BitOperations.PopCount((uint)bestChord))
                {
                    best = action;
                    bestChord = chord;
                }
            }
        }
        return (best, bestChord);
    }

    // The actions, found again only when the list has grown (modules list their keys as they register).
    private IReadOnlyList<PadChordAction> Actions()
    {
        var now = entries();
        if (!ReferenceEquals(now, listed) || now.Count != listedCount)
        {
            listed = now;
            listedCount = now.Count;
            actions = PadChords.Of(now);
        }
        return actions;
    }
}
