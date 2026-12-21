using System.Globalization;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>One event that sets an objective row's next flag (#1870's <c>row-setters.json</c>): how the player sets it
/// off (<c>walk-in</c>, <c>interact</c>, <c>talk</c>, <c>entry</c>, <c>calendar</c> and others), on which field and
/// thing (<paramref name="Names"/>: the placed volumes, doors or NPCs; <paramref name="Key"/>: the volume's function,
/// the door's or NPC script's name), and the flags it needs set and unset. <paramref name="CallsCalendar"/> marks a field
/// event that only calls the calendar, which then ends a row no field event ends (<see cref="RealWalks.Plan"/>).
/// <paramref name="When"/> is a calendar step's slot, such as <c>06-03 asa</c>.</summary>
public sealed record RowSetter(
    string Id, string Trigger, string? Field, string? Thing, string? Key, IReadOnlyList<string> Names,
    IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff, bool CallsCalendar = false, string? When = null)
{
    /// <summary>How a walk sets it off, or null when no walk can: a calendar step, a scene, a menu and the rest. A call
    /// in a field's entry script's arrival function (<c>fini_0156_009.cnut:post_fadein_init</c>, row 51) runs on
    /// arrival, as <see cref="StoryData.Events"/> reads it (#2351).</summary>
    public TriggerKind? Walk => Field is null ? null : Trigger switch
    {
        "walk-in" => TriggerKind.WalkIn,
        "interact" or "talk" => TriggerKind.Interact,
        "entry" => TriggerKind.Entry,
        "call" when StoryData.EntryFunction(Id) is not null => TriggerKind.Entry,
        _ => null,
    };

    /// <summary>Whether placed thing <paramref name="thing"/> (a volume's, door's or NPC's name, or a volume's
    /// <paramref name="function"/>) is this event's.</summary>
    public bool Is(string thing, string? function) =>
        Names.Contains(thing) || thing == Key || (function is not null && function == Key);
}

/// <summary>One field objective row of chapter 1 (#1870): the flag that makes it current, the flag that ends it, and
/// the events that set that flag.</summary>
public sealed record StoryRow(int Row, int Starts, int EndedBy, int? Later, IReadOnlyList<RowSetter> Setters)
{
    /// <summary>The flag a walk of this row must set: <see cref="EndedBy"/>, or <see cref="Later"/> when no event sets
    /// that.</summary>
    public int Target => Later ?? EndedBy;
}

/// <summary>An event of <c>story-triggers.json</c> (#1870): on a field's volume, door or entry, while its flags allow,
/// it sets flags. <paramref name="Step"/> is the story step flag it fires before, or null. <paramref name="Calendar"/>:
/// its block calls <c>SeqCallCalendar()</c> (<c>story-events.json</c>'s <c>calendar</c>). <paramref name="CalledWith"/>:
/// when that call is on one branch of the block, the flags set on that same branch (<c>branches</c>, #2326); null when
/// it runs every time the block does. <paramref name="Id"/>: the event's id in <c>story-events.json</c>, or null.
/// <paramref name="Loads"/>: the maps and arrival positions its block loads every time it runs (<c>loads</c>, #2377), as
/// map 568's <c>post_fadein_init</c> loads map 566's position 0; null for none.</summary>
public sealed record StoryTriggerRecord(
    string Field, string Kind, string? Function, IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff,
    IReadOnlyList<int> Sets, int? Step = null, bool Calendar = false, IReadOnlyList<int>? CalledWith = null, string? Id = null,
    IReadOnlyList<MapCall>? Loads = null)
{
    /// <summary>Whether the run of the event that sets <paramref name="flag"/> calls the calendar too.</summary>
    public bool CallsCalendarWith(int flag) => Calendar && (CalledWith ?? Sets).Contains(flag);

    /// <summary>Whether it is a helper its thing's own function calls (<c>calledBy</c>, #2397), so it runs after that
    /// function and reads what it set: the fourth talk of map 212 sets its own flag, then the helper finds all four.
    /// </summary>
    public bool After { get; init; }

    /// <summary>The flags it clears; the walk applies a won battle's only (#2397: map 189's <c>e_2</c> clears the
    /// <c>0x2d4a</c> that bars the next lever).</summary>
    public IReadOnlyList<int> Clears { get; init; } = [];

    /// <summary>The entry-script functions it registers as the battle its enemies start (<c>registers</c>, #2397),
    /// taken as fought and won right after it: <c>fight</c> records of its field.</summary>
    public IReadOnlyList<string> Fights { get; init; } = [];
}

