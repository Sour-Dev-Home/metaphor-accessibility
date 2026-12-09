using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.Features.Field;

/// <summary>Turns a field's 2D icon-point position into world <c>x, z</c> (#652). By default each map's minimap record
/// (<see cref="MiniMapFrameSource"/>, docs/findings/minimap-data-converts-map-points-to-world.md); a field in
/// <c>map-to-world.json</c> (<see cref="FittedMapToWorld"/>) overrides it (<see cref="OverriddenMapToWorld"/>).
/// </summary>
public interface IMapToWorld
{
    /// <summary>Whether the conversion is still being read; asking starts the read if it hasn't started.</summary>
    bool Loading { get; }

    /// <summary>World <c>x, z</c> for point <paramref name="x"/>, <paramref name="y"/> at <paramref name="spot"/>, or
    /// null when there is no conversion there.</summary>
    (float X, float Z)? ToWorld(MapSpot spot, int x, int y);

    /// <summary>Which conversion <paramref name="spot"/> gets, for the dev-mode log: numbers and words, no spaces.</summary>
    string Describe(MapSpot spot);
}

/// <summary>The hand-fitted fields of <paramref name="overrides"/> first, then <paramref name="frames"/> (#652).
/// </summary>
public sealed class OverriddenMapToWorld(FittedMapToWorld overrides, IMapToWorld frames) : IMapToWorld
{
    /// <inheritdoc/>
    public bool Loading => frames.Loading;

    /// <inheritdoc/>
    public (float X, float Z)? ToWorld(MapSpot spot, int x, int y) =>
        overrides.ToWorld(spot, x, y) ?? frames.ToWorld(spot, x, y);

    /// <inheritdoc/>
    public string Describe(MapSpot spot) => overrides.Has(spot.Field) ? overrides.Describe(spot) : frames.Describe(spot);
}

/// <summary>One field's fitted conversion (#652): world <c>x = OriginX + ScaleX × x</c> and
/// <c>z = OriginZ + ScaleZ × y</c>, no rotation. A scale may be negative for an axis that runs the other way.</summary>
public sealed record MapConversion(double OriginX, double OriginZ, double ScaleX, double ScaleZ);

/// <summary>The per-field conversions a contributor fitted from a marker walk, from
/// <c>data/objectives/map-to-world.json</c> (#652): an override for a field whose minimap record turns out wrong. Empty
/// by default.</summary>
public sealed class FittedMapToWorld(IReadOnlyDictionary<string, MapConversion> fields) : IMapToWorld
{
    /// <summary>No conversion for any field.</summary>
    public static FittedMapToWorld Empty { get; } = new(new Dictionary<string, MapConversion>());

    /// <summary>How many fields have one.</summary>
    public int Count => fields.Count;

    /// <inheritdoc/>
    public bool Loading => false;

    /// <summary>Whether field <paramref name="field"/> has one.</summary>
    public bool Has(string field) => fields.ContainsKey(field);

    /// <inheritdoc/>
    public (float X, float Z)? ToWorld(MapSpot spot, int x, int y) =>
        fields.TryGetValue(spot.Field, out var fit)
            ? ((float)(fit.OriginX + (fit.ScaleX * x)), (float)(fit.OriginZ + (fit.ScaleZ * y)))
            : null;

    /// <inheritdoc/>
    public string Describe(MapSpot spot) => Has(spot.Field) ? "override" : "none";
}

/// <summary>A hand-written waypoint for an objective with no marker on a field (#652, ADR 0016): our own data.</summary>
/// <param name="Field">The field, <c>f_0001_001</c>.</param>
/// <param name="Row">The objective table's row it guides to.</param>
/// <param name="X">World <c>x</c>, as the "where am I" log line gives the player's.</param>
/// <param name="Z">World <c>z</c>.</param>
/// <param name="Gate">The dungeon flags it waits for, or null to guide to it whenever its row is current (#1582).</param>
/// <param name="Y">World height, or null to take the player's (#1582): which floor the point is on.</param>
/// <param name="Build">The game build it was logged on, such as <c>548ddc95</c>, or null; a note, not checked.</param>
/// <param name="Draft">Mined from the game's data and not yet walked (#1097). It guides as any waypoint does, but only
/// where no hand-placed waypoint has its field and row.</param>
public sealed record ObjectiveWaypoint(
    string Field, int Row, float X, float Z, FlagGate? Gate = null, float? Y = null, string? Build = null,
    bool Draft = false);

