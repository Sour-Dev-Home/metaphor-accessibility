using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>One spot a quest's giver stands at (#2246): a <c>QuestNpcLayout.bin</c> record's map and its calendar gates.
/// </summary>
/// <param name="Map">Its map number (<c>MapData.bin</c>'s row).</param>
/// <param name="Gates">Its time slots, weekdays and weather groups; no flag or day gates.</param>
public sealed record GiverSpot(int Map, PlacementGates Gates);

/// <summary>A quest's giver (#2246): the spots they stand at, or the follower who gives it.</summary>
/// <param name="Spots">The giver's <c>QuestNpcLayout.bin</c> records.</param>
/// <param name="Follower">The follower ID of a quest a follower gives (<c>QuestID.bin</c> <c>+0x2</c>), else null.</param>
/// <param name="Flagged">Whether the quest's record has an appear or leave flag (<c>+0x1c</c>, <c>+0x1e</c>): the game
/// places the giver only while the first is on and the second off (<c>0x55ce20</c>, #2249), which the mod doesn't
/// test, so its giver may come and go by them.</param>
public sealed record QuestGiver(IReadOnlyList<GiverSpot> Spots, int? Follower, bool Flagged = false);

/// <summary>Where each quest's giver stands (#2246): <c>data/quests/quests.json</c>, which <c>tools/Metaphor.FieldGeometry
/// --quests</c> writes on game build 548ddc95… (Steam build 18330018; docs/findings/quests-and-bounties-static.md). Built
/// into the assembly; ids, flags and positions only. Read once, on first use. Only each giver's calendar gates are
/// taken: they are proven from the code that fills and tests them (<c>0x55d5e0</c>, <c>0x55ce20</c>;
/// docs/findings/people-placements-static.md, "Quest givers"). The appear and leave flags are proven too but not
/// tested here, only noted (<see cref="QuestGiver.Flagged"/>);
/// that a follower giver's number (<c>+0x2</c>) is a follower ID is [NEEDS VERIFICATION].</summary>
public sealed class QuestGivers
{
    /// <summary>The file's name.</summary>
    public const string FileName = "quests.json";

    /// <summary>The built-in file's resource name.</summary>
    public const string Resource = "Metaphor.Features.Field.quests.json";

    // The quest record's appear and leave flags, under "opens".
    private static readonly string[] StoryKeys = ["appears", "leaves"];

    private readonly Dictionary<int, QuestGiver> byQuest;

    private QuestGivers(Dictionary<int, QuestGiver> byQuest) => this.byQuest = byQuest;

    /// <summary>No quests.</summary>
    public static QuestGivers Empty { get; } = new([]);

    /// <summary>Quest <paramref name="quest"/>'s giver, or null for a quest the file doesn't list.</summary>
    public QuestGiver? Of(int quest) => byQuest.TryGetValue(quest, out var giver) ? giver : null;

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static QuestGivers Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(QuestGivers).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            problem($"{FileName}: not built in");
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

    /// <summary>The givers in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks the
    /// schema.</summary>
    public static QuestGivers Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 1)
            {
                throw Refused("format must be 1");
            }
            var byQuest = new Dictionary<int, QuestGiver>();
            foreach (var quest in root.GetProperty("quests").EnumerateArray())
            {
                var giver = quest.GetProperty("giver");
                if (giver.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }
                var spots = giver.GetProperty("people").EnumerateArray().Select(person => new GiverSpot(
                    person.GetProperty("map").GetInt32(),
                    new PlacementGates(
                        PeoplePlacements.Slots(person.GetProperty("slots")),
                        PeoplePlacements.Bits(person, "weekdays", 5), PeoplePlacements.Bits(person, "weather", 4),
                        [], [], [], null, [], 0))).ToList();
                var follower = giver.GetProperty("follower");
                var flagged = quest.TryGetProperty("opens", out var opens) &&
                    StoryKeys.Any(key =>
                        opens.TryGetProperty(key, out var flag) && flag.ValueKind != JsonValueKind.Null);
                byQuest[quest.GetProperty("id").GetInt32()] = new QuestGiver(
                    spots, follower.ValueKind == JsonValueKind.Number ? follower.GetInt32() : null, flagged);
            }
            return new QuestGivers(byQuest);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Refused(e.Message);
        }
    }

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
