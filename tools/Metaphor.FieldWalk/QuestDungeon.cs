using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A person a quest's loop talks to: the placed NPC <paramref name="Name"/> on a map of field
/// <paramref name="Field"/>.</summary>
public sealed record QuestPerson(string Field, string Name);

/// <summary>A quest or bounty whose target is an optional side dungeon (#2424), as the walk loops it: from its giver,
/// over the travel map's point to its entrance, into the floor to its end, and back to whoever takes it in. The side
/// dungeons set no dungeon flags (docs/findings/optional-side-dungeons-static.md), so the loop is planned from
/// <c>data/quests/quests.json</c> and <c>data/travel/</c> (game build 548ddc95), not from a run of flags.</summary>
/// <param name="Quest">The quest's number.</param>
/// <param name="Kind"><c>quest</c> or <c>bounty</c>.</param>
/// <param name="Chapter">The chapter it opens in, as the file has it (listed there as unverified), or null.</param>
/// <param name="Entrance">The entrance's field, the travel point's map's (the file's <c>target.field</c>).</param>
/// <param name="Giver">Who gives it, or null: a follower's quest, or one the file places no giver for.</param>
/// <param name="Follower">The follower who gives it, or null.</param>
/// <param name="TravelMap">The map the travel map's point for it loads, or null when the file names none.</param>
/// <param name="TravelOpen">Whether <c>data/travel/</c> marks that point released.</param>
/// <param name="TurnIn">Who takes it in, or null when its data names no turn-in talk.</param>
/// <param name="Sites">The functions of its target's sites, to tell the floor's end door among several.</param>
public sealed record QuestDungeon(
    int Quest, string Kind, int? Chapter, string Entrance, QuestPerson? Giver, int? Follower, int? TravelMap, bool TravelOpen,
    QuestPerson? TurnIn, IReadOnlyList<string> Sites)
{
    /// <summary>The bounty counter's clerk: row 23's talk, in the capital's barracks
    /// (docs/findings/objective-row-23-bounty-clerk-static.md, game build 548ddc95). That a bounty of a side dungeon is
    /// taken and handed in at this clerk, and not another town's, is [NEEDS VERIFICATION]: the bounties' turn-in talks are
    /// functions of <c>npc_BARRACK</c>, which <c>data/people/placements.json</c> gives several barracks' clerks.</summary>
    public static readonly QuestPerson BountyClerk = new("f_0011_007", "npc_0011_007_BARRACK_01");

    // The bounty clerks' talk script, as a turn-in's script names it.
    private const string ClerkScript = "npc/npc_BARRACK";

    /// <summary>The side dungeon group the entrance belongs to: its field's first number (170 to 186).</summary>
    public int Group => FieldFilesWorld.FileNumbers(Entrance)!.Value.A;

    /// <summary>The quests and bounties of <paramref name="dataFolder"/>'s <c>quests/quests.json</c> whose target is a
    /// side dungeon's field (<see cref="SideDungeons.Holds"/>), in quest order, with their travel points from
    /// <c>travel/</c>.</summary>
    public static IReadOnlyList<QuestDungeon> Load(string dataFolder)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        var quests = Path.Combine(dataFolder, "quests", "quests.json");
        return File.Exists(quests) ? Parse(File.ReadAllText(quests), region => Travel(dataFolder, region)) : [];
    }

    /// <summary>The side dungeons' quests of <paramref name="json"/> (<c>quests.json</c>, format 1); <paramref name="travel"/>
    /// gives a region's travel file's text, or null.</summary>
    public static IReadOnlyList<QuestDungeon> Parse(string json, Func<string, string?> travel)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(travel);
        using var file = JsonDocument.Parse(json);
        var found = new List<QuestDungeon>();
        foreach (var quest in file.RootElement.GetProperty("quests").EnumerateArray())
        {
            var target = quest.GetProperty("target");
            if (Text(target, "field") is not { } entrance || FieldFilesWorld.FileNumbers(entrance) is not { } numbers ||
                !SideDungeons.Holds(numbers.A))
            {
                continue;
            }
            var giver = quest.GetProperty("giver");
            var people = giver.TryGetProperty("people", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Where(person => Text(person, "field") is not null && Text(person, "name") is not null)
                    .Select(person => (Script: Text(person, "script"), Person: new QuestPerson(Text(person, "field")!, Text(person, "name")!)))
                    .ToList()
                : [];
            var kind = Text(quest, "kind") ?? "quest";
            var (map, open) = target.TryGetProperty("travel", out var points) && points.ValueKind == JsonValueKind.Array &&
                points.EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.Object } point
                ? Point(travel(Text(point, "region") ?? ""), point.GetProperty("id").GetInt32())
                : (null, false);
            found.Add(new(
                quest.GetProperty("id").GetInt32(), kind, Number(quest, "chapter"), entrance,
                kind == "bounty" ? BountyClerk : people.Select(person => person.Person).FirstOrDefault(),
                Number(giver, "follower"), map, open, TakenInBy(quest, kind, people),
                target.TryGetProperty("sites", out var sites) && sites.ValueKind == JsonValueKind.Array
                    ? [.. sites.EnumerateArray().Select(site => Text(site, "function")).OfType<string>()]
                    : []));
        }
        return found;
    }

    // Who takes the quest in: the bounty clerk for a bounty's barracks talk, else the giver whose script holds the
    // turn-in talk (quest 41's second giver), or null.
    private static QuestPerson? TakenInBy(JsonElement quest, string kind, List<(string? Script, QuestPerson Person)> people)
    {
        if (!quest.GetProperty("ends").TryGetProperty("turnIn", out var turnIns) || turnIns.ValueKind != JsonValueKind.Array ||
            turnIns.EnumerateArray().Select(turnIn => Text(turnIn, "script")).FirstOrDefault() is not { } script)
        {
            return null;
        }
        if (kind == "bounty" && script == ClerkScript)
        {
            return BountyClerk;
        }
        return people.Where(person => person.Script is { } own && script == "npc/" + own).Select(person => person.Person)
            .FirstOrDefault();
    }

    // The travel point `id` of a region file's text: its map and whether it is released.
    private static (int? Map, bool Open) Point(string? region, int id)
    {
        if (region is null)
        {
            return (null, false);
        }
        using var file = JsonDocument.Parse(region);
        return file.RootElement.GetProperty("destinations").EnumerateArray()
            .Where(destination => destination.GetProperty("id").GetInt32() == id)
            .Select(destination => ((int?)destination.GetProperty("map").GetInt32(),
                destination.TryGetProperty("released", out var released) && released.ValueKind == JsonValueKind.True))
            .FirstOrDefault();
    }

    private static string? Travel(string dataFolder, string region)
    {
        var path = Path.Combine(dataFolder, "travel", region.ToLowerInvariant() + ".json");
        return region.Length > 0 && File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static string? Text(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Number(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : null;
}
