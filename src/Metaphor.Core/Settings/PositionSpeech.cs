namespace Metaphor.Core.Settings;

/// <summary>The one place that decides whether an item's "of total" is spoken (#664): every screen and list asks
/// <see cref="Say"/> rather than reading the setting itself, so a level of the setting applies everywhere it is
/// asked. Not yet asked by the nearby list, the message log or the map bookmarks, which say their own counts; lists
/// that rebuild their own events for a late name (shop, skill, item) ask with no first focus, so first focus only
/// leaves them without a position.</summary>
public sealed class PositionSpeech(Func<ModSettings> settings)
{
    /// <summary>The level now, read on every call so a change applies at once.</summary>
    public PositionLevel Level => (PositionLevel)SpokenChoices.Positions.From(settings());

    /// <summary>Whether the "of total" is spoken: always on <see cref="PositionLevel.Always"/>, never on
    /// <see cref="PositionLevel.Never"/>, and only when <paramref name="firstFocus"/> (the first item focused in a
    /// list) on <see cref="PositionLevel.FirstFocus"/>.</summary>
    public bool Say(bool firstFocus) => Level switch
    {
        PositionLevel.Always => true,
        PositionLevel.FirstFocus => firstFocus,
        _ => false,
    };
}
