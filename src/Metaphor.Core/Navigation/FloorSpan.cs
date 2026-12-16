namespace Metaphor.Core.Navigation;

/// <summary>The heights that count as one floor of a map: from <paramref name="From"/> up to <paramref name="To"/>, which
/// is the next floor's.</summary>
public readonly record struct FloorSpan(float From, float To)
{
    /// <summary>Whether ground at <paramref name="y"/> is on the floor.</summary>
    public bool Holds(float y) => y >= From && y < To;
}
