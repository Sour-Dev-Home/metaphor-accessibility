using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>The chests and items of a whole area (#2171): every unopened chest and untaken pickup the field's unit lists
/// hold, however far, nearest first. The unit lists hold every unit of the map ("nearby" is only a sort by distance;
/// docs/raw-sources/field-nearby-session6-2026-11-17.md, game build 548ddc95…, Steam build 18330018, as
/// <see cref="AreaOverview"/> relies on), so the same whole-map reading applies. A taken pickup is left out by
/// <see cref="Nearby.AllWithin"/> and an opened chest is said as a plain object (<see cref="FieldUnit.Says"/>), so
/// neither is a chest or an item here. With the opened-chests setting off (<see cref="OpenedChestsGate"/>) no chest
/// reads as opened, so every chest is listed; that setting is on by default.</summary>
public static class Collectables
{
    /// <summary>What is said when the area has none left.</summary>
    public const string NoneText = "Nothing left to find here";

    /// <summary>Every unopened chest and untaken pickup of <paramref name="view"/>, nearest first.</summary>
    public static IReadOnlyList<NearbyThing> Left(FieldView view) =>
        Nearby.AllWithin(view, NearbyCategory.ChestsAndItems, radius: double.PositiveInfinity);

    /// <summary>The list as said: "Chests and items, 2: Chest, 4 steps ahead. Item, 30 steps behind-left." or
    /// <see cref="NoneText"/>.</summary>
    public static string List(FieldView view, bool clock = false)
    {
        var things = Left(view);
        return things.Count == 0
            ? NoneText
            : string.Create(CultureInfo.InvariantCulture, $"Chests and items, {things.Count}: ") +
                string.Join(". ", things.Select(thing => thing.Text(clock: clock))) + ".";
    }

    /// <summary>The nearest of <paramref name="view"/>'s that the player isn't already at (<see cref="Beacon.Arrived(NearbyThing)"/>),
    /// else null.</summary>
    public static NearbyThing? Target(FieldView view) => Left(view).FirstOrDefault(thing => !Beacon.Arrived(thing));
}
