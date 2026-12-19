using System.Numerics;

namespace Metaphor.Features.Field;

/// <summary>The edge callouts' once-per-approach rule (#2215, #1462: the speech load), shared by every speech that
/// tells the edges data's places: a thing told is kept, by its key, with the spots it lies across, and is not told again
/// until the walker is <c>leaveUnits</c> across the ground from every one of them.</summary>
internal sealed class OncePerApproach(float leaveUnits)
{
    private readonly Dictionary<string, IReadOnlyList<Vector2>> told = new(StringComparer.Ordinal);

    /// <summary>Forgets everything: a new map.</summary>
    public void Clear() => told.Clear();

    /// <summary>Forgets every thing the walker at <paramref name="at"/> has left.</summary>
    public void Leave(Vector2 at)
    {
        foreach (var key in told.Where(t => t.Value.All(spot => Vector2.Distance(spot, at) > leaveUnits))
            .Select(t => t.Key).ToList())
        {
            told.Remove(key);
        }
    }

    /// <summary>Whether <paramref name="key"/> was told on this approach.</summary>
    public bool Told(string key) => told.ContainsKey(key);

    /// <summary>Marks <paramref name="key"/> told, lying across <paramref name="spots"/>.</summary>
    public void Mark(string key, IReadOnlyList<Vector2> spots) => told[key] = spots;
}
