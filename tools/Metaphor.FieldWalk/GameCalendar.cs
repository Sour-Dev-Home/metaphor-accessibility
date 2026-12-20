using System.Globalization;
using System.Text.Json;

namespace Metaphor.FieldWalk;

/// <summary>A point in the game's calendar (#1871): a month, a day and one of the seven slots the scheduler runs a
/// function for, <c>yoake</c> (0) to <c>shinya</c> (6), in the order of its name table at <c>0x27a7dc8</c>
/// (docs/findings/calendar-schedule-and-time-gates-static.md, game build 548ddc95).</summary>
public readonly record struct GameTime(int Month, int Day, int Slot) : IComparable<GameTime>
{
    /// <summary>The slots' script names, by time index.</summary>
    public static readonly IReadOnlyList<string> SlotNames = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    /// <summary>The evening slot, from which a night's rest starts.</summary>
    public const int Yoru = 5;

    /// <summary>The days a month's scheduler script holds (30 days × 7 slots each).</summary>
    public const int DaysInScript = 30;

    /// <summary>Reads a row setter's <c>when</c>, such as <c>06-03 asa</c>.</summary>
    public static GameTime Parse(string when)
    {
        ArgumentNullException.ThrowIfNull(when);
        if (when.Split(' ') is not [var date, var slot] || date.Split('-') is not [var month, var day] ||
            SlotNames.ToList().IndexOf(slot) is var index && index < 0)
        {
            throw new FormatException($"not a calendar slot: {when}");
        }
        return new(int.Parse(month, CultureInfo.InvariantCulture), int.Parse(day, CultureInfo.InvariantCulture), index);
    }

    /// <summary>The slot after this one: the next day's <c>yoake</c> after <c>shinya</c>.</summary>
    public GameTime Next() => Slot < SlotNames.Count - 1 ? this with { Slot = Slot + 1 }
        : Day < DaysInScript ? new(Month, Day + 1, 0)
        : new(Month + 1, 1, 0);

    /// <summary>Whether it is night: <c>yoru</c> or <c>shinya</c>, when the inn's bed sleeps
    /// (docs/findings/objective-free-days-and-night-static.md).</summary>
    public bool Night => Slot >= Yoru;

    public int CompareTo(GameTime other) => (Month, Day, Slot).CompareTo((other.Month, other.Day, other.Slot));

    public static bool operator <(GameTime a, GameTime b) => a.CompareTo(b) < 0;

    public static bool operator >(GameTime a, GameTime b) => a.CompareTo(b) > 0;

    public static bool operator <=(GameTime a, GameTime b) => a.CompareTo(b) <= 0;

    public static bool operator >=(GameTime a, GameTime b) => a.CompareTo(b) >= 0;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Month:00}-{Day:00} {SlotNames[Slot]}");
}

/// <summary>One played slot of the scheduler (<c>data/calendar/schedule.json</c>, format 2): the flags it sets and clears,
/// the map it places the player on, if any, the functions it calls, and whether it loads a field.</summary>
public sealed record ScheduleSlot(
    GameTime At, IReadOnlyList<int> On, IReadOnlyList<int> Off, int? Places, IReadOnlyList<string> Calls, bool LoadsField = false)
{
    /// <summary>Whether the scheduler's run of slots stops here, with the player in a field: the slot loads one and
    /// doesn't call <c>SeqCallCalendar()</c> itself, as the runner's long-trip mornings do. The scheduler plays the next
    /// slot as each ends, unless the slot asked for a field (docs/findings/calendar-time-movers-static.md).</summary>
    public bool Stops => LoadsField && !Calls.Contains("SeqCallCalendar");

    /// <summary>Whether it starts a scripted trip on the travel map (<c>startSpecialTravel</c>).</summary>
    public bool StartsTravel => Calls.Contains("startSpecialTravel");

    /// <summary>Whether it ends one (<c>endSpecialTravel</c>).</summary>
    public bool EndsTravel => Calls.Contains("endSpecialTravel");
}

/// <summary>The scheduler's played slots (<c>tools/Metaphor.StoryFlags --calendar</c>); a slot not listed plays
/// nothing.</summary>
public sealed class GameSchedule
{
    private readonly Dictionary<GameTime, ScheduleSlot> slots;

    /// <summary>A schedule of <paramref name="played"/>.</summary>
    public GameSchedule(IEnumerable<ScheduleSlot> played)
    {
        ArgumentNullException.ThrowIfNull(played);
        slots = played.ToDictionary(slot => slot.At);
    }

