using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>One destination on the travel map (#1579), as the map's layout holds it: its region
/// (<paramref name="Kind"/>) and point id, its position on the map, its name, how many quests its panel lists, and
/// whether the pin can rest on it.</summary>
/// <param name="Kind">The region the point belongs to, 0 to 4; the panel hook's <c>kind</c>.</param>
/// <param name="Id">The point's id in its region; the panel hook's <c>index</c>.</param>
/// <param name="X">Its position across the map, in the layout's units.</param>
/// <param name="Y">Its position down the map.</param>
/// <param name="Name">Its name's message reference, or null when unread.</param>
/// <param name="Quests">How many quests its panel lists, 0 to 3.</param>
/// <param name="Pickable">Whether the pin can rest on it: its id is in both collision lists the game places the pin
/// from. That a point missing from them can't be chosen yet is [NEEDS VERIFICATION] by ear
/// (docs/findings/travel-map-pin-jump-static.md).</param>
public sealed record TravelMapPlace(
    int Kind, int Id, float X, float Y, MessageReference? Name, int Quests, bool Pickable);

/// <summary>What one frame of the travel map shows <see cref="TravelMapList"/>: the place the pin is on, whether the pin
/// takes input, the places of a region, and the jump. The hook layer reads it from the map's layout on the game's own
/// thread, once per frame, and the list uses it only during that frame.</summary>
public interface ITravelMapView
{
    /// <summary>The place the pin is on, as region and point id; null when it's on none.</summary>
    (int Kind, int Id)? Pin { get; }

    /// <summary>Whether the pin is free and the map takes input: no route choice, animation or question is running.
    /// </summary>
    bool TakesInput { get; }

    /// <summary>For the report log: whether the map takes input, and why (#1579).</summary>
    string InputNote => TakesInput ? "takes input" : "takes no input";

    /// <summary>The places of region <paramref name="kind"/>, in the layout's order; empty when unread.</summary>
    IReadOnlyList<TravelMapPlace> Places(int kind);

    /// <summary>Moves the pin onto <paramref name="place"/> at once, as the game does when the map opens.</summary>
    void Jump(TravelMapPlace place);
}