/// <summary>A story-step condition on a target (#1582): open once dungeon mission flag <paramref name="After"/> is set,
/// when given, and until <paramref name="Before"/> is set, when given (<see cref="DungeonMissionFlags"/>). One objective
/// row can have several targets on one map, one per step.</summary>
public sealed record FlagGate(int? After, int? Before)
{
    /// <summary>Whether the target is valid for the flags <paramref name="storyFlag"/> reads. A flag that can't be read
    /// leaves the gate open, so a failed read doesn't take guidance away.</summary>
    public bool IsOpen(Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        return (After is not { } after || storyFlag(after) != false) &&
            (Before is not { } before || storyFlag(before) != true);
    }
}

/// <summary>A condition on the game's own markers for objective row <paramref name="Row"/> on field
/// <paramref name="Field"/> (#1582): out of the guide while the gate is shut, such as a door marker whose step is done.
/// </summary>
public sealed record MarkerGate(string Field, int Row, FlagGate Gate);

/// <summary>The objective guidance's own data (#652), both under <c>data/objectives/</c> in the mod folder:
/// <c>map-to-world.json</c>, fitted conversions that override the minimap records, and <c>waypoints.json</c>, the
/// hand-written waypoints and the gates on the game's markers (#1582). The format is in docs/contributors/how-to/fit-objective-markers.md. A file outside the schema is left out
/// and its problem logged, so the other still loads.</summary>
public sealed partial class ObjectiveData
{
    /// <summary>The conversions' file name.</summary>
    public const string ConversionsFile = "map-to-world.json";

    /// <summary>The waypoints' file name.</summary>
    public const string WaypointsFile = "waypoints.json";

    /// <summary>A file larger than this is left out, so a huge file can't stop the mod's start.</summary>
    public const long MaxFileBytes = 1024 * 1024;

    /// <summary>The most rows past its own one waypoint's <c>lastRow</c> may cover.</summary>
    public const int MaxRowRun = 1000;

    private ObjectiveData(FittedMapToWorld conversions, WaypointFile targets)
    {
        Conversions = conversions;
        Waypoints = targets.Waypoints;
        MarkerGates = targets.Markers;
        MenuRows = targets.Menus;
    }

    /// <summary>The rows that advance through a menu, not a place, from <c>waypoints.json</c>'s optional <c>menus</c>
    /// (#1863).</summary>
    public IReadOnlyList<MenuRow> MenuRows { get; }

    /// <summary>The menu rows in <paramref name="json"/>, a <c>waypoints.json</c>; throws a
    /// <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static IReadOnlyList<MenuRow> ParseMenuRows(string json) => ParseWaypointFile(json).Menus;

    /// <summary>No conversions, no waypoints and no marker gates.</summary>
    public static ObjectiveData Empty { get; } = new(FittedMapToWorld.Empty, WaypointFile.None);

    /// <summary>Each field's fitted conversion.</summary>
    public FittedMapToWorld Conversions { get; }

    /// <summary>The hand-written waypoints, in file order.</summary>
    public IReadOnlyList<ObjectiveWaypoint> Waypoints { get; }

    /// <summary>The conditions on the game's own markers, from <c>waypoints.json</c>'s optional <c>markers</c> (#1582).
    /// </summary>
    public IReadOnlyList<MarkerGate> MarkerGates { get; }

    /// <summary>Both files in <paramref name="folder"/>; a missing one is empty, and one that can't be read or breaks the
    /// schema is empty with its problem handed to <paramref name="problem"/>.</summary>
    public static ObjectiveData Load(string folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(problem);
        var conversions = Read(Path.Combine(folder, ConversionsFile), problem, ParseConversions) ?? FittedMapToWorld.Empty;
        var targets = Read(Path.Combine(folder, WaypointsFile), problem, ParseWaypointFile) ?? WaypointFile.None;
        return new(conversions, targets);
    }

