using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A collision volume on <paramref name="Field"/> whose function talks to the person with NpcID
/// <paramref name="Npc"/>: a counter's talk spot (#2428).</summary>
public sealed record TalkVolume(string Field, string Volume, int Npc);

/// <summary>A person's script function that loads <paramref name="Field"/>'s map <paramref name="Map"/> at arrival
/// <paramref name="Position"/> (#2428, #2440): a ferry's or a guide's ride, made by <paramref name="Call"/>, the map
/// call or the script's wrapper of it (<see cref="HelperMapCalls.LoaderOf"/>), or null when none is found.</summary>
public sealed record Landing(string Field, int Position, string Script, string Function, int Map, string? Call = null);

/// <summary>A side-dungeon floor's door whose function calls <see cref="QuestReachLinks.BossDoorCall"/>, and the quests
/// its array names (#2422, #2428).</summary>
public sealed record BossDoor(string Field, string Door, IReadOnlyList<int> Quests);

/// <summary>What joins a quest's people to the walk data beyond the navmesh, read from the scripts for
/// <c>data/quests/quests.json</c> (#2428, docs/findings/side-quests-static.md): the talk volumes a person behind a
/// counter is spoken to through, the rides people's scripts give into a field (a ferry's <c>jump_club</c>), and each
/// side-dungeon floor's boss door with its quests. On game build 548ddc95… (Steam build 18330018).</summary>
public static class QuestReachLinks
{
    /// <summary>The call a person behind a counter is found by: its argument is the NpcID index.</summary>
    public const string NpcByIdCall = "FldNpcGetUidByNpcID";

    /// <summary>The call that starts a talk with a person.</summary>
    public const string TalkCall = "FldNpcOnTalk";

    /// <summary>The shared function every boss door calls with its message file, its array (six cells per quest, the
    /// quest first), the entrance's map and the floor's map (docs/findings/side-dungeon-entrances-and-ends-static.md).
    /// </summary>
    public const string BossDoorCall = "QuestDungeonBossDoor";

    /// <summary>How many cells of a boss door's array belong to one quest.</summary>
    public const int BossDoorCells = 6;

    /// <summary>How many people's scripts may hold a function of one name before it counts as a shared helper.</summary>
    public const int SharedCopies = 3;

    private const string ScriptRoot = "COMMON/field/source/script/";
    private const string PeopleFolder = "npc/";
    private const string CollisionFolder = "collision/";
    private const string DoorFolder = "door/";
    private const int TalkKind = 2;
    private static readonly string[] GateKeys = ["from", "until", "chapters", "days"];
    private static readonly string[] HidingKeys = ["hidden", "hiddenDays"];
    private const byte NewObj = 0x21, AppendArray = 0x22, PrepCallK = 8, ArrayObject = 1, IntCell = 2;

