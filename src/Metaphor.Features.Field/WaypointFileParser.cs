using System.Globalization;
using System.Text.Json;
using static Metaphor.Features.Field.ObjectiveData;

namespace Metaphor.Features.Field;

/// <summary>waypoints.json's lists: its waypoints and, when given, its marker gates, menu rows and free rows.</summary>
internal sealed record WaypointFile(
    IReadOnlyList<ObjectiveWaypoint> Waypoints, IReadOnlyList<MarkerGate> Markers, IReadOnlyList<MenuRow> Menus,
    IReadOnlyList<FreeRow> Free)
{
    public static WaypointFile None { get; } = new([], [], [], []);
}

/// <summary>Reads <c>waypoints.json</c> (#652, #1582, #1863) into a <see cref="WaypointFile"/>; split out of
/// <see cref="ObjectiveData"/>, which loads it beside <c>map-to-world.json</c>.</summary>
internal static class WaypointFileParser
{
    /// <summary>The file's lists in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks
    /// the schema. The tests on the shipped file use this strict parse, so a bad draft there fails CI (#2354).</summary>
    public static WaypointFile Parse(string json) => Parse(json, skipped: null);

    /// <summary>As <see cref="Parse(string)"/>, but a waypoint marked <c>"draft": true</c> that breaks the schema is
    /// left out, its problem handed to <paramref name="skipped"/>, rather than the whole file (#2354): one bad draft
    /// would otherwise leave the player no guidance anywhere. Anything else that breaks the schema still throws.
    /// </summary>
    public static WaypointFile Parse(string json, Action<string>? skipped)
    {
        var lists = Lists(json, WaypointsFile, "waypoints", "markers", "menus", "free");
        var waypoints = new List<ObjectiveWaypoint>();
        foreach (var row in lists["waypoints"])
        {
            try
            {
                waypoints.AddRange(Waypoints(row));
            }
            catch (FormatException refused) when (skipped is not null && IsDraft(row))
            {
                skipped($"{refused.Message}; draft left out");
            }
        }
        // A hand-placed waypoint wins over every draft on its field and row (#1097).
        var placed = waypoints.Where(w => !w.Draft).Select(w => (w.Field, w.Row)).ToHashSet();
        waypoints.RemoveAll(w => w.Draft && placed.Contains((w.Field, w.Row)));
        var markers = new List<MarkerGate>();
        foreach (var row in lists.GetValueOrDefault("markers") ?? [])
        {
            Only(row, WaypointsFile, "field", "row", "after", "before", "off");
            var field = ObjectiveData.Field(row, WaypointsFile);
            var index = Row(row, field, "a marker gate");
            markers.Add(new(field, index, Off(row, field) ??
                Gate(row, field) ?? throw Refused(WaypointsFile, $"{field}: a marker gate needs after, before or off")));
        }
        var menus = new List<MenuRow>();
        foreach (var row in lists.GetValueOrDefault("menus") ?? [])
        {
            Only(row, WaypointsFile, "field", "row", "menu", "build");
            var field = ObjectiveData.Field(row, WaypointsFile);
            var name = row.TryGetProperty("menu", out var menu) && menu.ValueKind == JsonValueKind.String
                ? menu.GetString() : null;
            menus.Add(new(field, Row(row, field, "a menu row"),
                name is { Length: > 0 and <= 32 } && name.All(c => char.IsAsciiLetterLower(c) || c == ' ')
                    ? name
                    : throw Refused(WaypointsFile, $"{field}: menu must be the menu's name in lower case, \"rest\"")));
        }
        var free = new List<FreeRow>();
        foreach (var row in lists.GetValueOrDefault("free") ?? [])
        {
            Only(row, WaypointsFile, "field", "row", "after", "build");
            var field = ObjectiveData.Field(row, WaypointsFile);
            _ = Build(row, field);
            free.Add(new(field, Row(row, field, "a free row"), Flag(row, "after", field)));
        }
        return new(waypoints, markers, menus, free);
    }

    // The waypoints one row of the list gives, one per row it covers; throws a FormatException saying what's wrong.
    private static List<ObjectiveWaypoint> Waypoints(JsonElement row)
    {
        Only(row, WaypointsFile, "field", "row", "lastRow", "x", "y", "z", "after", "before", "build", "draft", "within");
        var field = ObjectiveData.Field(row, WaypointsFile);
        var index = Row(row, field, "a waypoint");
        var last = LastRow(row, index, field);
        var x = (float)Number(row, WaypointsFile, "x", field);
        var z = (float)Number(row, WaypointsFile, "z", field);
        float? y = row.TryGetProperty("y", out _) ? (float)Number(row, WaypointsFile, "y", field) : null;
        var (gate, build, draft, room) = (Gate(row, field), Build(row, field), Draft(row, field), Room(row, field));
        return [.. Enumerable.Range(index, last - index + 1)
            .Select(each => new ObjectiveWaypoint(field, each, x, z, gate, y, build, draft, room))];
    }