    /// <summary>The conversions in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks
    /// the schema.</summary>
    public static FittedMapToWorld ParseConversions(string json)
    {
        var fields = new Dictionary<string, MapConversion>(StringComparer.Ordinal);
        foreach (var row in Rows(json, ConversionsFile, "maps"))
        {
            Only(row, ConversionsFile, "field", "originX", "originZ", "scaleX", "scaleZ");
            var field = Field(row, ConversionsFile);
            if (!fields.TryAdd(field, new(
                Number(row, ConversionsFile, "originX", field), Number(row, ConversionsFile, "originZ", field),
                Scale(row, "scaleX", field),
                Scale(row, "scaleZ", field))))
            {
                throw Refused(ConversionsFile, $"{field} is there twice");
            }
        }
        return fields.Count == 0 ? FittedMapToWorld.Empty : new(fields);
    }

    /// <summary>The waypoints in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks the
    /// schema.</summary>
    public static IReadOnlyList<ObjectiveWaypoint> ParseWaypoints(string json) => ParseWaypointFile(json).Waypoints;

    /// <summary>The marker gates in <paramref name="json"/>, a <c>waypoints.json</c>; throws a
    /// <see cref="FormatException"/> saying what breaks the schema.</summary>
    public static IReadOnlyList<MarkerGate> ParseMarkerGates(string json) => ParseWaypointFile(json).Markers;

    private static WaypointFile ParseWaypointFile(string json)
    {
        var lists = Lists(json, WaypointsFile, "waypoints", "markers", "menus");
        var waypoints = new List<ObjectiveWaypoint>();
        foreach (var row in lists["waypoints"])
        {
            Only(row, WaypointsFile, "field", "row", "lastRow", "x", "y", "z", "after", "before", "build", "draft");
            var field = Field(row, WaypointsFile);
            var index = Row(row, field, "a waypoint");
            var last = LastRow(row, index, field);
            var x = (float)Number(row, WaypointsFile, "x", field);
            var z = (float)Number(row, WaypointsFile, "z", field);
            float? y = row.TryGetProperty("y", out _) ? (float)Number(row, WaypointsFile, "y", field) : null;
            var (gate, build, draft) = (Gate(row, field), Build(row, field), Draft(row, field));
            for (var each = index; each <= last; each++)
            {
                waypoints.Add(new(field, each, x, z, gate, y, build, draft));
            }
        }
        // A hand-placed waypoint wins over every draft on its field and row (#1097).
        var placed = waypoints.Where(w => !w.Draft).Select(w => (w.Field, w.Row)).ToHashSet();
        waypoints.RemoveAll(w => w.Draft && placed.Contains((w.Field, w.Row)));
        var markers = new List<MarkerGate>();
        foreach (var row in lists.GetValueOrDefault("markers") ?? [])
        {
            Only(row, WaypointsFile, "field", "row", "after", "before");
            var field = Field(row, WaypointsFile);
            var index = Row(row, field, "a marker gate");
            markers.Add(new(field, index,
                Gate(row, field) ?? throw Refused(WaypointsFile, $"{field}: a marker gate needs after or before")));
        }
        var menus = new List<MenuRow>();
        foreach (var row in lists.GetValueOrDefault("menus") ?? [])
        {
            Only(row, WaypointsFile, "field", "row", "menu", "build");
            var field = Field(row, WaypointsFile);
            var name = row.TryGetProperty("menu", out var menu) && menu.ValueKind == JsonValueKind.String
                ? menu.GetString() : null;
            menus.Add(new(field, Row(row, field, "a menu row"),
                name is { Length: > 0 and <= 32 } && name.All(c => char.IsAsciiLetterLower(c) || c == ' ')
                    ? name
                    : throw Refused(WaypointsFile, $"{field}: menu must be the menu's name in lower case, \"rest\"")));
        }
        return new(waypoints, markers, menus);
    }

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

