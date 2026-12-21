using System.Numerics;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>A place a followed quest's step leads to (#2240): a spot on field <paramref name="Field"/>.</summary>
/// <param name="Field">The field, <c>f_0153_003</c>.</param>
/// <param name="At">Where, in the field's world units.</param>
public sealed record QuestSpot(string Field, Vector3 At);

/// <summary>How a quest ends once it is ready to report (#2435): a talk to a person, a follower's rank-up, an event with
/// no talk, or not known.</summary>
public enum QuestClosing
{
    /// <summary>A talk: to the giver or the bounty clerk.</summary>
    Talk,

    /// <summary>A follower's rank-up needs it; no person takes it in.</summary>
    RankUp,

    /// <summary>An event sets it ready and no talk reports it.</summary>
    Event,

    /// <summary>The file names no turn-in.</summary>
    Unknown,
}

/// <summary>One quest's places for the follow key (#2240), from <c>data/quests/quests.json</c>.</summary>
/// <param name="Quest">Its number.</param>
/// <param name="Bounty">Whether it's a bounty, given and taken in at the bounty clerk.</param>
/// <param name="Givers">Where its giver stands: the people the file places, or the clerks for a bounty.</param>
/// <param name="Follower">The follower who gives it, or null.</param>
/// <param name="Targets">Its target's proven places: the file's <c>places</c> and the <c>sites</c> it names a position
/// for, only when the target's proof is <c>proven</c>; else none.</param>
/// <param name="Destination">The target's field, the travel point's destination, or null.</param>
/// <param name="TurnIns">Who takes it in: the giver whose script holds the turn-in talk, or the clerks for a bounty.
/// </param>
/// <param name="Closing">How it ends once ready.</param>
public sealed record QuestRoute(
    int Quest, bool Bounty, IReadOnlyList<QuestSpot> Givers, int? Follower, IReadOnlyList<QuestSpot> Targets,
    string? Destination, IReadOnlyList<QuestSpot> TurnIns, QuestClosing Closing);

/// <summary>Every quest's places for the follow key (#2240): <c>data/quests/quests.json</c>, which
/// <c>tools/Metaphor.FieldGeometry --quests</c> writes on game build 548ddc95… (Steam build 18330018;
/// docs/findings/quests-and-bounties-static.md, docs/findings/side-quests-static.md,
/// docs/findings/side-dungeon-floor-ends-and-turn-ins-static.md). Built into the assembly; ids, field names and positions
/// only. A quest's turn-in person is its giver whose script holds the file's first <c>ends.turnIn</c> talk, as the walk
/// tool's loops read it (#2424); a bounty's giver and turn-in are the file's <c>clerks</c>, whose talk opens the bounty
/// board (docs/findings/objective-row-23-bounty-clerk-static.md). That the board takes a bounty in at either clerk is
/// [NEEDS VERIFICATION].</summary>
public sealed class QuestRoutes
{
    private readonly Dictionary<int, QuestRoute> byQuest;

    private QuestRoutes(Dictionary<int, QuestRoute> byQuest) => this.byQuest = byQuest;

    /// <summary>No quests.</summary>
    public static QuestRoutes Empty { get; } = new([]);