    /// <summary>Reads <paramref name="path"/>. A script <c>schedule_01_MM</c> is month MM. A slot's flags include those it
    /// sets through an engine call (<see cref="EngineFlagSets"/>).</summary>
    public static GameSchedule Load(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        if (file.RootElement.GetProperty("format").GetInt32() != 2)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)}: format isn't 2");
        }
        return new(file.RootElement.GetProperty("slots").EnumerateArray()
            .Where(slot => slot.GetProperty("script").GetString()!.StartsWith("schedule_01_", StringComparison.Ordinal))
            .Select(slot => EngineFlagSets.With(new ScheduleSlot(
                new(int.Parse(slot.GetProperty("script").GetString()!.AsSpan("schedule_01_".Length), CultureInfo.InvariantCulture),
                    slot.GetProperty("day").GetInt32(), GameTime.SlotNames.ToList().IndexOf(slot.GetProperty("slot").GetString()!)),
                Flags(slot, "on"), Flags(slot, "off"), Places(slot),
                [.. slot.GetProperty("calls").EnumerateArray().Select(call => call.GetString() ?? "")],
                slot.TryGetProperty("loadsField", out var loads) && loads.GetBoolean()))));
    }

    /// <summary>The slot played at <paramref name="at"/>, or null when it plays nothing.</summary>
    public ScheduleSlot? At(GameTime at) => slots.GetValueOrDefault(at);

    /// <summary>The first slot that sets <paramref name="flag"/>, or null.</summary>
    public ScheduleSlot? Setting(int flag) => slots.Values.Where(slot => slot.On.Contains(flag)).MinBy(slot => slot.At);

    /// <summary>Every played slot before <paramref name="at"/>, latest first.</summary>
    public IEnumerable<ScheduleSlot> Before(GameTime at) =>
        slots.Values.Where(slot => slot.At < at).OrderByDescending(slot => slot.At);

    /// <summary>Every played slot from <paramref name="at"/> on, earliest first.</summary>
    public IEnumerable<ScheduleSlot> From(GameTime at) =>
        slots.Values.Where(slot => slot.At >= at).OrderBy(slot => slot.At);

    // "map 138 position 0"
    private static int? Places(JsonElement slot) =>
        slot.GetProperty("places").EnumerateArray().Select(place => place.GetString()!.Split(' '))
            .Where(parts => parts is ["map", _, ..])
            .Select(parts => (int?)int.Parse(parts[1], CultureInfo.InvariantCulture))
            .FirstOrDefault();

    private static int[] Flags(JsonElement owner, string name) =>
        [.. owner.GetProperty(name).EnumerateArray().Select(flag =>
            int.Parse(flag.GetString()!.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
}

/// <summary>A path of the travel map (#2204, <c>data/travel/</c>): between two points of a region, the fields they lead
/// to, and the story flags that show it. It holds no days: a scripted trip's length is the schedule's, and a free trip's
/// is 1 plus the camps on its route but its first stop and destination (leaving out the first stop is
/// <c>[NEEDS VERIFICATION]</c>: docs/findings/travel-network-static.md#days). The walk takes no free trips.</summary>
public sealed record TravelPath(
    string Region, int From, int To, string? FromField, string? ToField, string? FromName,
    IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff)
{
    /// <summary>Whether it shows while the flags read as <paramref name="flags"/> says.</summary>
    public bool Open(Func<int, bool> flags) => Needs.All(flags) && !NeedsOff.Any(flags);

    /// <summary>Every region's paths in <paramref name="folder"/>.</summary>
    public static IReadOnlyList<TravelPath> Load(string folder)
    {
        var paths = new List<TravelPath>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var root = json.RootElement;
            if (!root.TryGetProperty("routes", out var routes) || !root.TryGetProperty("destinations", out var points))
            {
                continue;
            }
            var region = root.GetProperty("region").GetString()!;
            var byId = points.EnumerateArray().ToDictionary(point => point.GetProperty("id").GetInt32());
            paths.AddRange(routes.EnumerateArray().Select(route =>
            {
                byId.TryGetValue(route.GetProperty("from").GetInt32(), out var from);
                byId.TryGetValue(route.GetProperty("to").GetInt32(), out var to);
                return new TravelPath(
                    region, route.GetProperty("from").GetInt32(), route.GetProperty("to").GetInt32(), Text(from, "field"),
                    Text(to, "field"), Text(from, "name"), Ints(route, "needs"), Ints(route, "needsOff"));
            }));
        }
        return paths;
    }

    private static string? Text(JsonElement owner, string name) =>
        owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int[] Ints(JsonElement owner, string name) => [.. owner.GetProperty(name).EnumerateArray().Select(item => item.GetInt32())];
}