    // Whether a row of the list says "draft": true, whatever else is wrong with it (#2354).
    private static bool IsDraft(JsonElement row) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty("draft", out var value) &&
        value.ValueKind == JsonValueKind.True;

    private static int Row(JsonElement row, string field, string what) =>
        row.TryGetProperty("row", out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var index) && index >= 0
            ? index
            : throw Refused(WaypointsFile, $"{what} on {field} needs row, the objective's row as a whole number");

    // The last row a waypoint covers (#1097): its lastRow, from its row up to a run of MaxRowRun more, or its row.
    private static int LastRow(JsonElement row, int index, string field) =>
        !row.TryGetProperty("lastRow", out var value) ? index
        : value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var last) && last >= index &&
            last - index <= MaxRowRun
            ? last
            : throw Refused(WaypointsFile, $"{field}: lastRow must be a whole number from row to row + {MaxRowRun}");

    // The room a waypoint serves (#2109): "within": [least x, least z, greatest x, greatest z], or null without one.
    private static WaypointRoom? Room(JsonElement row, string field)
    {
        if (!row.TryGetProperty("within", out var value))
        {
            return null;
        }
        var sides = value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 4
            ? value.EnumerateArray().Select(side =>
                side.ValueKind == JsonValueKind.Number && side.TryGetSingle(out var number) ? number : float.NaN).ToArray()
            : [];
        return sides is [var minX, var minZ, var maxX, var maxZ] && sides.All(float.IsFinite) && minX < maxX && minZ < maxZ
            ? new(minX, minZ, maxX, maxZ)
            : throw Refused(WaypointsFile, $"{field}: within must be [least x, least z, greatest x, greatest z]");
    }

    // Whether the row is a draft (#1097): "draft": true, false without one.
    private static bool Draft(JsonElement row, string field) =>
        row.TryGetProperty("draft", out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => throw Refused(WaypointsFile, $"{field}: draft must be true or false"),
            }
            : false;

    // A marker gate's "off": true (#1871), which leaves the row's markers on the field out whatever the flags; null
    // without one. It stands alone: no after or before beside it.
    private static FlagGate? Off(JsonElement row, string field) =>
        !row.TryGetProperty("off", out var value) ? null
        : value.ValueKind == JsonValueKind.True && !row.TryGetProperty("after", out _) && !row.TryGetProperty("before", out _)
            ? FlagGate.Off
            : throw Refused(WaypointsFile, $"{field}: off must be true, with no after or before");

    // The row's build, the start of a game build's hash ("548ddc95"), or null without one.
    private static string? Build(JsonElement row, string field)
    {
        if (!row.TryGetProperty("build", out var value))
        {
            return null;
        }
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return text is { Length: >= 8 and <= 64 } && text.All(char.IsAsciiHexDigitLower)
            ? text
            : throw Refused(WaypointsFile, $"{field}: build must be a game build's hash in lower-case hex, \"548ddc95\"");
    }

    // The row's after and before, each a dungeon mission flag such as "0x3c0f" or a calendar flag, or null with neither.
    private static FlagGate? Gate(JsonElement row, string field)
    {
        var after = Flag(row, "after", field);
        var before = Flag(row, "before", field);
        if (after is { } from && from == before)
        {
            throw Refused(WaypointsFile, $"{field}: after and before must differ");
        }
        return after is null && before is null ? null : new(after, before);
    }

    private static int? Flag(JsonElement row, string key, string field)
    {
        if (!row.TryGetProperty(key, out var value))
        {
            return null;
        }
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return text is not null && text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var flag) &&
            (CalendarFlags.Has(flag) ||
                (flag >= DungeonMissionFlags.FirstFlag && flag < DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows))
            ? flag
            : throw Refused(WaypointsFile,
                $"{field}: {key} must be a dungeon mission flag, \"0x3c0c\" to \"0x{DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows - 1:x}\", or a calendar flag, \"0x{CalendarFlags.Night:x}\" or \"0x{CalendarFlags.RunnerFree:x}\"");
    }
}
