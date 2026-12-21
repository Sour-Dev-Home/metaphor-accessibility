using System.Globalization;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A person a quest's loop talks to: the placed NPC <paramref name="Name"/> on a map of field
/// <paramref name="Field"/>.</summary>
public sealed record QuestPerson(string Field, string Name);

/// <summary>A thing a quest's end stands at on its floor: its world model name and position.</summary>
public sealed record QuestEndThing(string Name, float X, float Y, float Z);

/// <summary>Where a quest with no boss door of its own ends (#2434): on field <paramref name="Field"/>, a
/// <paramref name="Kind"/> of <c>quests.json</c>'s <c>floorEnds</c> (<c>volume</c>, <c>chest</c>, <c>gather</c> or
/// <c>spawns</c>) at <paramref name="Things"/>.</summary>
public sealed record QuestEnd(string Field, string Kind, IReadOnlyList<QuestEndThing> Things);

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
/// <param name="End">Where it ends on its floor when no boss door of its own ends it (#2434), or null.</param>
/// <param name="Closing">With no turn-in talk, how it ends instead (<c>quests.json</c>'s <c>turnIns</c>, #2435): a
/// follower's rank-up, or an event with no report; null when the file names neither.</param>
public sealed record QuestDungeon(
    int Quest, string Kind, int? Chapter, string Entrance, QuestPerson? Giver, int? Follower, int? TravelMap, bool TravelOpen,
    QuestPerson? TurnIn, QuestEnd? End = null, string? Closing = null)
{
    /// <summary>The bounty counter's clerk: row 23's talk, in the capital's barracks
    /// (docs/findings/objective-row-23-bounty-clerk-static.md, game build 548ddc95). <c>quests.json</c>'s <c>clerks</c>
    /// (#2435) holds two people whose talk opens the same bounty board: this one, and one on a field (f_0015_007) whose
    /// travel point isn't released; the loop takes the capital's. That the board takes in a side dungeon's bounty at
    /// either is read from the scripts only [NEEDS VERIFICATION].</summary>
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
        var ends = Ends(file.RootElement);
        var closings = Closings(file.RootElement);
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
            var id = quest.GetProperty("id").GetInt32();
            found.Add(new(
                id, kind, Number(quest, "chapter"), entrance,
                kind == "bounty" ? BountyClerk : people.Select(person => person.Person).FirstOrDefault(),
                Number(giver, "follower"), map, open, TakenInBy(quest, kind, people), ends.GetValueOrDefault(id),
                closings.GetValueOrDefault(id)));
        }
        return found;
    }

    // Each quest's floor end (#2434): the first floorEnds row that names it.
    private static Dictionary<int, QuestEnd> Ends(JsonElement root)
    {
        var found = new Dictionary<int, QuestEnd>();
        if (!root.TryGetProperty("floorEnds", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return found;
        }
        foreach (var row in rows.EnumerateArray())
        {
            var things = row.GetProperty("things").EnumerateArray()
                .Select(thing => (Name: Text(thing, "name"), At: thing.GetProperty("at")))
                .Where(thing => thing.Name is not null)
                .Select(thing => new QuestEndThing(thing.Name!, thing.At[0].GetSingle(), thing.At[1].GetSingle(), thing.At[2].GetSingle()))
                .ToList();
            if (Text(row, "field") is { } field && Text(row, "kind") is { } kind && things.Count > 0)
            {
                found.TryAdd(row.GetProperty("quest").GetInt32(), new(field, kind, things));
            }
        }
        return found;
    }

    // Each quest's closing with no turn-in talk (#2435), in words.
    private static Dictionary<int, string> Closings(JsonElement root)
    {
        var found = new Dictionary<int, string>();
        if (!root.TryGetProperty("turnIns", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return found;
        }
        foreach (var row in rows.EnumerateArray())
        {
            var text = Text(row, "kind") switch
            {
                "follower" => string.Create(CultureInfo.InvariantCulture,
                    $"follower {Number(row, "follower")}'s rank-up (rank table row {Number(row, "rank")}) needs it; no person takes it in"),
                "event" => "an event sets it ready and no talk reports it",
                _ => null,
            };
            if (text is not null)
            {
                found.TryAdd(row.GetProperty("quest").GetInt32(), text);
            }
        }
        return found;
    }

    // Who takes the quest in: the bounty clerk for a bounty's barracks talk, else the giver whose script holds the
    // turn-in talk (quest 41's, npc_QUEST_041_002), by the first turn-in step that names one; null when none does. A
    // step in another script (quest 41's second report, in npc_NEWS, #2427) is passed over.
    private static QuestPerson? TakenInBy(JsonElement quest, string kind, List<(string? Script, QuestPerson Person)> people)
    {
        if (!quest.GetProperty("ends").TryGetProperty("turnIn", out var turnIns) || turnIns.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        foreach (var script in turnIns.EnumerateArray().Select(turnIn => Text(turnIn, "script")).OfType<string>())
        {
            if (kind == "bounty" && script == ClerkScript)
            {
                return BountyClerk;
            }
            if (people.Where(person => person.Script is { } own && script == "npc/" + own).Select(person => person.Person)
                .FirstOrDefault() is { } person)
            {
                return person;
            }
        }
        return null;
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
