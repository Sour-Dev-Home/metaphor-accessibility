using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What kind of shop a door leads to (#2526): "weapon shop", "armour shop", "general store" or "magic shop", or
/// two joined for one room with both. It follows the game's data, never the shop's name: the door's row names the map
/// its script loads, and the people table of that map's field names the script of each person whose talk opens a shop,
/// shared by every shop of a kind (<c>npc_WEAPON</c>, <c>npc_ARMOR</c>, <c>npc_GENERAL</c>, <c>npc_MAGIC</c>). Every
/// town door to such a room is covered; inns, taverns and other shops say no kind
/// (docs/findings/area-overview-missing-doors-and-shop-kinds.md, game build 548ddc95…, Steam build 18330018).</summary>
/// <param name="linksOf">A map's shipped doors, or null.</param>
/// <param name="fieldOf">The field file a map id loads, such as <c>f_0011_003</c>, or null.</param>
/// <param name="peopleOn">A field's people-table spots.</param>
public sealed class ShopKinds(
    Func<int, FieldLinks?> linksOf, Func<int, string?> fieldOf, Func<string, IReadOnlyList<PersonPlacement>> peopleOn)
{
    // The scripts, and the words as the game's own tutorial on town facilities has them, in its order.
    private static readonly (string Script, string Word)[] Kinds =
    [
        ("npc_WEAPON", "weapon shop"), ("npc_ARMOR", "armour shop"), ("npc_GENERAL", "general store"),
        ("npc_MAGIC", "magic shop"),
    ];

    /// <summary>The kind of shop <paramref name="door"/> of map <paramref name="map"/> leads to, or null.</summary>
    public string? Of(int map, FieldUnit door)
    {
        ArgumentNullException.ThrowIfNull(door);
        if (door.Kind != FieldKind.Door || linksOf(map) is not { } links)
        {
            return null;
        }
        // By the door's own label first: some towns' doors have no position in the data.
        var to = door.NameKey is { } key && links.MapByLabel.TryGetValue(key, out var labelled)
            ? labelled
            : links.DoorAt(new Vector3(door.X, door.Y, door.Z), DoorDestinationsGate.Within)?.ToMap;
        return to is { } inside && fieldOf(inside) is { } field ? Word(peopleOn(field)) : null;
    }

    private static string? Word(IReadOnlyList<PersonPlacement> people)
    {
        var words = Kinds.Where(kind => people.Any(person => person.Shop && person.TalkScript == kind.Script))
            .Select(kind => kind.Word).ToList();
        return words switch
        {
            [] => null,
            [var only] => only,
            // "weapon and armour shop": the shared last word once.
            _ when words.TrueForAll(word => word.EndsWith(" shop", StringComparison.Ordinal)) =>
                string.Join(" and ", words.Select(word => word[..^" shop".Length])) + " shop",
            _ => string.Join(" and ", words),
        };
    }
}