    /// <summary>Quest <paramref name="quest"/>'s places, or null for one the file doesn't list.</summary>
    public QuestRoute? Of(int quest) => byQuest.GetValueOrDefault(quest);

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static QuestRoutes Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(QuestRoutes).Assembly.GetManifestResourceStream(QuestGivers.Resource);
        if (stream is null)
        {
            problem($"{QuestGivers.FileName}: not built in");
            return Empty;
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return Empty;
        }
    }

    /// <summary>The quests in <paramref name="json"/>, a <c>quests.json</c> of format 1; throws a
    /// <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static QuestRoutes Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 1)
            {
                throw new FormatException("format must be 1");
            }
            var clerks = root.TryGetProperty("clerks", out var rows) && rows.ValueKind == JsonValueKind.Array
                ? rows.EnumerateArray().Select(clerk => new QuestSpot(clerk.GetProperty("field").GetString()!, At(clerk.GetProperty("at"))))
                    .ToList()
                : [];
            var closings = Closings(root);
            var byQuest = new Dictionary<int, QuestRoute>();
            foreach (var quest in root.GetProperty("quests").EnumerateArray())
            {
                var id = quest.GetProperty("id").GetInt32();
                var bounty = quest.GetProperty("kind").GetString() == "bounty";
                var giver = quest.GetProperty("giver");
                var people = giver.ValueKind == JsonValueKind.Object && giver.TryGetProperty("people", out var list)
                    ? list.EnumerateArray().ToList()
                    : [];
                var target = quest.GetProperty("target");
                var turnIn = bounty ? clerks : TakenInBy(quest, people);
                // With no talk and no turnIns row, a turn-in step in a script that no person runs (an init or event
                // script, as quest 19's) is an event that ends it.
                var closing = turnIn.Count > 0 ? QuestClosing.Talk
                    : closings.TryGetValue(id, out var known) ? known
                    : EndsInScript(quest) ? QuestClosing.Event
                    : QuestClosing.Unknown;
                byQuest[id] = new QuestRoute(
                    id, bounty, bounty ? clerks : [.. people.SelectMany(Spots)],
                    giver.ValueKind == JsonValueKind.Object && giver.TryGetProperty("follower", out var follower) &&
                        follower.ValueKind == JsonValueKind.Number ? follower.GetInt32() : null,
                    Targets(target), Text(target, "field"), turnIn, closing);
            }
            return new QuestRoutes(byQuest);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new FormatException($"{QuestGivers.FileName}: {e.Message}");
        }
    }

    // The target's proven places: its places and the sites with a position, only when the file calls it proven.
    private static List<QuestSpot> Targets(JsonElement target)
    {
        if (Text(target, "proof") != "proven")
        {
            return [];
        }
        IEnumerable<JsonElement> Rows(string name) => target.TryGetProperty(name, out var rows) && rows.ValueKind == JsonValueKind.Array
            ? rows.EnumerateArray()
            : [];
        return
        [
            .. Rows("places").Concat(Rows("sites"))
                .Where(row => Text(row, "field") is not null && row.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array)
                .Select(row => new QuestSpot(Text(row, "field")!, At(row.GetProperty("at")))),
        ];
    }

    // Each placed person's spots.
    private static IEnumerable<QuestSpot> Spots(JsonElement person) =>
        Text(person, "field") is { } field && person.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array
            ? at.EnumerateArray().Select(spot => new QuestSpot(field, At(spot)))
            : [];

    // Who takes the quest in: the giver whose script holds the first turn-in talk that names one of them; none when no
    // turn-in names a giver's script (one in another script, such as a news board's, is passed over).
    private static List<QuestSpot> TakenInBy(JsonElement quest, List<JsonElement> people)
    {
        if (!quest.GetProperty("ends").TryGetProperty("turnIn", out var turnIns) || turnIns.ValueKind != JsonValueKind.Array)
        {
            return [];
        }
        foreach (var script in turnIns.EnumerateArray().Select(turnIn => Text(turnIn, "script")).OfType<string>())
        {
            var takers = people.Where(person => Text(person, "script") is { } own && script == "npc/" + own).ToList();
            if (takers.Count > 0)
            {
                return [.. takers.SelectMany(Spots)];
            }
        }
        return [];
    }

    // Whether a turn-in step names a script that isn't a person's (npc/).
    private static bool EndsInScript(JsonElement quest) =>
        quest.GetProperty("ends").TryGetProperty("turnIn", out var turnIns) && turnIns.ValueKind == JsonValueKind.Array &&
        turnIns.EnumerateArray().Select(turnIn => Text(turnIn, "script")).OfType<string>()
            .Any(script => !script.StartsWith("npc/", StringComparison.Ordinal));

    // Each quest's closing with no turn-in talk (#2435): a follower's rank-up or an event.
    private static Dictionary<int, QuestClosing> Closings(JsonElement root)
    {
        var found = new Dictionary<int, QuestClosing>();
        if (!root.TryGetProperty("turnIns", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return found;
        }
        foreach (var row in rows.EnumerateArray())
        {
            var closing = Text(row, "kind") switch
            {
                "follower" => QuestClosing.RankUp,
                "event" => QuestClosing.Event,
                _ => QuestClosing.Unknown,
            };
            found.TryAdd(row.GetProperty("quest").GetInt32(), closing);
        }
        return found;
    }

    private static Vector3 At(JsonElement at) => new(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle());

    private static string? Text(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
