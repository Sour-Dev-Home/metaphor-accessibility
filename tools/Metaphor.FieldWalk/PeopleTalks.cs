using System.Globalization;
using System.Text.Json;

namespace Metaphor.FieldWalk;

/// <summary>A person's spot of <c>data/people/placements.json</c> as a walk needs it (#1871): the field, the
/// <c>.npc</c> record's name, the talk script and function the table gives it, the flags it is placed between, and
/// where it stands on the ground plane.</summary>
public sealed record PersonSpot(
    string Field, string Name, string Script, string Function, IReadOnlyList<int> From, IReadOnlyList<int> Until, float X = 0,
    float Z = 0);

/// <summary>Who a row's story call is a talk to (#1871 rows 29 and 30): <c>row-setters.json</c> lists some talks as bare
/// calls with no field, because the script that holds them is a person's and no field script calls it. The people
/// tables and follower layout (<c>data/people/placements.json</c>, <c>tools/Metaphor.StoryFlags --people</c>, game build
/// 548ddc95…, docs/findings/people-placements-static.md) name each spot's script and, for a Follower, its function, so a
/// call in that script becomes a talk to the spot placed while the row is current. That talking to the spot runs that
/// function is the tables' reading; their from and until flags are guessed there [NEEDS VERIFICATION]. A spot's time of
/// day, weekday and hiding flags aren't checked: that the person stands there in the slot the walk talks to them in is
/// [NEEDS VERIFICATION] too.</summary>
public sealed class PeopleTalks
{
    // Calls row-setters.json names with no script ("*:function"), with the person's script whose talk calls them, read
    // in the scripts: only npc_0002_001_CLIFF_04's talk01 calls call_e07_011_002m
    // (docs/findings/chapter3-story-steps-static.md, row 30).
    private static readonly Dictionary<string, string> Callers = new(StringComparer.Ordinal)
    {
        ["call_e07_011_002m"] = "npc_0002_001_CLIFF_04",
    };

    // Each list and the key that names its spot's talk script: a people-table row's +0xcc .cnut name, not its +0xec
    // message file (#2358; fldNpcLayout::vf5 at 0x5a37f0, game build 548ddc95, docs/findings/people-placements-static.md
    // "Shopkeepers from the scripts"), and a Follower's script file.
    private static readonly (string List, string Script)[] Lists = [("people", "talkScript"), ("followers", "script")];

    private readonly IReadOnlyList<PersonSpot> spots;
    private readonly int firstStory;
    private readonly int lastStory;

    /// <summary>Over <paramref name="spots"/>, for rows whose story flags run from <paramref name="firstStory"/> to
    /// <paramref name="lastStory"/>.</summary>
    public PeopleTalks(IReadOnlyList<PersonSpot> spots, int firstStory, int lastStory)
    {
        ArgumentNullException.ThrowIfNull(spots);
        this.spots = spots;
        this.firstStory = firstStory;
        this.lastStory = lastStory;
    }

    /// <summary>The spots of <paramref name="json"/> (<c>placements.json</c>, format 1): <c>people</c>, each a
    /// people-table row's talk script (<c>talkScript</c>, not its <c>messages</c> file) and mostly <c>-</c> for its
    /// function, then <c>followers</c>, each a Follower's script file and function.</summary>
    public static IReadOnlyList<PersonSpot> Spots(string json)
    {
        using var file = JsonDocument.Parse(json);
        return [.. Lists
            .Where(list => file.RootElement.TryGetProperty(list.List, out _))
            .SelectMany(list => file.RootElement.GetProperty(list.List).EnumerateArray().Select(spot => new PersonSpot(
                Text(spot, "field"), Text(spot, "name"), Text(spot, list.Script), Text(spot, "function"),
                Flags(spot, "from"), Flags(spot, "until"), At(spot, 0), At(spot, 2))))];
    }

    /// <summary><paramref name="row"/> with a talk setter for each of its calls a placed person's script holds, and each
    /// talk that names several people narrowed to those placed with its function while the row is current; the row as
    /// it is when there is neither.</summary>
    public StoryRow With(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var talks = row.Setters.Where(setter => setter.Trigger == "call" && setter.Field is null)
            .SelectMany(setter => Talks(setter, row.Starts)).ToList();
        var setters = row.Setters.Select(setter => Narrowed(setter, row.Starts)).ToList();
        return talks.Count == 0 && setters.SequenceEqual(row.Setters) ? row : row with { Setters = [.. setters, .. talks] };
    }

    // A talk row-setters.json lists by every person its script stands at (#2347 row 84: npc_0006_006_FOREST_001_01 is
    // both FOREST_06_01's talk01 and FOREST_01's talk02): only those whose spot runs its function while the row is
    // current, or the talk as it is when none or all do.
    private RowSetter Narrowed(RowSetter setter, int starts)
    {
        var colon = setter.Id.IndexOf(':', StringComparison.Ordinal);
        if (setter is not { Trigger: "talk", Field: { } field, Names.Count: > 1 } || colon < 0)
        {
            return setter;
        }
        var script = Path.GetFileNameWithoutExtension(setter.Id[..colon]);
        var function = setter.Id[(colon + 1)..].Split('#')[0];
        var names = spots.Where(spot => spot.Field == field && Path.GetFileNameWithoutExtension(spot.Script) == script &&
                spot.Function == function && setter.Names.Contains(spot.Name) && Placed(spot, starts))
            .Select(spot => spot.Name).Distinct().ToList();
        return names.Count == 0 || names.Count == setter.Names.Count ? setter : setter with { Names = names };
    }

    private IEnumerable<RowSetter> Talks(RowSetter setter, int starts)
    {
        // "COMMON/field/source/script/npc/13_Bardon.cnut:f13_e07_011_001#2:e07_011_001": the script file and function.
        var colon = setter.Id.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return [];
        }
        var file = Path.GetFileName(setter.Id[..colon]);
        var function = setter.Id[(colon + 1)..].Split('#')[0];
        var matches = file == "*"
            ? Callers.TryGetValue(function, out var caller) ? spots.Where(spot => spot.Script == caller) : []
            : spots.Where(spot => spot.Script == file && spot.Function == function);
        return matches.Where(spot => Placed(spot, starts)).Select(spot => new RowSetter(
            $"{spot.Field}:{spot.Name}", "talk", spot.Field, "npc", spot.Script, [spot.Name], setter.Needs, setter.NeedsOff));
    }

    // Placed while the row is current: as a walk takes the story (StoryFlagGraph), every story flag up to the row's start
    // is set and none after; a flag outside the story's is unknown here and taken as allowing.
    private bool Placed(PersonSpot spot, int starts) =>
        spot.From.All(flag => !Story(flag) || flag <= starts) && spot.Until.All(flag => !Story(flag) || flag > starts);

    private bool Story(int flag) => flag >= firstStory && flag <= lastStory;

    private static float At(JsonElement element, int axis) =>
        element.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array ? at[axis].GetSingle() : 0;

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    // A people-table row's "from" and "until" are one flag or null; a Follower's are lists.
    private static int[] Flags(JsonElement element, string name) =>
        !element.TryGetProperty(name, out var value) ? []
        : value.ValueKind == JsonValueKind.String ? Flag(value.GetString())
        : value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray().SelectMany(flag => Flag(flag.ValueKind == JsonValueKind.String ? flag.GetString() : null))]
        : [];

    // One flag, "0x1195"; none for anything else.
    private static int[] Flag(string? hex) =>
        hex is ['0', 'x', .. var digits] && int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flag) ? [flag] : [];
}
