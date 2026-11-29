using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>A pad button held alone in a battle for a hold time, the status read's L3 (#925) and the command wheel's R3
/// (#1094). A press is an up-to-down edge on any pad, so a mirroring second pad can't fire it again; whether a battle is
/// on is asked once, at that edge, and holds until every pad lets go. A chord (another button with it) never speaks.
/// <see cref="Spoke"/> tells the shoulder taps (<c>ShoulderTaps</c>) to drop the release's tap. Safe to call from any
/// of the game's threads.</summary>
internal sealed class PadHold(IBattleScene scene, TimeProvider time, Func<int> holdTime)
{
    private readonly Lock gate = new();
    private readonly HashSet<int> holding = [];
    private long heldFrom;
    private bool inBattle;
    private bool chord;
    private bool spoke;

    /// <summary>Whether the press held now has spoken.</summary>
    public bool Spoke
    {
        get
        {
            lock (gate)
            {
                return spoke;
            }
        }
    }

    /// <summary>Takes one made read of <paramref name="source"/>'s <paramref name="buttons"/>, and says whether it is the
    /// one the hold of <paramref name="bound"/> speaks on.</summary>
    public bool Read(int source, int buttons, int bound)
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        lock (gate)
        {
            var held = (buttons & bound) == bound;
            var before = holding.Count > 0;
            if (held)
            {
                holding.Add(source);
            }
            else
            {
                holding.Remove(source);
            }
            if (holding.Count == 0)
            {
                inBattle = false;
                spoke = false;
                return false;
            }
            if (!before)
            {
                heldFrom = now;
                inBattle = scene.InBattle();
                chord = false;
                spoke = false;
            }
            chord |= held && buttons != bound;
            if (!inBattle || chord || spoke || !held || now - heldFrom < holdTime())
            {
                return false;
            }
            spoke = true;
            return true;
        }
    }
}
