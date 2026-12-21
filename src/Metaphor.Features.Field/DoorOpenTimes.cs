using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>When a door the calendar shuts opens (#2208): "opens at night", "opens in the daytime" or "opens on the
/// 12th", from <c>data/calendar/door-hours.json</c>, which <c>tools/Metaphor.StoryFlags --calendar</c> writes by walking
/// each door script's paths, on game build 548ddc95… (Steam build 18330018;
/// docs/findings/door-opening-times-static.md). A row is said only while the time of day is the row's refusing slot and
/// every flag of the row reads as it says; a date is said only while it is still ahead. A door is matched by where our
/// map data places it. A date or flag that can't be read says nothing. That the door is shut comes from its script, so a
/// door whose state in memory is unread is still said; one seen open isn't. Nothing here has been heard in the game
/// [NEEDS VERIFICATION].</summary>
public sealed class DoorOpenTimes
{
    /// <summary>The file's name.</summary>
    public const string FileName = "door-hours.json";

    private const string Resource = "Metaphor.Features.Field.door-hours.json";

    // The day count of month 1, day 1 of the game's year 1 would be -150: day 0 is month 6, day 1 (GameDate).
    private const int DaysBeforeDayZero = 150;

    private static readonly string[] SlotNames = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    private readonly IReadOnlyList<Row> rows;
    private readonly Func<string, FieldLinks?> fieldOf;
    private readonly Func<GameDate?> today;
    private readonly Func<int, bool?> storyFlag;
    private readonly Func<bool> on;

    private DoorOpenTimes(
        IReadOnlyList<Row> rows, Func<string, FieldLinks?> fieldOf, Func<GameDate?> today, Func<int, bool?> storyFlag,
        Func<bool> on)
    {
        this.rows = rows;
        this.fieldOf = fieldOf;
        this.today = today;
        this.storyFlag = storyFlag;
        this.on = on;
    }

    private sealed record Row(
        string Field, string Door, int Shut, int[] On, int[] Off, int? Opens, int Month, int Day);

    /// <summary>The file built into the assembly; no rows when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static DoorOpenTimes Shipped(
        Func<GameDate?> today, Func<int, bool?> storyFlag, Func<bool> on, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(DoorOpenTimes).Assembly.GetManifestResourceStream(Resource);
        using var reader = new StreamReader(stream ?? Stream.Null);
        try
        {
            return Parse(reader.ReadToEnd(), ShippedField, today, storyFlag, on);
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return new DoorOpenTimes([], ShippedField, today, storyFlag, on);
        }
    }

    /// <summary>The rows in <paramref name="json"/>, the doors placed by <paramref name="fieldOf"/> a field's name, the
    /// date by <paramref name="today"/> and the flags by <paramref name="storyFlag"/>, while <paramref name="on"/>.
    /// Throws a <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static DoorOpenTimes Parse(
        string json, Func<string, FieldLinks?> fieldOf, Func<GameDate?> today, Func<int, bool?> storyFlag, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(fieldOf);
        ArgumentNullException.ThrowIfNull(today);
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(on);
        try
        {
            using var document = JsonDocument.Parse(json);
            var rows = new List<Row>();
            foreach (var row in document.RootElement.GetProperty("doors").EnumerateArray())
            {
                var script = row.GetProperty("script").GetString() ?? "";
                var date = row.GetProperty("date");
                var opens = row.GetProperty("opens").GetString();
                rows.Add(new Row(
                    script.StartsWith("door/door_", StringComparison.Ordinal) ? "f_" + script["door/door_".Length..] : "",
                    row.GetProperty("door").GetString() ?? "", Slot(row.GetProperty("shut").GetString()),
                    Flags(row.GetProperty("on")), Flags(row.GetProperty("off")), opens is null ? null : Slot(opens),
                    date.ValueKind == JsonValueKind.Null ? 0 : date.GetProperty("month").GetInt32(),
                    date.ValueKind == JsonValueKind.Null ? 0 : date.GetProperty("day").GetInt32()));
            }
            return new DoorOpenTimes(rows, fieldOf, today, storyFlag, on);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Refused(e.Message);
        }
    }

    /// <summary>When the door <paramref name="unit"/> of <paramref name="view"/> opens, as words without a capital or a
    /// full stop, or null when the setting is off, the door is open, or the data doesn't show the calendar shutting it
    /// now.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public string? For(FieldView view, FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(unit);
        try
        {
            if (!on() || view.MapId is not { } map || unit.Kind != FieldKind.Door || unit.Door?.Opened == true ||
                today() is not { } date)
            {
                return null;
            }
            var at = new Vector3(unit.X, unit.Y, unit.Z);
            foreach (var row in rows)
            {
                if (row.Shut == date.TimeOfDay && fieldOf(row.Field) is { } field && field.Maps.Contains(map) &&
                    field.DoorAt(at, DoorDestinationsGate.Within)?.Name == row.Door &&
                    row.On.All(flag => storyFlag(flag) == true) && row.Off.All(flag => storyFlag(flag) == false) &&
                    Words(row, date) is { } words)
                {
                    return words;
                }
            }
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? Words(Row row, GameDate date)
    {
        if (row.Opens is { } slot)
        {
            return SlotNames[slot] == "yoru" ? "opens at night" : "opens in the daytime";
        }
        var opening = ((row.Month - 1) * 30) + row.Day - 1 - DaysBeforeDayZero;
        if (opening <= date.DayCount)
        {
            return null;
        }
        return row.Month == date.Month
            ? string.Create(CultureInfo.InvariantCulture, $"opens on the {row.Day}{Suffix(row.Day)}")
            : string.Create(CultureInfo.InvariantCulture, $"opens on month {row.Month}, day {row.Day}");
    }

    private static string Suffix(int day) => (day % 100) switch
    {
        11 or 12 or 13 => "th",
        _ => (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" },
    };

    private static FieldLinks? ShippedField(string name) =>
        name.Split('_') is ["f", var a, var b] &&
        int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var first) &&
        int.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var second)
            ? FieldLinks.For(first, second)
            : null;

    private static int Slot(string? name) =>
        Array.IndexOf(SlotNames, name) is var at and >= 0 ? at : throw Refused($"\"{name}\" is not a time slot");

    private static int[] Flags(JsonElement list) => [.. list.EnumerateArray().Select(flag =>
        flag.GetString() is ['0', 'x', .. var digits] &&
        int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw Refused("a flag is not such as 0x2b30"))];

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
