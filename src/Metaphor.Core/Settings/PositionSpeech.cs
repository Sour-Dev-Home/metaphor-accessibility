namespace Metaphor.Core.Settings;

/// <summary>The one place that decides whether an item's "n of total" is spoken (#664): every screen and list asks
/// <see cref="Say"/> rather than reading the setting itself, so a new level of the setting applies everywhere.</summary>
public sealed class PositionSpeech(Func<ModSettings> settings)
{
    /// <summary>Whether the position's "of total" is spoken now (<see cref="SpokenDetail.Positions"/>).</summary>
    public bool Say() => settings().IsOn(SpokenDetail.Positions);
}
