using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>What a loaded person is to the player's quests now (#2429): a giver of a quest the player can take, the one
/// a quest under way is turned in to, both, or neither.</summary>
[Flags]
public enum QuestRole
{
    None = 0,
    Gives = 1,
    Takes = 2,
}

/// <summary>Which loaded people give or take a quest now (#2429), testing: from <c>data/quests/quests.json</c>, which
/// <c>tools/Metaphor.FieldGeometry --quests</c> writes on game build 548ddc95… (Steam build 18330018;
/// docs/findings/quests-and-bounties-static.md, docs/findings/side-quests-static.md). A quest's giver is each of its
/// <c>giver.people</c> the game places (<c>spawns</c>) whose script accepts it (<c>starts.accept</c>), at their place; a
/// bounty's is the clerk, each of the file's
/// <c>clerks</c>, whose talk script <c>npc/npc_BARRACK</c> accepts it (<c>starts.accept</c>). A quest is taken by the
/// giver person whose script its <c>ends.turnIn</c> names, or by the clerk when that is <c>npc/npc_BARRACK</c>; any other
/// turn-in has no place here and adds nothing.
/// <para>A quest can be taken now when its state (<c>QuestState</c>, #2433) is 0 or 1, none or obtained, its appear
/// and listing flags (<c>opens.appears</c>, <c>opens.listedBy</c>) are on, its leave flag (<c>opens.leaves</c>) off and
/// none of its hiding pairs (<c>opens.hidden</c>) hides it: the flag tests of the game's own test that places a giver
/// (<c>0x55ce20</c>; docs/findings/people-placements-static.md), and the flag that lists a bounty (<c>0xe5e990</c>). The
/// giver's time, weekday and weather lists aren't tested here: the join needs the person loaded, which the game does
/// only while they pass. A quest is under way, so taken, in state 2 or 3, accepted or ready to debrief (calendar
/// note, "3. Quests"). A state or flag the mod can't read adds nothing. That state 0 or 1 is when a giver offers the
/// quest is read from the states' names only [NEEDS VERIFICATION].</para>
/// <para>A loaded person isn't tied to their data row, so the join is by place, as the shopkeepers'
/// (<see cref="AreaShopkeepers"/>): the person said as a person nearest a spot within <see cref="Reach"/> on the same
/// field. That it is that spot's person is [NEEDS VERIFICATION].</para></summary>
public sealed class QuestPeople
{
    /// <summary>How far from a spot its person may stand, as the objective's people (<see cref="ObjectivePeople.Reach"/>).
    /// </summary>
    public const float Reach = ObjectivePeople.Reach;

    /// <summary>The bounty clerk's talk script (docs/findings/objective-row-23-bounty-clerk-static.md).</summary>
    public const string ClerkScript = "npc/npc_BARRACK";

    // The quest record's appear flag and the bounty counter's listing flag, under "opens": both must be on.
    private static readonly string[] ShowKeys = ["appears", "listedBy"];

    private readonly IReadOnlyList<Spot> spots;

    private QuestPeople(IReadOnlyList<Spot> spots) => this.spots = spots;

    /// <summary>No quest people.</summary>
    public static QuestPeople Empty { get; } = new([]);

    /// <summary>What a role is said as after a person's name: "quest giver", "takes a quest", both, or null for none.
    /// </summary>
    public static string? Words(QuestRole role) => role switch
    {
        QuestRole.Gives => "quest giver",
        QuestRole.Takes => "takes a quest",
        QuestRole.Gives | QuestRole.Takes => "quest giver, takes a quest",
        _ => null,
    };

    /// <summary>The role of each of <paramref name="units"/> on field <paramref name="field"/> (such as
    /// <c>f_0001_001</c>), from each quest's state <paramref name="state"/> and the story flags <paramref name="flag"/>
    /// read now; <see cref="QuestRole.None"/> for everyone else.</summary>
    public Func<FieldUnit, QuestRole> On(
        string field, IReadOnlyList<FieldUnit> units, Func<int, int?> state, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(flag);
        var people = units.Where(unit => unit.Says == NearbyKind.Person).ToList();
        var roles = new Dictionary<FieldUnit, QuestRole>();
        foreach (var spot in spots.Where(spot => spot.Field == field))
        {
            var role = (spot.Gives.Any(offer => Open(offer, state, flag)) ? QuestRole.Gives : QuestRole.None) |
                (spot.Takes.Any(quest => state(quest) is 2 or 3) ? QuestRole.Takes : QuestRole.None);
            if (role != QuestRole.None && Nearest(spot, people) is { } person)
            {
                roles[person] = roles.GetValueOrDefault(person) | role;
            }
        }
        return roles.Count == 0 ? _ => QuestRole.None : unit => roles.GetValueOrDefault(unit);
    }

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static QuestPeople Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(QuestPeople).Assembly.GetManifestResourceStream(QuestGivers.Resource);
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

