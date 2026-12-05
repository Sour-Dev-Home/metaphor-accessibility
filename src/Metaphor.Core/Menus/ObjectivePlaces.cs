namespace Metaphor.Core.Menus;

/// <summary>A travel map place as the map's layout and its panel hook number it (#1579): its region, 0 to 4, and its
/// point id in that region (docs/findings/travel-map-pin-jump-static.md).</summary>
public readonly record struct TravelPlace(int Region, int Place);

/// <summary>Where the travel map's objective key heads (#1593): the places holding the objective's maps, best first,
/// whether they are a later row's (the look-ahead rule), or what to say instead when <paramref name="Places"/> is empty.
/// </summary>
public sealed record ObjectivePlaceAnswer(IReadOnlyList<TravelPlace> Places, bool Ahead, string? Text);

/// <summary>The field's answer to "which travel map place is the objective in" (#1593), asked on each press of the
/// travel map's objective key; the field module provides it.</summary>
public interface IObjectivePlaces
{
    /// <summary>The objective's places now.</summary>
    ObjectivePlaceAnswer Find();
}
