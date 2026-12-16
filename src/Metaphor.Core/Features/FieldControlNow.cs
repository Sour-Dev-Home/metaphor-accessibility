namespace Metaphor.Core.Features;

/// <summary>Whether the player has the controls in the field now (free roam, with the game's input lock open) and which
/// map they are on, the hook layer's field reads, for a feature outside the field to read through the
/// <see cref="FeatureContext"/>: the key list closes when either changes (#2074).</summary>
public sealed class FieldControlNow(Func<bool> inControl, Func<int?> mapId)
{
    /// <summary>Whether the player has the controls; a read that throws reaches the caller.</summary>
    public bool InControl() => inControl();

    /// <summary>The map's id, or null when it can't be read.</summary>
    public int? MapId() => mapId();
}