/// <summary>Reads #1870's story data: <c>data/objectives/row-setters.json</c> (format 1, game build 548ddc95…) and
/// <c>story-triggers.json</c>.</summary>
public static class StoryData
{
    /// <summary>The rows of <paramref name="path"/> that something ends: the table's last row, whose <c>endedBy</c> is
    /// null (#2226), has nothing to walk to.</summary>
    public static IReadOnlyList<StoryRow> Rows(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        if (file.RootElement.GetProperty("format").GetInt32() != 1)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)}: format isn't 1");
        }
        return [.. file.RootElement.GetProperty("rows").EnumerateArray()
            .Where(row => row.GetProperty("endedBy").ValueKind == JsonValueKind.String)
            .Select(row => new StoryRow(
            row.GetProperty("row").GetInt32(),
            Flag(row.GetProperty("starts")),
            Flag(row.GetProperty("endedBy")),
            row.TryGetProperty("later", out var later) && later.ValueKind == JsonValueKind.String ? Flag(later) : null,
            [.. row.GetProperty("setters").EnumerateArray().Select(setter => new RowSetter(
                Text(setter, "id") ?? "", Text(setter, "trigger") ?? "", Text(setter, "field"), Text(setter, "object"),
                Text(setter, "key"), Strings(setter, "names"), Flags(setter, "needs"), Flags(setter, "needsOff"),
                When: Text(setter, "when")))]))];
    }

    /// <summary>The events of <paramref name="path"/> (<c>story-triggers.json</c>).</summary>
    public static IReadOnlyList<StoryTriggerRecord> Triggers(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        return [.. file.RootElement.GetProperty("triggers").EnumerateArray()
            .Where(trigger => Text(trigger, "field") is not null)
            .Select(trigger => new StoryTriggerRecord(
                Text(trigger, "field")!, Text(trigger, "kind") ?? "", Text(trigger, "function"),
                Flags(trigger, "needs"), Flags(trigger, "needsOff"), Flags(trigger, "sets"),
                trigger.TryGetProperty("step", out var step) && step.ValueKind == JsonValueKind.String ? Flag(step) : null))];
    }

    /// <summary>The walk-in, door and field entry events of <paramref name="path"/>, #1870's <c>story-events.json</c>
    /// (<c>tools/Metaphor.StoryFlags --events</c>, generated from the game's scripts, so never committed): as
    /// <c>collision</c>, <c>door</c> and <c>entry</c> records under the volume's function, the door's name or the entry
    /// script's function, with no step. An entry script's fade-in functions (<c>fini_*.cnut:post_fadein_init</c>) are
    /// listed there as calls. A block several fields' entry scripts share (<c>*:init</c>, no field) is one record per
    /// field of its <c>entryFields</c> (#2349). A gimmick's function, or a gimmick script's helper its records call, is a
    /// <c>gimmick</c> record per record that runs it (#2397). A field's <c>entry_*</c> function that sets a dungeon
    /// flag is a <c>battle</c> record (<see cref="Battle"/>), and one another event registers is a <c>fight</c> record.
    /// A talk, or an NPC script's helper its talk calls, is a <c>talk</c> record per NPC that runs it (#2397).</summary>
    public static IReadOnlyList<StoryTriggerRecord> Events(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        var events = file.RootElement.GetProperty("events").EnumerateArray().ToList();
        var registered = events.Where(story => Text(story, "field") is not null)
            .SelectMany(story => Strings(story, "registers").Select(function => (Field: Text(story, "field")!, Function: function)))
            .ToHashSet();
        return [.. events
            .Select(story => (Story: story, Kind: Placed(story) ?? Fight(story, registered)))
            .Where(pair => pair.Kind is not null && (pair.Kind is "entry" or "battle" or "fight" || Text(pair.Story, "key") is not null))
            .SelectMany(pair => (Text(pair.Story, "field") is { } field ? [field] : Strings(pair.Story, "entryFields"))
                .SelectMany(field => Functions(pair.Story, pair.Kind!).Select(function => new StoryTriggerRecord(
                    field, pair.Kind!, function,
                    Flags(pair.Story, "needs"), Flags(pair.Story, "needsOff"), Flags(pair.Story, "sets"),
                    Calendar: pair.Story.TryGetProperty("calendar", out var calendar) && calendar.ValueKind == JsonValueKind.True,
                    CalledWith: CalledWith(pair.Story), Id: Text(pair.Story, "id"), Loads: Loads(pair.Story))
                {
                    After = Strings(pair.Story, "calledBy").Length > 0,
                    Clears = Flags(pair.Story, "clears"),
                    Fights = Strings(pair.Story, "registers"),
                })))];
    }

    // "fight" for a field's entry-script function another event of that field registers (#2397), else null.
    private static string? Fight(JsonElement story, HashSet<(string Field, string Function)> registered) =>
        Text(story, "id") is { } id && id.Contains("/script/entry/entry_", StringComparison.Ordinal) &&
        Text(story, "field") is { } field && registered.Contains((field, FunctionName(id))) ? "fight" : null;

    /// <summary>By flag, the function names (as <c>DNG_G_D7_2_EN_END</c>) of <paramref name="path"/>'s events that set it
    /// and that <see cref="Events"/> places on no map's thing or entry: a shared library function, or one of a script
    /// no table links. Says why a dungeon stage has no walk (#2397).</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<string>> Unplaced(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        return file.RootElement.GetProperty("events").EnumerateArray()
            .Where(story => Placed(story) is null)
            .SelectMany(story => Flags(story, "sets").Select(flag => (Flag: flag, Name: FunctionName(Text(story, "id") ?? ""))))
            .GroupBy(pair => pair.Flag)
            .ToDictionary(group => group.Key,
                group => (IReadOnlyList<string>)[.. group.Select(pair => pair.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
    }

    /// <summary>Whether the event <paramref name="id"/>, which sets <paramref name="sets"/>, is a battle the dungeon's
    /// story needs won (#2397): a function of a field's <c>entry/entry_*</c> script, which the field's entry script
    /// registers for its enemies (<c>FldEntryEnemyCheckScript_Register</c> with <c>..._AddEnemyTableNo</c>, as
    /// <c>fini_0155_007</c> does for <c>e_1</c>; or a hit script with <c>FldEnemyGetUidByTableNo</c>, as
    /// <c>fini_0157_006</c> does for <c>foe_hit_8</c>, game build 548ddc95), that sets a dungeon flag. Its other
    /// functions (the stealth sections' <c>Hakken</c> and <c>Break</c>) set none and stay out: a walk avoids a fight it
    /// needn't win.</summary>
    internal static bool Battle(string id, IEnumerable<int> sets) =>
        id.Contains("/script/entry/entry_", StringComparison.Ordinal) && !id.StartsWith("*:", StringComparison.Ordinal) &&
        sets.Any(flag => flag >= DungeonMissionFlags.FirstFlag && flag < DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows);

    // The record kind an event is placed as, or null when it is placed on nothing.
    private static string? Placed(JsonElement story) => (Text(story, "trigger"), Text(story, "object")) switch
    {
        ("walk-in", "volume") => "collision",
        ("interact", "door") => "door",
        ("interact", "volume") => "prompt",
        ("gimmick", "gimmick") => "gimmick",
        ("talk", "npc") => "talk",
        ("entry" or "call", _) when EntryFunction(story) is not null => "entry",
        ("entry", null) when Text(story, "id") is { } id && Battle(id, Flags(story, "sets")) => "battle",
        _ => null,
    };

    // The functions a record of `kind` is filed under: an entry's arrival function, a battle's own, a gimmick's every
    // record that runs it (its names), else its key.
    private static string?[] Functions(JsonElement story, string kind) => kind switch
    {
        "entry" => [EntryFunction(story)],
        "battle" or "fight" => [FunctionName(Text(story, "id")!)],
        "gimmick" or "talk" when Strings(story, "names") is { Length: > 0 } names => [.. names],
        _ => [Text(story, "key")],
    };

    // An event id's function, without its block's number: "...entry_0157_006.cnut:foe_hit_8" gives foe_hit_8.
    private static string FunctionName(string id) =>
        id.Split(':') is [_, var function, ..] ? function.Split('#')[0].Split('~')[0] : id;

    // The maps an event's block loads with constants (story-events.json's `loads`, #2377), or null for none.
    private static MapCall[]? Loads(JsonElement story) =>
        story.TryGetProperty("loads", out var loads) && loads.ValueKind == JsonValueKind.Array && loads.GetArrayLength() > 0
            ? [.. loads.EnumerateArray().Select(load => new MapCall(load.GetProperty("map").GetInt32(), load.GetProperty("position").GetInt32()))]
            : null;

    // The flags an event sets on the branches its calendar call runs with (story-events.json's `branches`, #2326), or null
    // when the call runs every time the block does (`calendarAlways`). A calendar event without `calendarAlways` is from
    // a file older than #2326, whose calls the walk can't place on a branch: it is refused, to be generated again.
    private static int[]? CalledWith(JsonElement story)
    {
        if (!story.TryGetProperty("calendar", out var calendar) || calendar.ValueKind != JsonValueKind.True)
        {
            return null;
        }
        if (!story.TryGetProperty("calendarAlways", out var always) || always.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new InvalidDataException(
                $"story event {Text(story, "id") ?? Text(story, "key")} has no calendarAlways: generate story-events.json again " +
                "(tools/Metaphor.StoryFlags --events, #2326)");
        }
        return always.ValueKind == JsonValueKind.False && story.TryGetProperty("branches", out var branches) &&
            branches.ValueKind == JsonValueKind.Array
            ? [.. branches.EnumerateArray()
                .Where(branch => branch.TryGetProperty("calendar", out var called) && called.ValueKind == JsonValueKind.True)
                .SelectMany(branch => Flags(branch, "sets")).Distinct()]
            : null;
    }

    // The function of a field's entry script an event's id names ("…/init/fini_0153_021.cnut:post_fadein_init#2:…", or a
    // shared "*:init~2" with entryFields), when it is one that runs on arrival, or null.
    private static string? EntryFunction(JsonElement story) =>
        Text(story, "id") is { } id ? EntryFunction(id, Strings(story, "entryFields").Length > 0) : null;

    /// <summary>The arrival function (<c>init</c>, <c>pre_fadein_init</c>, <c>post_fadein_init</c>) of a field's entry
    /// script that event id <paramref name="id"/> names, or null; <paramref name="shared"/>: a <c>*:</c> block with
    /// entry fields counts too.</summary>
    internal static string? EntryFunction(string id, bool shared = false)
    {
        if (id.Split(':') is not [var script, var function, ..] ||
            !(id.Contains("/init/fini_", StringComparison.Ordinal) || (script == "*" && shared)))
        {
            return null;
        }
        function = function.Split('#')[0].Split('~')[0];
        return function.EndsWith("init", StringComparison.Ordinal) ? function : null;
    }

    private static int Flag(JsonElement value) =>
        int.Parse(value.GetString()!.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string? Text(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string[] Strings(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item => item.GetString() ?? "")]
            : [];

    private static int[] Flags(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(Flag)]
            : [];
}

/// <summary>#1870's story data as a virtual walk's <see cref="IFlagGraph"/> (#1871), for a walk of one chapter 1 row:
/// it starts with every step flag below that row's end set, the flags earlier story triggers set and the chosen
/// event's needs, and applies the row setters'
/// events (each sets its row's <see cref="StoryRow.Target"/>) and the story triggers' (each sets its flags), matched by
/// field and thing while their needed flags are set and their unwanted ones clear.</summary>
public sealed class StoryFlagGraph : IFlagGraph
{
    private readonly IReadOnlyList<StoryRow> rows;
    private readonly IReadOnlyList<StoryTriggerRecord> triggers;
    private readonly Func<int, string?> fieldOf;
    private readonly Func<int, string, string?> functionOf;

    /// <summary>A graph for a walk of <paramref name="row"/> by <paramref name="setter"/> (one of its setters): its
    /// start flags as above. <paramref name="fieldOf"/> names a map's field; <paramref name="functionOf"/> a placed
    /// volume's script function, or null. <paramref name="passed"/> are the events on the start map the walk starts past
    /// (<see cref="RealWalks.Passed"/>): their flags join the start when its flags allow them, except an event that ends
    /// the row.</summary>
    public StoryFlagGraph(
        IReadOnlyList<StoryRow> rows, IReadOnlyList<StoryTriggerRecord> triggers, StoryRow row, RowSetter? setter,
        Func<int, string?> fieldOf, Func<int, string, string?> functionOf, IReadOnlyList<StoryTriggerRecord>? passed = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(triggers);
        ArgumentNullException.ThrowIfNull(row);
        this.rows = rows;
        this.triggers = triggers;
        this.fieldOf = fieldOf;
        this.functionOf = functionOf;
        // Chapter 1's step flags are taken as set in numeric order, so every one below the row's end is set, not only
        // the rows' own: an exit an earlier step closed stays closed. That is mostly the story order
        // (docs/findings/story-order-from-scripts-static.md); a few late ones are set out of it (0x1188, 0x1189 and
        // 0x118c before 0x1187), [NEEDS VERIFICATION] whether that matters to a walk. The steps within the row count
        // as passed on the way to its target map. So are the flags of the story triggers that fire before that step (a
        // dungeon row's flag, an event's done flag), except the setter's own event's.
        var first = rows.Prepend(row).Min(earlier => earlier.Starts);
        var last = rows.Prepend(row).Max(later => Math.Max(later.EndedBy, later.Target));
        var start = new HashSet<int>(Enumerable.Range(first, Math.Max(0, row.EndedBy - first)));
        start.UnionWith(rows.Where(earlier => earlier.Row <= row.Row).Select(earlier => earlier.Starts));
        start.UnionWith(triggers
            .Where(record => record.Step < row.EndedBy && !record.Sets.Contains(row.EndedBy) && !record.Sets.Contains(row.Target))
            .SelectMany(record => record.Sets)
            .Where(flag => flag < row.EndedBy || flag > last));
        // #1871 rows 11-13: a dungeon's volumes below the arrival the walk starts at (f_0153_004's e_2 and e_3 set
        // 0x3c17 and 0x3c18, which place its kind-5 markers) count as walked through on the way up.
        foreach (var record in passed ?? [])
        {
            if (!record.Sets.Contains(row.EndedBy) && !record.Sets.Contains(row.Target) &&
                Allowed(record.Needs, record.NeedsOff, start.Contains))
            {
                // As the triggers' flags above: no later step's, so the walk doesn't start ahead of its story.
                start.UnionWith(record.Sets.Where(flag => flag < row.EndedBy || flag > last));
            }
        }
        start.UnionWith(setter?.Needs ?? []);
        start.ExceptWith(setter?.NeedsOff ?? []);
        start.Remove(row.EndedBy);
        start.Remove(row.Target);
        Start = start;
    }

    /// <summary>A graph for a walk that starts with the flags <paramref name="start"/> (a dungeon stage's,
    /// <see cref="StageWalks"/>), its events <paramref name="rows"/>' setters and <paramref name="triggers"/>.</summary>
    public StoryFlagGraph(
        IReadOnlyList<StoryRow> rows, IReadOnlyList<StoryTriggerRecord> triggers, IReadOnlyCollection<int> start,
        Func<int, string?> fieldOf, Func<int, string, string?> functionOf)
    {
        this.rows = rows;
        this.triggers = triggers;
        this.fieldOf = fieldOf;
        this.functionOf = functionOf;
        Start = start;
    }

    public IReadOnlyCollection<int> Start { get; }

    public Arrival? PlacedOnEntry(int map, Func<int, bool> flags) =>
        fieldOf(map) is { } field && EntryPlacement.Known.FirstOrDefault(known => known.Field == field && known.Applies(flags)) is { } placed
            ? new Arrival(map, placed.X, placed.Y, placed.Z)
            : null;

    /// <summary>The first load of an entry event of map <paramref name="map"/>'s field whose flags allow it: the entry
    /// script moves the player on (#2377, map 568's <c>post_fadein_init</c> to map 566).</summary>
    public MapCall? MovedOnEntry(int map, Func<int, bool> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return fieldOf(map) is { } field
            ? triggers.FirstOrDefault(record => record.Field == field && record.Loads is { Count: > 0 } &&
                Kind(record) == TriggerKind.Entry && Allowed(record.Needs, record.NeedsOff, flags))?.Loads![0]
            : null;
    }

    public IReadOnlyList<FlagChange> Effects(int map, string thing, TriggerKind trigger, Func<int, bool> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        if (fieldOf(map) is not { } field)
        {
            return [];
        }
        var function = functionOf(map, thing);
        var changes = new List<FlagChange>();
        foreach (var row in rows)
        {
            changes.AddRange(row.Setters
                .Where(setter => setter.Field == field && setter.Walk == trigger &&
                    (trigger == TriggerKind.Entry || setter.Is(thing, function)) &&
                    Allowed(setter.Needs, setter.NeedsOff, flags))
                .Select(_ => new FlagChange(row.Target, true)));
        }
        var mine = triggers.Where(record => record.Field == field && Kind(record) == trigger &&
            (trigger == TriggerKind.Entry || record.Function == thing || record.Function == function)).ToList();
        // A battle is fought after the map's entry scripts have run, so what it clears stays clear (map 189's e_1 clears
        // the 0x2d4a its post_fadein_init sets, story-events.json, build 548ddc95).
        var fired = mine.Where(record => !record.After && Allowed(record.Needs, record.NeedsOff, flags))
            .OrderBy(record => record.Kind == "battle").ToList();
        changes.AddRange(fired.SelectMany(Run));
        // A battle an event registers is taken as fought and won right after it: which enemies its table numbers are,
        // and that the player can't slip past them, is [NEEDS VERIFICATION].
        changes.AddRange(fired.SelectMany(record => record.Fights).Distinct(StringComparer.Ordinal)
            .SelectMany(fight => triggers.Where(record => record.Field == field && record.Kind == "fight" && record.Function == fight &&
                Allowed(record.Needs, record.NeedsOff, flags)))
            .SelectMany(Run));
        // A helper runs after the function that calls it, so it reads what that set.
        var after = Then(flags, changes);
        changes.AddRange(mine.Where(record => record.After && Allowed(record.Needs, record.NeedsOff, after)).SelectMany(Run));
        return changes;
    }

    // What a record changes: its sets, then a won battle's clears.
    private static IEnumerable<FlagChange> Run(StoryTriggerRecord record) =>
        record.Sets.Select(flag => new FlagChange(flag, true))
            .Concat(record.Kind is "battle" or "fight" ? record.Clears.Select(flag => new FlagChange(flag, false)) : []);

    // The flags once `changes` have applied, in order.
    private static Func<int, bool> Then(Func<int, bool> flags, IReadOnlyList<FlagChange> changes) =>
        flag => changes.LastOrDefault(change => change.Flag == flag) is { } last ? last.Set : flags(flag);

    /// <summary>A door is used once every flag its events set is set, as <c>f_0153_009</c>'s <c>door_0002</c> sets
    /// <c>0x2b27</c>. That such a door then stands open is [NEEDS VERIFICATION].</summary>
    public bool Used(int map, string door, Func<int, bool> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return fieldOf(map) is { } field &&
            triggers.Where(record => record.Field == field && record.Function == door && Kind(record) == TriggerKind.Interact)
                .ToList() is { Count: > 0 } events &&
            events.All(record => record.Sets.Count > 0 && record.Sets.All(flags));
    }

    // An entry script's init functions (init, post_fadein_init) run on arrival; another function an entry script names
    // is a volume's, which its collision record already covers.
    internal static TriggerKind? Kind(StoryTriggerRecord record) => record.Kind switch
    {
        "collision" => TriggerKind.WalkIn,
        "door" or "prompt" or "gimmick" or "talk" or SneakSections.Stun => TriggerKind.Interact,
        "entry" when record.Function is null || record.Function.EndsWith("init", StringComparison.Ordinal) => TriggerKind.Entry,
        // A battle is taken as fought and won on arrival at its map: which enemies an entry script's table numbers are
        // is [NEEDS VERIFICATION] (docs/findings/stealth-section-discover-script-static.md), so only the map places it.
        "battle" => TriggerKind.Entry,
        _ => null,
    };

    private static bool Allowed(IReadOnlyList<int> needs, IReadOnlyList<int> needsOff, Func<int, bool> flags) =>
        needs.All(flags) && !needsOff.Any(flags);
}
