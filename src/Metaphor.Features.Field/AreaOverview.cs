using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>What the area overview says (#2169): every thing of the map, not only those within the nearby list's radius,
/// counted by kind. The field's unit lists hold every unit of the map, set on load (enemies leave as they are beaten),
/// and "nearby" is only a sort by distance (docs/raw-sources/field-nearby-session6-2026-11-17.md, game build
/// 548ddc95…, Steam build 18330018), so a whole-area read (<see cref="IFieldReads.ReadArea"/>, #2526) sees them all;
/// <see cref="AreaExits"/> adds the exits no list holds. Things are counted as the nearby list
/// says them (<see cref="Nearby.AllWithin"/>): taken pickups left out, exits the names table names alike merged into
/// one, passers-by left out while that setting is on. No unit list holds shops
/// (docs/findings/field-units-names-exits-static.md, section 5), so the people say how many of them are shopkeepers only
/// as <see cref="AreaShopkeepers"/> marks them, by the people whose talk opens a shop.</summary>
public static class AreaOverview
{
    /// <summary>The short overview, "This area: 2 doors, 1 not visited; 3 chests, 1 opened; 4 people.", from
    /// <paramref name="view"/>. A kind with none is left out. <paramref name="visited"/> says whether a door or exit
    /// was gone through (<see cref="VisitedExits"/>). With <paramref name="openedKnown"/> false (the opened-chests
    /// setting off, so <see cref="OpenedChestsGate"/> reads every chest closed), the chests are only counted.
    /// <paramref name="shopkeeper"/> says which people are shopkeepers ("4 people, 1 of them a shopkeeper"); none when
    /// null. <paramref name="quest"/> says who gives or takes a quest now (#2429, <see cref="QuestPeople"/>): "4 people,
    /// 1 quest giver"; none when null.</summary>
    public static string Summary(
        FieldView view, Func<FieldUnit, bool> visited, bool openedKnown, Func<FieldUnit, bool>? shopkeeper = null,
        Func<FieldUnit, QuestRole>? quest = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(visited);
        var things = Nearby.AllWithin(view, radius: double.PositiveInfinity);
        var parts = new List<string>();
        var exits = Exits(view, things, visited);
        if (exits.Count > 0)
        {
            var left = exits.Count(exit => !exit.Visited);
            parts.Add(Count(exits.Count, ExitWord(exits)) + ", " + Left(exits.Count, left));
        }
        var chests = things.Where(thing => IsChest(thing.Unit)).ToList();
        if (chests.Count > 0)
        {
            var opened = chests.Count(chest => chest.Unit.Opened);
            parts.Add(openedKnown
                ? Count(chests.Count, "chest", "chests") + ", " + Opened(chests.Count, opened)
                : Count(chests.Count, "chest", "chests"));
        }
        AddCount(parts, things, NearbyKind.Item, "item", "items");
        var people = things.Where(thing => thing.Unit.Says == NearbyKind.Person).ToList();
        if (people.Count > 0)
        {
            var keepers = shopkeeper is null ? 0 : people.Count(person => shopkeeper(person.Unit));
            var givers = quest is null ? 0 : people.Count(person => quest(person.Unit).HasFlag(QuestRole.Gives));
            var takers = quest is null ? 0 : people.Count(person => quest(person.Unit).HasFlag(QuestRole.Takes));
            parts.Add(Count(people.Count, "person", "people") + Keepers(people.Count, keepers) +
                Quest(people.Count, givers, ("a quest giver", "quest giver", "quest givers")) +
                Quest(people.Count, takers, ("takes a quest", "takes a quest", "take quests")));
        }
        AddCount(parts, things, NearbyKind.Enemy, "enemy", "enemies");
        AddCount(parts, things, NearbyKind.Examine, "thing to examine", "things to examine");
        return parts.Count == 0 ? "This area: nothing found." : "This area: " + string.Join("; ", parts) + ".";
    }

    /// <summary>The overview's details: each door and exit of <paramref name="view"/>, nearest first, by its name (its
    /// destination where the data or the game names one, "Door to" a place) with its distance and direction, as the
    /// nearby list says it, and whether it was gone through. <paramref name="shop"/> gives the kind of shop a door leads to
    /// (<see cref="ShopKinds"/>), said after its name: "Door to a place, weapon shop, 12 steps ahead"; none when null.
    /// </summary>
    public static string Details(
        FieldView view, Func<FieldUnit, bool> visited, bool clock = false, Func<FieldUnit, string?>? shop = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(visited);
        var exits = Exits(view, Nearby.AllWithin(view, radius: double.PositiveInfinity), visited);
        if (exits.Count == 0)
        {
            return "No doors or exits found in this area.";
        }
        var word = ExitWord(exits);
        var lines = exits.Select(exit =>
            exit.Thing.Text(clock: clock, role: shop?.Invoke(exit.Thing.Unit)) + (exit.Visited ? ", visited" : ", not visited"));
        return char.ToUpperInvariant(word.Plural[0]) + word.Plural[1..] + ": " + string.Join(". ", lines) + ".";
    }

    // The doors and exits, each merged row visited when any door it stands for was (#956).
    private static List<(NearbyThing Thing, bool Visited)> Exits(
        FieldView view, IReadOnlyList<NearbyThing> things, Func<FieldUnit, bool> visited) =>
        [.. things.Where(thing => ExitVisits.IsDoor(thing.Unit)).Select(thing => (thing, IsVisited(view, thing, visited)))];

    /// <summary>Whether the door or exit <paramref name="thing"/> of <paramref name="view"/> was gone through: for a row
    /// standing for several, any of them.</summary>
    public static bool IsVisited(FieldView view, NearbyThing thing, Func<FieldUnit, bool> visited)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(thing);
        ArgumentNullException.ThrowIfNull(visited);
        return thing.Ways > 1
            ? view.Units.Any(unit => unit.Says == NearbyKind.Exit && unit.Name == thing.Unit.Name && visited(unit))
            : visited(thing.Unit);
    }

    // Doors are "Door", never "Exit", until a names-table row says so (Nearby.KindWord), so the count says which.
    private static (string Single, string Plural) ExitWord(List<(NearbyThing Thing, bool Visited)> exits)
    {
        var doors = exits.Any(exit => exit.Thing.Unit.Says == NearbyKind.Door);
        var named = exits.Any(exit => exit.Thing.Unit.Says == NearbyKind.Exit);
        return doors && named ? ("door or exit", "doors and exits") : named ? ("exit", "exits") : ("door", "doors");
    }

    private static bool IsChest(FieldUnit unit) =>
        unit.Says == NearbyKind.Chest || (unit.Kind == FieldKind.Chest && unit.Opened);

    private static void AddCount(
        List<string> parts, IReadOnlyList<NearbyThing> things, NearbyKind kind, string single, string plural)
    {
        var count = things.Count(thing => thing.Unit.Says == kind);
        if (count > 0)
        {
            parts.Add(Count(count, single, plural));
        }
    }

    private static string Count(int count, (string Single, string Plural) word) => Count(count, word.Single, word.Plural);

    private static string Count(int count, string single, string plural) =>
        count == 1 ? "1 " + single : string.Create(CultureInfo.InvariantCulture, $"{count} {plural}");

    // How many of the exits are left: "1 not visited", or "all visited" and "none visited" at the ends; for one alone
    // "visited" or "not visited".
    private static string Left(int total, int left) =>
        total == 1 ? (left == 1 ? "not visited" : "visited")
        : left == 0 ? "all visited"
        : left == total ? "none visited"
        : string.Create(CultureInfo.InvariantCulture, $"{left} not visited");

    // How many of the people are shopkeepers: ", 1 of them a shopkeeper", ", 2 of them shopkeepers", ", both" or ", all
    // shopkeepers", or for one alone ", a shopkeeper"; nothing for none.
    private static string Keepers(int total, int keepers) =>
        keepers == 0 ? ""
        : total == 1 ? ", a shopkeeper"
        : keepers == total ? (total == 2 ? ", both shopkeepers" : ", all shopkeepers")
        : keepers == 1 ? ", 1 of them a shopkeeper"
        : string.Create(CultureInfo.InvariantCulture, $", {keepers} of them shopkeepers");

    // How many of the people give or take a quest (#2429): ", 1 quest giver", ", 2 quest givers", or for one alone
    // ", a quest giver"; nothing for none.
    private static string Quest(int total, int count, (string Alone, string Single, string Plural) word) =>
        count == 0 ? ""
        : total == 1 ? ", " + word.Alone
        : count == 1 ? ", 1 " + word.Single
        : string.Create(CultureInfo.InvariantCulture, $", {count} {word.Plural}");

    // How many of the chests are opened, as Left.
    private static string Opened(int total, int opened) =>
        total == 1 ? (opened == 1 ? "opened" : "not opened")
        : opened == 0 ? "none opened"
        : opened == total ? "all opened"
        : string.Create(CultureInfo.InvariantCulture, $"{opened} opened");
}