    // The row's after and before, each a dungeon mission flag such as "0x3c0f", or null with neither.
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
            flag >= DungeonMissionFlags.FirstFlag && flag < DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows
            ? flag
            : throw Refused(WaypointsFile,
                $"{field}: {key} must be a dungeon mission flag, \"0x3c0c\" to \"0x{DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows - 1:x}\"");
    }

    // waypoints.json's lists: its waypoints and, when given, its marker gates.
    private sealed record WaypointFile(
        IReadOnlyList<ObjectiveWaypoint> Waypoints, IReadOnlyList<MarkerGate> Markers, IReadOnlyList<MenuRow> Menus)
    {
        public static WaypointFile None { get; } = new([], [], []);
    }

    internal static T? Read<T>(string path, Action<string> problem, Func<string, T> parse)
        where T : class
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            if (new FileInfo(path).Length > MaxFileBytes)
            {
                problem($"{Path.GetFileName(path)}: over {MaxFileBytes} bytes, left out");
                return null;
            }
            return parse(File.ReadAllText(path));
        }
        catch (FormatException refused)
        {
            problem(refused.Message);
            return null;
        }
        catch (Exception failed) when (failed is IOException or UnauthorizedAccessException)
        {
            problem($"{Path.GetFileName(path)}: can't be read ({failed.GetType().Name})");
            return null;
        }
    }

    // The rows of the array named by key, each an object; the file is one object holding only that array.
    private static List<JsonElement> Rows(string json, string fileName, string key) => Lists(json, fileName, key)[key];

    // The rows of the array named by key and of each optional one present, each an object; the file is one object
    // holding only those arrays.
    internal static Dictionary<string, List<JsonElement>> Lists(
        string json, string fileName, string key, params string[] optional)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw Refused(fileName, "isn't JSON");
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(key, out var rows) ||
                rows.ValueKind != JsonValueKind.Array)
            {
                throw Refused(fileName, $"must hold one object with {key}, a list");
            }
            Only(root, fileName, [key, .. optional]);
            var lists = new Dictionary<string, List<JsonElement>>(StringComparer.Ordinal) { [key] = Objects(rows, fileName, key) };
            foreach (var name in optional)
            {
                if (root.TryGetProperty(name, out var more))
                {
                    lists[name] = more.ValueKind == JsonValueKind.Array
                        ? Objects(more, fileName, name)
                        : throw Refused(fileName, $"must hold one object with {name}, a list");
                }
            }
            return lists;
        }
    }

    private static List<JsonElement> Objects(JsonElement rows, string fileName, string key)
    {
        var list = new List<JsonElement>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object)
            {
                throw Refused(fileName, $"each of {key} must be an object");
            }
            list.Add(row.Clone());
        }
        return list;
    }

    internal static string Field(JsonElement row, string fileName) =>
        row.TryGetProperty("field", out var value) && value.ValueKind == JsonValueKind.String &&
        value.GetString() is { } field && FieldPattern().IsMatch(field)
            ? field
            : throw Refused(fileName, "each row needs field, such as f_0001_001");

    private static double Number(JsonElement row, string fileName, string key, string field) =>
        row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number) && double.IsFinite(number)
            ? number
            : throw Refused(fileName, $"{field}: {key} must be a number");

    private static double Scale(JsonElement row, string key, string field) =>
        Number(row, ConversionsFile, key, field) is var scale && scale != 0
            ? scale
            : throw Refused(ConversionsFile, $"{field}: {key} must be a number other than 0");

    internal static void Only(JsonElement element, string fileName, params string[] allowed)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
            {
                throw Refused(fileName, $"holds {property.Name}; only {string.Join(", ", allowed)} are allowed there");
            }
        }
    }

    internal static FormatException Refused(string fileName, string why) => new($"{fileName}: {why}");

    [GeneratedRegex(@"^f_[0-9]{4}_[0-9]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex FieldPattern();
}
