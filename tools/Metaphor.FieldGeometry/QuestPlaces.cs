using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A place found for a quest target the quest's sites and people don't place (#2426): the field, where, the
/// kind of evidence (<see cref="QuestPlaces"/>' constants) and what it came from.</summary>
public sealed record QuestPlace(string Field, Vector3 At, string Evidence, string From);

/// <summary>The tables <see cref="QuestPlaces"/> joins: the fields with a world model file, the field enemy placement
/// rows by index, the chest rows, and the travel map's fields, whose scripts name a way to a quest, not its place.</summary>
public sealed record QuestPlaceTables(IReadOnlyList<string> Fields, IReadOnlyList<EnemyPlacement> Enemies,
    IReadOnlyList<ChestRow> Chests, IReadOnlySet<string>? TravelMaps = null);

/// <summary>Places a quest target from the scripts that name it (#2426, docs/findings/side-quests-static.md). An
/// anchor is a function of a field's script or a person's script (<c>npc/</c>) that names the quest by a constant in a
/// <see cref="TargetCalls"/> call, or gives the quest's needed item (<c>AddBagItem</c> with a positive count,
/// <c>ItemGetWindowEventOpen</c>); a function of one name with the same such calls in <see cref="QuestSites.SharedAt"/>
/// or more scripts is a copied helper and left out, as are the quest's own people's scripts and the travel map's. From
/// an anchor:
/// <list type="bullet">
/// <item><see cref="Person"/>: a person's script, at each person the world model gives that script or name;</item>
/// <item><see cref="Volume"/>: a collision script's function, at each volume whose function reaches it through the
/// script's own calls;</item>
/// <item>what the anchor's calls name, in its stretch between other quests' calls and the script's own functions it
/// calls there: a door by its resource id (<see cref="Door"/>), a gimmick by its layout name (<see cref="Gimmick"/>), a
/// person by table number (<see cref="Person"/>), an enemy placement row (<see cref="Spawn"/>), a chest row
/// (<see cref="Chest"/>).</item>
/// </list>
/// Besides, a chest row holding the needed item (<see cref="Chest"/>). With none of these, the first anchor's field,
/// else the destination, gives its first arrival as a fallback (<see cref="Arrival"/>). What each call takes is read from
/// the names and the data only [NEEDS VERIFICATION]. On game build 548ddc95… (Steam build 18330018).</summary>
public sealed class QuestPlaces
{
    /// <summary>A person the world model places.</summary>
    public const string Person = "person";

    /// <summary>A collision volume.</summary>
    public const string Volume = "volume";

    /// <summary>A door.</summary>
    public const string Door = "door";

    /// <summary>A gimmick or other layout object.</summary>
    public const string Gimmick = "gimmick";

    /// <summary>A field enemy spawn.</summary>
    public const string Spawn = "spawn";

    /// <summary>A chest.</summary>
    public const string Chest = "chest";

    /// <summary>The field's first arrival: a fallback, not the target itself.</summary>
    public const string Arrival = "arrival";

    /// <summary>The calls whose constant first argument names the quest an anchor serves: reads, ready, report and
    /// progression, not the accept calls (an accept stands at the giver).</summary>
    public static IReadOnlySet<string> TargetCalls { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Quest_GetStatus", "Quest_GetProgression", "Quest_GetRemainDays", "Quest_SetState_ReadyToDebrief",
        "Quest_SetState_Completed", "Quest_SetProgression", "Quest_AdvanceProgression", "Quest_SetDestinationOpen",
        "REPORT_QUEST", "Quest_Clear", "Bounty_Clear",
    };

    /// <summary>How deep a volume's function may call before it reaches the anchor.</summary>
    public const int VolumeDepth = 3;

    private const string ScriptRoot = "COMMON/field/source/script/";
    private const string PeopleFolder = "npc/";
    private const string BagCall = "AddBagItem";
    private const string GetWindowCall = "ItemGetWindowEventOpen";
    private const string DoorCall = "FldDoorGetUidByResrcUid";
    private const string GimmickCall = "FldGmcGetUidByLayoutName";
    private const string TableNpcCall = "FldNpcGetUidByTableNo";
    private const string EnemyRowCall = "FldSaveEntryEnemyCheckScript_AddEnemyTableNo";
    private const string ChestRowCall = "FldSaveEntryGimmickDestination_Register";

    private static readonly string[] Order = [Person, Volume, Door, Gimmick, Spawn, Chest, Arrival];

    // Each field or person script's functions with their calls, in the script's order.
    private readonly Dictionary<string, Dictionary<string, IReadOnlyList<ScriptCall>>> byScript;

    private QuestPlaces(Dictionary<string, Dictionary<string, IReadOnlyList<ScriptCall>>> byScript) => this.byScript = byScript;

    /// <summary>The field and person scripts among <paramref name="paths"/>, read through <paramref name="read"/>.</summary>
    public static QuestPlaces Read(IEnumerable<string> paths, Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(read);
        var byScript = new Dictionary<string, Dictionary<string, IReadOnlyList<ScriptCall>>>(StringComparer.Ordinal);
        foreach (var path in paths.Where(p => p.StartsWith(ScriptRoot, StringComparison.Ordinal) && p.EndsWith(".cnut", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            var name = path[ScriptRoot.Length..^".cnut".Length];
            if ((!name.StartsWith(PeopleFolder, StringComparison.Ordinal) && QuestSites.FieldOf(name) is null) ||
                read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var calls = new Dictionary<string, IReadOnlyList<ScriptCall>>(StringComparer.Ordinal);
            foreach (var f in functions.Where(f => f.Name is not null))
            {
                calls.TryAdd(f.Name!, ScriptCallArgs.Read(f));
            }
            byScript[name] = calls;
        }
        return new(byScript);
    }

    /// <summary>The places for <paramref name="quest"/>, which needs item <paramref name="needs"/> (null for none),
    /// leaving out its people's scripts (<paramref name="people"/>, <c>npc/…</c>), with the world model's field entries
    /// (<paramref name="world"/>) and <paramref name="tables"/>; with none, why.</summary>
    public (IReadOnlyList<QuestPlace> Places, string? Reason) For(int quest, int? needs, IEnumerable<string> people,
        string? destination, Func<string, JsonElement?> world, QuestPlaceTables tables)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        var skip = tables.TravelMaps ?? new HashSet<string>(StringComparer.Ordinal);
        var own = people.ToHashSet(StringComparer.Ordinal);
        bool Names(ScriptCall c) => TargetCalls.Contains(c.Name) && c.Number(0) == quest;
        bool Gives(ScriptCall c) => needs is { } item && c.Number(0) == item &&
            ((c.Name == BagCall && c.Number(1) > 0) || c.Name == GetWindowCall);
        var anchors = byScript.Where(s => !own.Contains(s.Key) && (QuestSites.FieldOf(s.Key) is not { } f || !skip.Contains(f)))
            .SelectMany(s => s.Value.Where(f => f.Value.Any(c => Names(c) || Gives(c))).Select(f => (Script: s.Key, Function: f.Key)))
            .ToList();
        // A copied helper: the same function name with the same quest calls in several scripts.
        string Key(string script, string function) => function + ":" + string.Join(",",
            byScript[script][function].Where(c => Names(c) || Gives(c)).Select(c => c.Name));
        var copies = anchors.GroupBy(a => Key(a.Script, a.Function), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        anchors = [.. anchors.Where(a => copies[Key(a.Script, a.Function)] < QuestSites.SharedAt)];

        var places = new List<QuestPlace>();
        foreach (var (script, function) in anchors)
        {
            var from = $"{script} {function}";
            if (script.StartsWith(PeopleFolder, StringComparison.Ordinal))
            {
                var name = script[PeopleFolder.Length..];
                places.AddRange(tables.Fields.SelectMany(f => Objects(world(f), "npc", o => Text(o, "script") == name || Text(o, "name") == name)
                    .Select(at => new QuestPlace(f, at, Person, from))));
                continue;
            }
            var field = QuestSites.FieldOf(script)!;
            var entry = world(field);
            if (script.StartsWith("collision/", StringComparison.Ordinal))
            {
                var reaching = Callers(script, function);
                places.AddRange(Items(entry, "volumes").Where(v => Text(v, "function") is { } f && reaching.Contains(f))
                    .SelectMany(v => At(v)).Select(at => new QuestPlace(field, at, Volume, from)));
            }
            foreach (var c in Stretch(script, function, quest, Names, Gives))
            {
                places.AddRange(Named(c, field, entry, world, tables).Select(p => p with { From = $"{from}: {p.From}" }));
            }
        }
        if (needs is { } needed)
        {
            places.AddRange(tables.Chests.Where(r => r.Item == needed).SelectMany(r =>
                Objects(world(r.Field), "chest", o => Number(o, "id") == r.Chest)
                    .Select(at => new QuestPlace(r.Field, at, Chest, Inv($"chest row {r.Row}: item {QuestSites.Hex(needed)}")))));
        }
        if (places.Count == 0)
        {
            var field = anchors.Select(a => QuestSites.FieldOf(a.Script)).FirstOrDefault(f => f is not null) ?? destination;
            if (field is null)
            {
                return ([], "no script names it by a constant and it has no destination map");
            }
            var arrival = Items(world(field), "arrivals").Where(a => At(a).Any() && Number(a, "index") is not null)
                .OrderBy(a => Number(a, "index")).FirstOrDefault();
            if (arrival.ValueKind == JsonValueKind.Undefined)
            {
                return ([], world(field) is null ? $"nothing places it, and {field} has no world model file"
                    : $"nothing places it, and {field} has no arrival");
            }
            places.Add(new(field, QuestSites.Vec(arrival.GetProperty("at")), Arrival,
                Inv($"arrival {arrival.GetProperty("index").GetInt32()} of {(field == destination ? "its destination" : "its scripts' field")}, a fallback")));
        }
        return ([.. places.DistinctBy(p => (p.Field, p.At, p.Evidence))
            .OrderBy(p => System.Array.IndexOf(Order, p.Evidence)).ThenBy(p => p.Field, StringComparer.Ordinal)
            .ThenBy(p => p.From, StringComparer.Ordinal).ThenBy(p => p.At.X).ThenBy(p => p.At.Z)], null);
    }

    // The anchor and the script's functions that reach it through the script's own calls, up to VolumeDepth deep.
    private HashSet<string> Callers(string script, string function)
    {
        var functions = byScript[script];
        var reaching = new HashSet<string>(StringComparer.Ordinal) { function };
        var edge = new HashSet<string>(reaching, StringComparer.Ordinal);
        for (var depth = 0; depth < VolumeDepth && edge.Count > 0; depth++)
        {
            edge = [.. functions.Where(f => !reaching.Contains(f.Key) && f.Value.Any(c => edge.Contains(c.Name))).Select(f => f.Key)];
            reaching.UnionWith(edge);
        }
        return reaching;
    }

    // The anchor's calls that serve this quest: the whole function when it names no other quest, else those from each
    // of its own calls to the next call naming another; then the calls of the script's own functions called there that
    // name no other quest.
    private IEnumerable<ScriptCall> Stretch(string script, string function, int quest, Func<ScriptCall, bool> names,
        Func<ScriptCall, bool> gives)
    {
        var functions = byScript[script];
        var calls = functions[function];
        bool Other(ScriptCall c) => (TargetCalls.Contains(c.Name) || QuestScripts.AcceptCalls.Contains(c.Name)) &&
            c.Number(0) is { } n && n != quest;
        if (!calls.Any(Other))
        {
            return calls.Concat(Callees(calls));
        }
        var keep = new bool[calls.Count];
        for (var i = 0; i < calls.Count; i++)
        {
            if (!names(calls[i]) && !gives(calls[i]))
            {
                continue;
            }
            for (var j = i; j < calls.Count && !Other(calls[j]); j++)
            {
                keep[j] = true;
            }
        }
        var stretch = calls.Where((_, i) => keep[i]).ToList();
        return stretch.Concat(Callees(stretch));

        // The script's own functions called there, but not one that names another quest itself.
        IEnumerable<ScriptCall> Callees(IEnumerable<ScriptCall> those) => those
            .Where(c => c.Name != function && functions.TryGetValue(c.Name, out var callee) && !callee.Any(Other))
            .SelectMany(c => functions[c.Name]);
    }

    // What one call names, placed.
    private static IEnumerable<QuestPlace> Named(ScriptCall c, string field, JsonElement? entry, Func<string, JsonElement?> world,
        QuestPlaceTables tables)
    {
        switch (c.Name)
        {
            case DoorCall when c.Number(0) is { } door:
                return Items(entry, "doors").Where(d => Number(d, "id") == door).SelectMany(At)
                    .Select(at => new QuestPlace(field, at, Door, Inv($"door {door}")));
            case GimmickCall when c.Text(0) is { } name:
                return Objects(entry, null, o => Text(o, "name") == name).Select(at => new QuestPlace(field, at, Gimmick, name));
            case TableNpcCall when c.Number(0) is { } npc:
                return Objects(entry, "npc", o => Number(o, "id") == npc).Select(at => new QuestPlace(field, at, Person, Inv($"person {npc}")));
            case EnemyRowCall when c.Number(1) is { } row && row >= 0 && row < tables.Enemies.Count:
                var spawn = tables.Enemies[(int)row];
                return Objects(world(spawn.Field), "enemy", o => Number(o, "id") == spawn.Spawn)
                    .Select(at => new QuestPlace(spawn.Field, at, Spawn, Inv($"enemy row {row}, spawn {spawn.Spawn}, encounter {spawn.Encounter}")));
            case ChestRowCall when c.Number(1) is { } chestRow:
                return tables.Chests.Where(r => r.Row == chestRow).SelectMany(r => Objects(world(r.Field), "chest", o => Number(o, "id") == r.Chest)
                    .Select(at => new QuestPlace(r.Field, at, Chest, Inv($"chest row {chestRow}"))));
            default:
                return [];
        }
    }

    private static IEnumerable<JsonElement> Items(JsonElement? entry, string name) =>
        entry is { } e && e.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().AsEnumerable() : Enumerable.Empty<JsonElement>();

    // The positions of a field's objects of a kind (any kind for null) that match.
    private static IEnumerable<Vector3> Objects(JsonElement? entry, string? kind, Func<JsonElement, bool> match) =>
        Items(entry, "objects").Where(o => (kind is null || Text(o, "kind") == kind) && match(o)).SelectMany(At);

    private static IEnumerable<Vector3> At(JsonElement e) =>
        e.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array ? [QuestSites.Vec(at)] : [];

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
