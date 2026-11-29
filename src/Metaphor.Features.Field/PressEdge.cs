namespace Metaphor.Features.Field;

/// <summary>One binding's state across sources (each pad, and the keyboard): which hold it now. Its owner locks around
/// it.</summary>
internal sealed class PressEdge
{
    private readonly HashSet<int> holding = [];

    /// <summary>Records whether <paramref name="source"/> holds the binding, and says whether that made it go from
    /// held nowhere to held somewhere.</summary>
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
