namespace Metaphor.Core.Features;

/// <summary>Whether the game's timed run is on (#2042), where every second without the controls can cost the try: the
/// field provides it through the <see cref="FeatureContext"/>, and the key list keeps no press there (#2074).</summary>
public sealed class TimedRunNow(Func<bool> read)
{
    /// <summary>Whether the run is on, or is on its map with flags that can't be read.</summary>
    public bool Read() => read();
}
