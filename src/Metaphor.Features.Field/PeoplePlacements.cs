using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>One spot of <c>data/people/placements.json</c> (#2191): a people-table row, or a Follower's follower-layout
/// record, with the gates that decide whether the engine places them there now.</summary>
/// <param name="Field">Its field, such as <c>f_0001_001</c>.</param>
/// <param name="Row">A people-table row's index; null for a Follower.</param>
/// <param name="Npc">A Follower's NpcID; null for a people-table row.</param>
/// <param name="At">Where they stand, on the field units' axes.</param>
/// <param name="Gates">When they stand there.</param>
/// <param name="Group">A Follower's follower-layout group; null for a people-table row.</param>
/// <param name="Map">A Follower's map number (<c>MapData.bin</c>'s row); null for a people-table row.</param>
/// <param name="Shop">Whether talking to the person there opens a shop: the placements' <c>shop</c>, set when one of the
/// row's talk functions calls a shop-opening script function in its own script, read statically on game build 548ddc95…
/// (Steam build 18330018; docs/findings/people-placements-static.md, "Shopkeepers from the scripts"). Used by the area
/// overview (#2169); false when the key is missing.</param>
/// <param name="TalkScript">The person's script, the placements' <c>talkScript</c>, such as <c>npc_WEAPON</c>, which every
/// weapon shop's keeper shares (#2526, <see cref="ShopKinds"/>); null for a Follower or a row without one.</param>
public sealed record PersonPlacement(
    string Field, int? Row, int? Npc, Vector3 At, PlacementGates Gates, int? Group = null, int? Map = null,
    bool Shop = false, string? TalkScript = null);

/// <summary>A spot's gates, as <c>docs/findings/people-placements-static.md</c> reads them on game build 548ddc95…
/// (Steam build 18330018). A people-table row's slot, weekday, weather, hiding-flag and day windows and its
/// <see cref="Holiday"/> mode are proven from the engine's own test (<c>0x5a3450</c>); its <see cref="From"/> and
/// <see cref="Until"/>, and every gate of a Follower, are guessed [NEEDS VERIFICATION].</summary>
/// <param name="Slots">The times of day, 0 (<c>yoake</c>) to 6 (<c>shinya</c>), one bit each.</param>
/// <param name="Weekdays">The weekdays 0 to 4, one bit each.</param>
/// <param name="Weather">The four weather groups, one bit each; what each weather value is isn't known.</param>
/// <param name="From">Flags that must all be on.</param>
/// <param name="Until">Flags that must all be off.</param>
/// <param name="Hidden">Flag pairs that hide the spot while the first is on and the second off; a missing one
/// (<c>0xffff</c> in the table, null here) counts as on in the first place and off in the second.</param>
/// <param name="Days">Placed only while the day count is in <c>[from, until)</c>, an open end null; null for no window.
/// </param>
/// <param name="HiddenDays">Hidden while the day count is in any of these <c>[from, until)</c>.</param>
/// <param name="Holiday">The holiday mode, 0 for none.</param>
public sealed record PlacementGates(
    int Slots, int Weekdays, int Weather, IReadOnlyList<int> From, IReadOnlyList<int> Until,
    IReadOnlyList<(int? On, int? Off)> Hidden, (int? From, int? Until)? Days,
    IReadOnlyList<(int? From, int? Until)> HiddenDays, int Holiday)
{
    /// <summary>Every slot: <see cref="Slots"/>' seven bits.</summary>
    public const int AllSlots = 0x7f;

    /// <summary>The day slots, <c>asa</c> to <c>yugata</c> (the people table's <c>+0x7e</c> byte).</summary>
    public const int DaySlots = 0x1e;

    /// <summary>The night slots, <c>yoake</c>, <c>yoru</c> and <c>shinya</c> (its <c>+0x7f</c> byte).</summary>
    public const int NightSlots = 0x61;

    /// <summary>Every weekday: <see cref="Weekdays"/>' five bits.</summary>
    public const int AllWeekdays = 0x1f;

    /// <summary>Every weather group: <see cref="Weather"/>' four bits.</summary>
    public const int AllWeather = 0xf;
}

/// <summary>Where people and Followers stand (#2191, #2247): <c>data/people/placements.json</c>, which
/// <c>tools/Metaphor.StoryFlags --people</c> writes from the game's people tables and follower layout on game build
/// 548ddc95… (Steam build 18330018; docs/findings/people-placements-static.md). Built into the assembly; ids, flags
/// and positions only. Read once, on first use.</summary>
public sealed class PeoplePlacements
{
    /// <summary>The file's name.</summary>
    public const string FileName = "placements.json";

    private const string Resource = "Metaphor.Features.Field.placements.json";

    // The slot names, in the engine's time order 0 to 6 (docs/findings/calendar-schedule-and-time-gates-static.md).
    private static readonly string[] SlotNames = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    private readonly Dictionary<string, List<PersonPlacement>> byField;
    private readonly Dictionary<int, List<PersonPlacement>> byGroup;

    private PeoplePlacements(Dictionary<string, List<PersonPlacement>> byField)
    {
        this.byField = byField;
        byGroup = byField.Values.SelectMany(list => list).Where(spot => spot.Group is not null)
            .GroupBy(spot => spot.Group!.Value).ToDictionary(group => group.Key, group => group.ToList());
    }

    /// <summary>No placements.</summary>
    public static PeoplePlacements Empty { get; } = new([]);

    /// <summary>The spots on field <paramref name="field"/>; none for a field the file doesn't list.</summary>
    public IReadOnlyList<PersonPlacement> On(string field) => byField.TryGetValue(field, out var list) ? list : [];

    /// <summary>The records of follower-layout group <paramref name="group"/>, in every field; none for a group the file
    /// doesn't list.</summary>
    public IReadOnlyList<PersonPlacement> OfGroup(int group) => byGroup.TryGetValue(group, out var list) ? list : [];

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static PeoplePlacements Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(PeoplePlacements).Assembly.GetManifestResourceStream(Resource);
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

    /// <summary>The placements in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks the
    /// schema. A spot without a position is left out; a Follower's record has no weather list, so any weather passes.
    /// </summary>
    public static PeoplePlacements Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 1)
            {
                throw Refused("format must be 1");
            }
            var byField = new Dictionary<string, List<PersonPlacement>>(StringComparer.Ordinal);
            foreach (var row in root.GetProperty("people").EnumerateArray())
            {
                Add(byField, row, row.GetProperty("row").GetInt32(), null, Flags(row, "from"), Flags(row, "until"), null, null);
            }
            if (root.TryGetProperty("followers", out var followers))
            {
                foreach (var row in followers.EnumerateArray())
                {
                    Add(byField, row, null, row.GetProperty("npc").GetInt32(), Flags(row, "from"), Flags(row, "until"),
                        Optional(row, "group"), Optional(row, "map"));
                }
            }
            return new PeoplePlacements(byField);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or
            IndexOutOfRangeException)
        {
            throw Refused(e.Message);
        }
    }

    private static void Add(
        Dictionary<string, List<PersonPlacement>> byField, JsonElement row, int? index, int? npc, int[] from, int[] until,
        int? group, int? map)
    {
        var at = row.GetProperty("at");
        if (at.ValueKind == JsonValueKind.Null)
        {
            return;
        }
        var field = row.GetProperty("field").GetString() ?? throw Refused("a spot without a field");
        var gates = new PlacementGates(
            Slots(row.GetProperty("slots")), Bits(row, "weekdays", 5), row.TryGetProperty("weather", out _) ? Bits(row, "weather", 4) : PlacementGates.AllWeather, from, until,
            row.TryGetProperty("hidden", out var hidden)
                ? [.. hidden.EnumerateArray().Select(pair => (OptionalFlag(pair[0]), OptionalFlag(pair[1])))]
                : [],
            row.TryGetProperty("days", out var days) && days.ValueKind != JsonValueKind.Null ? Window(days) : null,
            row.TryGetProperty("hiddenDays", out var hiddenDays) ? [.. hiddenDays.EnumerateArray().Select(Window)] : [],
            row.TryGetProperty("holiday", out var holiday) ? holiday.GetInt32() : 0);
        if (!byField.TryGetValue(field, out var list))
        {
            byField[field] = list = [];
        }
        list.Add(new PersonPlacement(
            field, index, npc, new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()), gates, group, map,
            row.TryGetProperty("shop", out var shop) && shop.ValueKind == JsonValueKind.True,
            row.TryGetProperty("talkScript", out var script) && script.ValueKind == JsonValueKind.String
                ? script.GetString()
                : null));
    }

    private static int? Optional(JsonElement row, string key) =>
        row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    /// <summary>A <c>slots</c> list's names as <see cref="PlacementGates.Slots"/>' bits; throws a
    /// <see cref="FormatException"/> for a name that isn't a slot. Shared with <see cref="QuestGivers"/>.</summary>
    internal static int Slots(JsonElement slots)
    {
        var bits = 0;
        foreach (var slot in slots.EnumerateArray())
        {
            var at = Array.IndexOf(SlotNames, slot.GetString());
            bits |= at >= 0 ? 1 << at : throw Refused($"\"{slot.GetString()}\" is not a time slot");
        }
        return bits;
    }

    /// <summary>A string of '0' and '1', one per entry in order, such as "11111", as bits; throws a
    /// <see cref="FormatException"/> for another. Shared with <see cref="QuestGivers"/>.</summary>
    internal static int Bits(JsonElement row, string key, int length)
    {
        var text = row.GetProperty(key).GetString();
        if (text is null || text.Length != length || text.Any(c => c is not ('0' or '1')))
        {
            throw Refused($"{key} must be {length} digits 0 or 1");
        }
        var bits = 0;
        for (var i = 0; i < length; i++)
        {
            bits |= text[i] == '1' ? 1 << i : 0;
        }
        return bits;
    }

    // A people-table row's one flag or null, or a Follower's list of flags.
    private static int[] Flags(JsonElement row, string key)
    {
        var value = row.GetProperty(key);
        return value.ValueKind switch
        {
            JsonValueKind.Null => [],
            JsonValueKind.String => [Flag(value.GetString())],
            _ => [.. value.EnumerateArray().Select(flag => Flag(flag.GetString()))],
        };
    }

    private static int? OptionalFlag(JsonElement flag) =>
        flag.ValueKind == JsonValueKind.Null ? null : Flag(flag.GetString());

    private static (int? From, int? Until) Window(JsonElement pair) =>
        (pair[0].ValueKind == JsonValueKind.Null ? null : pair[0].GetInt32(),
         pair[1].ValueKind == JsonValueKind.Null ? null : pair[1].GetInt32());

    private static int Flag(string? hex) =>
        hex is ['0', 'x', .. var digits] &&
        int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var flag)
            ? flag
            : throw Refused($"\"{hex}\" is not a flag such as 0x117b");

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
