namespace Metaphor.Core.Features;

/// <summary>Whether the player roams the field freely now (no menu, no message window, the field's idle scene), the
/// hook layer's field read, for features outside the field to read through the <see cref="FeatureContext"/>: the
/// dialogue ends its scene on it (#1408). Read on the thread that calls it.</summary>
public sealed class FreeRoamNow(Func<bool> read)
{
    /// <summary>Whether the player roams freely; a read that throws reaches the caller.</summary>
    public bool Read() => read();
}