    /// <summary>Each named function that finds one person by a constant NpcID and talks to them, with that NpcID; the
    /// first function of a name counts.</summary>
    public static IEnumerable<(string Function, int Npc)> Talks(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is not { } name || !seen.Add(name))
            {
                continue;
            }
            var calls = ScriptCallArgs.Read(function);
            var ids = calls.Where(c => c.Name == NpcByIdCall).Select(c => c.Number(0)).Distinct().ToList();
            if (ids is [{ } id and >= 0 and <= int.MaxValue] && calls.Any(c => c.Name == TalkCall))
            {
                yield return (name, (int)id);
            }
        }
    }

    /// <summary>The quests a boss door's function names: the integer in the first cell of each
    /// <see cref="BossDoorCells"/> of the array it builds before calling <see cref="BossDoorCall"/>; null when it
    /// makes no such call or no array of whole integers.</summary>
    public static IReadOnlyList<int>? BossQuests(SquirrelFunction function) => BossQuests(function, BossDoorCall);

    /// <summary>As <see cref="BossQuests(SquirrelFunction)"/>, for a helper <paramref name="call"/> that takes the same
    /// array, such as the tower floors' <c>QuestDungeonBossDragon</c> (#2434).</summary>
    public static IReadOnlyList<int>? BossQuests(SquirrelFunction function, string call)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var at = -1;
        for (var i = 0; i < code.Count && at < 0; i++)
        {
            if (code[i].Op == PrepCallK && function.Constants.ElementAtOrDefault(code[i].Arg1) as string == call)
            {
                at = i;
            }
        }
        var start = Enumerable.Range(0, Math.Max(at, 0)).LastOrDefault(i => code[i].Op == NewObj && code[i].Arg3 == ArrayObject, -1);
        if (at < 0 || start < 0)
        {
            return null;
        }
        var cells = new List<int?>();
        for (var i = start + 1; i < at; i++)
        {
            if (code[i].Op == AppendArray && code[i].Arg0 == code[start].Arg0)
            {
                cells.Add(code[i].Arg2 == IntCell ? code[i].Arg1 : null);
            }
        }
        if (cells.Count == 0 || cells.Count % BossDoorCells != 0)
        {
            return null;
        }
        var quests = cells.Where((_, i) => i % BossDoorCells == 0).ToList();
        return quests.All(q => q is not null) ? [.. quests.Select(q => q!.Value)] : null;
    }

    /// <summary>The talk volumes, rides and boss doors in the archive's scripts (<paramref name="paths"/> read through
    /// <paramref name="read"/>): talk volumes on the world model's fields (<paramref name="world"/>, which names each
    /// volume's function) for the NpcIDs in <paramref name="npcs"/>; rides from people's scripts into
    /// <paramref name="fields"/> (each map's field by <paramref name="fieldOf"/>); and every door calling
    /// <see cref="BossDoorCall"/>.</summary>
    public static (IReadOnlyList<TalkVolume> Talks, IReadOnlyList<Landing> Landings, IReadOnlyList<BossDoor> BossDoors) Read(
        IEnumerable<string> paths, Func<string, byte[]?> read, Func<string, JsonElement?> world, Func<int, string?> fieldOf,
        IReadOnlySet<int> npcs, IReadOnlySet<string> fields)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(fieldOf);
        var talks = new List<TalkVolume>();
        var landings = new List<Landing>();
        var doors = new List<BossDoor>();
        foreach (var path in paths.Where(p => p.StartsWith(ScriptRoot, StringComparison.Ordinal) && p.EndsWith(".cnut", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            var name = path[ScriptRoot.Length..^".cnut".Length];
            var people = name.StartsWith(PeopleFolder, StringComparison.Ordinal);
            var field = QuestSites.FieldOf(name);
            var collision = field is not null && name.StartsWith(CollisionFolder, StringComparison.Ordinal);
            var door = field is not null && name.StartsWith(DoorFolder, StringComparison.Ordinal);
            if (!(people || collision || door) || read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            if (collision)
            {
                var volumes = Volumes(world(field!));
                talks.AddRange(Talks(functions).Where(t => npcs.Contains(t.Npc))
                    .SelectMany(t => volumes.Where(v => v.Function == t.Function).Select(v => new TalkVolume(field!, v.Name, t.Npc))));
            }
            if (people)
            {
                landings.AddRange(HelperMapCalls.Parse(bytes)!
                    .Where(c => fieldOf(c.Value.Map) is { } to && fields.Contains(to))
                    .Select(c => new Landing(fieldOf(c.Value.Map)!, c.Value.Position, name, c.Key, c.Value.Map,
                        HelperMapCalls.LoaderOf(functions, c.Key, c.Value))));
            }
            if (door)
            {
                doors.AddRange(functions.Where(f => f.Name is not null).DistinctBy(f => f.Name)
                    .Select(f => (f.Name, Quests: BossQuests(f))).Where(f => f.Quests is not null)
                    .Select(f => new BossDoor(field!, f.Name!, f.Quests!)));
            }
        }
        // A function copied into several people's scripts is a shared helper (the return-to-base ride), not one person's
        // ride; as QuestPlaces leaves out a helper in 3 or more scripts.
        var copies = landings.GroupBy(l => l.Function, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(l => l.Script).Distinct(StringComparer.Ordinal).Count(), StringComparer.Ordinal);
        landings.RemoveAll(l => copies[l.Function] >= SharedCopies);
        return ([.. talks.OrderBy(t => t.Field, StringComparer.Ordinal).ThenBy(t => t.Volume, StringComparer.Ordinal)],
            [.. landings.OrderBy(l => l.Field, StringComparer.Ordinal).ThenBy(l => l.Position).ThenBy(l => l.Script, StringComparer.Ordinal)
                .ThenBy(l => l.Function, StringComparer.Ordinal)],
            [.. doors.OrderBy(d => d.Field, StringComparer.Ordinal).ThenBy(d => d.Door, StringComparer.Ordinal)]);
    }

    /// <summary>How far across the ground a talk volume's centre may be from a person who gives rides for the volume to
    /// be where they are talked to (#2440): seven of <c>npc/npc_Watashi</c>'s eight people in
    /// <c>data/people/placements.json</c> stand within 4 units of a kind-2 volume's centre in the world model, on game
    /// build 548ddc95… (docs/findings/side-quests-static.md); the eighth, on <c>f_0156_001</c>, is 195 units from its
    /// field's only one and is left out. The margin is a judgement.</summary>
    public const float BoardingReach = 50;

    /// <summary>How many cells out from a talk volume's centre <see cref="StandingPoint"/> looks for walkable ground
    /// inside it: <see cref="WalkGraph.CellsNear"/>'s most.</summary>
    public const int StandingRadiusCells = 32;

    /// <summary>Where to stand to talk through <paramref name="box"/> on <paramref name="graph"/> (#2440), when its
    /// centre is off the walk data: null when walkable ground lies within <see cref="NavRoutePlanner.GoalRadiusCells"/>
    /// of the centre (the route reaches it), else the centre of the first walkable cell inside the box that
    /// <see cref="WalkGraph.CellsNear"/> gives (ring by ring out, within <see cref="StandingRadiusCells"/> and
    /// <see cref="FieldGeometryBuilder.AreaVertical"/>), else null. It doesn't check the cell is reachable. On game build 548ddc95… (Steam build 18330018) map 11's ferry
    /// volume has no walkable cell within 12 cells of its centre but 81 inside it, the nearest 332 units off
    /// (docs/findings/side-quests-static.md).</summary>
    public static Vector3? StandingPoint(WalkGraph graph, PromptBox box)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(box);
        if (graph.NearestCell(box.At, FieldGeometryBuilder.AreaVertical, NavRoutePlanner.GoalRadiusCells) is not null)
        {
            return null;
        }
        return graph.CellsNear(box.At, FieldGeometryBuilder.AreaVertical, StandingRadiusCells).Select(graph.Centre)
            .Where(box.Holds).Select(p => (Vector3?)p).FirstOrDefault();
    }

    /// <summary>Where each ride's person is talked to (#2440): for each person of <paramref name="placementsJson"/>
    /// (<c>data/people/placements.json</c>) whose talk script gives a ride in <paramref name="landings"/> and who stands
    /// there whatever the flags, days and chapter (no <c>from</c>, <c>until</c>, <c>chapters</c>, <c>hidden</c>,
    /// <c>days</c> or <c>hiddenDays</c>), the talk volume (kind 2) of their field's world model entry
    /// (<paramref name="world"/>) nearest them within <see cref="BoardingReach"/>, at the volume's centre, or at the
    /// point <paramref name="standing"/> gives for the field and the volume's box when it gives one.</summary>
    public static IReadOnlyList<RideBoarding> Boardings(string placementsJson, Func<string, JsonElement?> world, IReadOnlyList<Landing> landings,
        Func<string, PromptBox, Vector3?>? standing = null)
    {
        ArgumentNullException.ThrowIfNull(placementsJson);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(landings);
        var scripts = landings.Select(l => l.Script).ToHashSet(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(placementsJson);
        var boardings = new List<RideBoarding>();
        foreach (var person in doc.RootElement.GetProperty("people").EnumerateArray())
        {
            if (person.GetProperty("field").GetString() is not { } field ||
                !person.TryGetProperty("talkScript", out var talk) || talk.GetString() is not { } talkScript ||
                !scripts.Contains(PeopleFolder + talkScript) || !Always(person) || At(person) is not { } at)
            {
                continue;
            }
            var near = TalkVolumes(world(field)).Where(v => Ground(v.At, at) <= BoardingReach)
                .OrderBy(v => Ground(v.At, at)).ThenBy(v => v.Name, StringComparer.Ordinal).Take(1);
            boardings.AddRange(near.Select(v => new RideBoarding(field, v.Name,
                (v.Box is { } box ? standing?.Invoke(field, box) : null) ?? v.At, PeopleFolder + talkScript)));
        }
        return [.. boardings.Distinct().OrderBy(b => b.Field, StringComparer.Ordinal).ThenBy(b => b.Volume, StringComparer.Ordinal)
            .ThenBy(b => b.Script, StringComparer.Ordinal)];
    }

    /// <summary>The four lists as <c>quests.json</c>'s top-level members, each starting with a comma.</summary>
    public static string Write(IReadOnlyList<TalkVolume> talks, IReadOnlyList<Landing> landings, IReadOnlyList<BossDoor> doors,
        IReadOnlyList<RideBoarding> boardings)
    {
        ArgumentNullException.ThrowIfNull(boardings);
        ArgumentNullException.ThrowIfNull(talks);
        ArgumentNullException.ThrowIfNull(landings);
        ArgumentNullException.ThrowIfNull(doors);
        var text = new StringBuilder();
        static void List<T>(StringBuilder text, string name, IReadOnlyList<T> items, Func<T, string> line)
        {
            text.Append(",\n  ").Append(Str(name)).Append(": [");
            for (var i = 0; i < items.Count; i++)
            {
                text.Append(i == 0 ? "\n    " : ",\n    ").Append(line(items[i]));
            }
            text.Append(items.Count > 0 ? "\n  ]" : "]");
        }
        List(text, "talks", talks, t => $"{{\"field\": {Str(t.Field)}, \"volume\": {Str(t.Volume)}, \"npc\": {Int(t.Npc)}}}");
        List(text, "landings", landings, l =>
            $"{{\"field\": {Str(l.Field)}, \"map\": {Int(l.Map)}, \"position\": {Int(l.Position)}, \"script\": {Str(l.Script)}, \"function\": {Str(l.Function)}, \"call\": {(l.Call is null ? "null" : Str(l.Call))}}}");
        List(text, "boardings", boardings, b =>
            $"{{\"field\": {Str(b.Field)}, \"volume\": {Str(b.Volume)}, \"at\": [{Num(b.At.X)}, {Num(b.At.Y)}, {Num(b.At.Z)}], \"script\": {Str(b.Script)}}}");
        List(text, "bossDoors", doors, d =>
            $"{{\"field\": {Str(d.Field)}, \"door\": {Str(d.Door)}, \"quests\": [{string.Join(", ", d.Quests.Select(q => Int(q)))}]}}");
        return text.ToString();
    }

    // The world model entry's talk volumes (kind 2) with a centre, and their box when the size is given.
    private static List<(string Name, Vector3 At, PromptBox? Box)> TalkVolumes(JsonElement? field) =>
        field is { } f && f.TryGetProperty("volumes", out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray()
                .Where(v => v.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.Number && kind.GetInt32() == TalkKind)
                .Select(v => (Name: v.GetProperty("name").GetString() ?? "", At: At(v), Row: v))
                .Where(v => v.At is not null).Select(v => (v.Name, v.At!.Value, Box(v.Row, v.At!.Value)))]
            : [];

    // A talk volume's box as PromptBoxes reads it (half its size across, its turn), when its size is three numbers.
    private static PromptBox? Box(JsonElement row, Vector3 at) =>
        row.TryGetProperty("size", out var size) && size.ValueKind == JsonValueKind.Array && size.GetArrayLength() == 3 &&
            size.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number)
            ? new PromptBox(at, size[0].GetSingle() / 2, size[1].GetSingle() / 2, size[2].GetSingle(),
                row.TryGetProperty("turn", out var turn) && turn.ValueKind == JsonValueKind.Number ? turn.GetDouble() : 0)
            : null;

    // Whether a placements row stands whatever the flags, days and chapter.
    private static bool Always(JsonElement person) =>
        GateKeys.All(key => !person.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null) &&
        HidingKeys.All(key => !person.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null ||
            (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() == 0));

    // An "at" of three numbers, else null.
    private static Vector3? At(JsonElement row) =>
        row.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array && at.GetArrayLength() == 3 &&
            at.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number)
            ? new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle())
            : null;

    private static float Ground(Vector3 a, Vector3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    // The world model entry's volumes by name and function.
    private static List<(string Name, string Function)> Volumes(JsonElement? field) =>
        field is { } f && f.TryGetProperty("volumes", out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(v => v.TryGetProperty("function", out var fn) && fn.ValueKind == JsonValueKind.String)
                .Select(v => (v.GetProperty("name").GetString() ?? "", v.GetProperty("function").GetString()!))]
            : [];
}