    /// <summary>The quest people in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks
    /// the schema.</summary>
    public static QuestPeople Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var quests = root.GetProperty("quests").EnumerateArray().Select(Read).ToList();
            var result = new List<Spot>();
            foreach (var quest in quests)
            {
                foreach (var person in quest.People.Where(person => person.At.Count > 0))
                {
                    result.Add(new Spot(person.Field, person.At,
                        quest.Accepts.Contains(person.Script) ? [quest.Offer] : [],
                        [.. quests.Where(other => other.TurnIns.Contains(person.Script)).Select(other => other.Offer.Quest)]));
                }
            }
            var gives = quests.Where(quest => quest.Accepts.Contains(ClerkScript)).Select(quest => quest.Offer).ToList();
            var takes = quests.Where(quest => quest.TurnIns.Contains(ClerkScript)).Select(quest => quest.Offer.Quest).ToList();
            foreach (var clerk in root.GetProperty("clerks").EnumerateArray())
            {
                result.Add(new Spot(clerk.GetProperty("field").GetString() ?? throw Refused("a clerk has no field"),
                    [Ground(clerk.GetProperty("at"))], gives, takes));
            }
            return new QuestPeople(result);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException
            or IndexOutOfRangeException)
        {
            throw Refused(e.Message);
        }
    }

    internal static Quest Read(JsonElement quest)
    {
        var id = quest.GetProperty("id").GetInt32();
        var opens = quest.GetProperty("opens");
        var shows = ShowKeys.Select(key => OptionalFlag(opens.GetProperty(key)))
            .OfType<int>().ToList();
        var hidden = opens.GetProperty("hidden").EnumerateArray()
            .Select(pair => (OptionalFlag(pair[0]), OptionalFlag(pair[1]))).ToList();
        var offer = new Offer(id, shows, OptionalFlag(opens.GetProperty("leaves")), hidden);
        var giver = quest.GetProperty("giver");
        var people = giver.ValueKind != JsonValueKind.Object ? [] : giver.GetProperty("people").EnumerateArray()
            .Where(person => !person.TryGetProperty("spawns", out var spawns) || spawns.ValueKind != JsonValueKind.False)
            .Select(person => new Person(
                person.GetProperty("field").GetString() ?? throw Refused($"quest {id}: a giver has no field"),
                "npc/" + person.GetProperty("script").GetString(),
                [.. person.GetProperty("at").EnumerateArray().Select(Ground)]))
            .ToList<Person>();
        return new Quest(offer, people, Scripts(quest.GetProperty("starts"), "accept"),
            Scripts(quest.GetProperty("ends"), "turnIn"));
    }

    private static HashSet<string> Scripts(JsonElement steps, string key) =>
        [.. steps.GetProperty(key).EnumerateArray().Select(step => step.GetProperty("script").GetString() ?? "")];

    internal static bool Open(Offer offer, Func<int, int?> state, Func<int, bool?> flag) =>
        state(offer.Quest) is 0 or 1 &&
        offer.Shows.All(shown => flag(shown) == true) &&
        (offer.Hides is not { } hides || flag(hides) == false) &&
        offer.Hidden.All(pair => Shows(pair, flag));

    // A hiding pair hides while its first flag is on and its second off, a missing one counting as on in the first
    // place and off in the second (PlacementGates.Hidden); shown only when the flags read say it doesn't hide.
    private static bool Shows((int? On, int? Off) pair, Func<int, bool?> flag)
    {
        var on = pair.On is { } first ? flag(first) : true;
        var off = pair.Off is { } second ? flag(second) is { } read ? (bool?)!read : null : true;
        return on == false || off == false;
    }

    private static FieldUnit? Nearest(Spot spot, List<FieldUnit> people) =>
        people.Select(person => (Person: person, Distance: spot.At.Min(at => Ground(at, person))))
            .Where(near => near.Distance <= Reach * Reach)
            .OrderBy(near => near.Distance)
            .Select(near => near.Person)
            .FirstOrDefault();

    private static float Ground(Vector2 at, FieldUnit unit) =>
        ((at.X - unit.X) * (at.X - unit.X)) + ((at.Y - unit.Z) * (at.Y - unit.Z));

    // A position [x, y, z] across the ground: x and z.
    private static Vector2 Ground(JsonElement at) => new((float)at[0].GetDouble(), (float)at[2].GetDouble());

    private static int? OptionalFlag(JsonElement flag) =>
        flag.ValueKind == JsonValueKind.Null ? null
        : flag.GetString() is ['0', 'x', .. var digits] &&
            int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw Refused($"\"{flag}\" is not a flag such as 0x117b");

    private static FormatException Refused(string why) => new($"{QuestGivers.FileName}: {why}");

    // A quest's offer: its id, the flags that must be on, the one that must be off and the hiding pairs for its giver
    // to offer it.
    internal sealed record Offer(int Quest, IReadOnlyList<int> Shows, int? Hides, IReadOnlyList<(int? On, int? Off)> Hidden);

    internal sealed record Person(string Field, string Script, IReadOnlyList<Vector2> At);

    internal sealed record Quest(Offer Offer, IReadOnlyList<Person> People, HashSet<string> Accepts, HashSet<string> TurnIns);

    private sealed record Spot(string Field, IReadOnlyList<Vector2> At, IReadOnlyList<Offer> Gives, IReadOnlyList<int> Takes);
}
