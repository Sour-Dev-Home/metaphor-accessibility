using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A placed thing a floor's end event stands at: its world model name and position.</summary>
public sealed record FloorEndThing(string Name, Vector3 At);

/// <summary>What ends quest <paramref name="Quest"/> on side-dungeon floor <paramref name="Field"/> (#2434): a
/// <paramref name="Kind"/> of <see cref="QuestFloorEnds"/>' constants, at <paramref name="Things"/>, read from
/// <paramref name="From"/>.</summary>
public sealed record FloorEnd(string Field, int Quest, string Kind, IReadOnlyList<FloorEndThing> Things, string From);

/// <summary>Where a side-dungeon quest ends on its floor besides a boss door (#2434,
/// docs/findings/side-dungeon-floor-ends-and-turn-ins-static.md), read from the floor's scripts on game build 548ddc95…
/// (Steam build 18330018). A floor is a field of the quest's dungeon other than its entrance (same group and tens, as
/// <see cref="SideDungeonGuide"/> takes it). Four kinds, each naming the quest by a constant:
/// <list type="bullet">
/// <item><see cref="Volume"/>: a collision function that calls <see cref="DragonCall"/> with the quest in the first cell
/// of its array, as a boss door's (<see cref="QuestReachLinks.BossQuests(SquirrelFunction, string)"/>), at each volume
/// running that function;</item>
/// <item>in the floor's <c>init/fini_</c> functions, after a <c>Quest_GetStatus</c> of the quest: a chest row
/// <see cref="Chest"/> (<see cref="DestinationCall"/> of kind 2), at the chest the row places on the floor; a gather row
/// <see cref="Gather"/> (kind 5), at each gather point whose function in the floor's <c>gather/</c> script passes that
/// row; and the enemy rows <see cref="Spawns"/> that a function of the same script adds
/// (<c>FldSaveEntryEnemyCheckScript_AddEnemyTableNo</c>), at their spawns.</item>
/// </list>
/// The scan reads each function straight down and ignores its branches, so a call in a branch that doesn't test the
/// quest last read is still taken as that quest's. That each of these is the quest's end is read from the call names and
/// the scripts' order only [NEEDS VERIFICATION].</summary>
public static class QuestFloorEnds
{
    /// <summary>A walk-in volume whose function starts the quest's battle.</summary>
    public const string Volume = "volume";

    /// <summary>A chest the quest registers.</summary>
    public const string Chest = "chest";

    /// <summary>The gather points of a row the quest registers.</summary>
    public const string Gather = "gather";

    /// <summary>The enemy spawns the quest adds to a count.</summary>
    public const string Spawns = "spawns";

    /// <summary>The helper the three tower floors' <c>c000</c> volumes call with their quest's battle.</summary>
    public const string DragonCall = "QuestDungeonBossDragon";

    /// <summary>The call that registers a chest row (kind 2) or a gather row (kind 5).</summary>
    public const string DestinationCall = "FldSaveEntryGimmickDestination_Register";

    private const string ReadCall = "Quest_GetStatus";
    private const string EnemyRowCall = "FldSaveEntryEnemyCheckScript_AddEnemyTableNo";
    private const long ChestKind = 2, GatherKind = 5;
    private const string ScriptRoot = "COMMON/field/source/script/";

    /// <summary>The ends on the floors of <paramref name="floors"/> (each floor's field and the quests whose dungeon it
    /// is in), from the scripts <paramref name="paths"/> read through <paramref name="read"/>, the world model entries
    /// <paramref name="world"/>, the enemy placement rows <paramref name="enemies"/> and the chest rows
    /// <paramref name="chests"/>; by field, quest and kind.</summary>
    public static IReadOnlyList<FloorEnd> Read(IEnumerable<string> paths, Func<string, byte[]?> read, Func<string, JsonElement?> world,
        IReadOnlyDictionary<string, IReadOnlySet<int>> floors, IReadOnlyList<EnemyPlacement> enemies, IReadOnlyList<ChestRow> chests)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(floors);
        ArgumentNullException.ThrowIfNull(enemies);
        ArgumentNullException.ThrowIfNull(chests);
        var found = new List<FloorEnd>();
        foreach (var path in paths.Where(p => p.StartsWith(ScriptRoot, StringComparison.Ordinal) && p.EndsWith(".cnut", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            var name = path[ScriptRoot.Length..^".cnut".Length];
            if (QuestSites.FieldOf(name) is not { } field || !floors.TryGetValue(field, out var quests) ||
                !(name.StartsWith("collision/", StringComparison.Ordinal) || name.StartsWith("init/", StringComparison.Ordinal)) ||
                read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var entry = world(field);
            var own = functions.Where(f => f.Name is not null).DistinctBy(f => f.Name).ToList();
            if (name.StartsWith("collision/", StringComparison.Ordinal))
            {
                found.AddRange(own.SelectMany(f => (QuestReachLinks.BossQuests(f, DragonCall) ?? []).Where(quests.Contains)
                    .Select(q => new FloorEnd(field, q, Volume, Things(Items(entry, "volumes").Where(v => Text(v, "function") == f.Name)),
                        $"{name} {f.Name}: {DragonCall}"))));
                continue;
            }
            var calls = own.ToDictionary(f => f.Name!, ScriptCallArgs.Read, StringComparer.Ordinal);
            var gathers = Gathers(field, read);
            foreach (var function in own)
            {
                int? quest = null;
                foreach (var c in calls[function.Name!])
                {
                    if (c.Name == ReadCall)
                    {
                        // A read of a quest held in a variable names none: what follows it is no constant quest's.
                        quest = c.Number(0) is { } read0 ? (int)read0 : null;
                        continue;
                    }
                    if (quest is not { } q || !quests.Contains(q))
                    {
                        continue;
                    }
                    var from = $"{name} {function.Name}";
                    if (c.Name == DestinationCall && c.Number(0) == ChestKind && c.Number(1) is { } chestRow)
                    {
                        found.Add(new(field, q, Chest, Things(chests.Where(r => r.Row == chestRow && r.Field == field)
                            .SelectMany(r => Items(entry, "objects").Where(o => Text(o, "kind") == "chest" && Number(o, "id") == r.Chest))),
                            Inv($"{from}: chest row {chestRow}")));
                    }
                    else if (c.Name == DestinationCall && c.Number(0) == GatherKind && c.Number(1) is { } gatherRow)
                    {
                        var points = gathers.Where(g => g.Row == gatherRow).Select(g => g.Point).ToHashSet(StringComparer.Ordinal);
                        found.Add(new(field, q, Gather, Things(Items(entry, "objects")
                            .Where(o => Text(o, "kind") == "gather" && Text(o, "name") is { } n && points.Contains(n))),
                            Inv($"{from}: gather row {gatherRow}")));
                    }
                    else if (c.Name != function.Name && calls.TryGetValue(c.Name, out var callee))
                    {
                        var rows = callee.Where(r => r.Name == EnemyRowCall && r.Number(1) is { } row && row >= 0 && row < enemies.Count)
                            .Select(r => (int)r.Number(1)!.Value).ToList();
                        found.AddRange(rows.Count == 0 ? [] : [new FloorEnd(field, q, Spawns, Things(rows.SelectMany(row =>
                            Items(world(enemies[row].Field), "objects").Where(o => Text(o, "kind") == "enemy" && Number(o, "id") == enemies[row].Spawn))),
                            Inv($"{from}: {c.Name}, enemy rows {string.Join(", ", rows)}"))]);
                    }
                }
            }
        }
        // One end per floor, quest and kind: a gather row each, or a count added to more than once, joins up.
        return [.. found.Where(e => e.Things.Count > 0).GroupBy(e => (e.Field, e.Quest, e.Kind))
            .Select(g => new FloorEnd(g.Key.Field, g.Key.Quest, g.Key.Kind,
                [.. g.SelectMany(e => e.Things).DistinctBy(t => t.Name).OrderBy(t => t.Name, StringComparer.Ordinal)],
                string.Join("; ", g.Select(e => e.From).Distinct(StringComparer.Ordinal))))
            .OrderBy(e => e.Field, StringComparer.Ordinal).ThenBy(e => e.Quest).ThenBy(e => e.Kind, StringComparer.Ordinal)];
    }

    /// <summary>The ends as <c>quests.json</c>'s <c>floorEnds</c> member, starting with a comma.</summary>
    public static string Write(IReadOnlyList<FloorEnd> ends)
    {
        ArgumentNullException.ThrowIfNull(ends);
        var text = new StringBuilder(",\n  \"floorEnds\": [");
        for (var i = 0; i < ends.Count; i++)
        {
            var e = ends[i];
            text.Append(i == 0 ? "\n    " : ",\n    ")
                .Append(CultureInfo.InvariantCulture, $"{{\"field\": {Str(e.Field)}, \"quest\": {Int(e.Quest)}, \"kind\": {Str(e.Kind)}, \"from\": {Str(e.From)}, \"things\": [")
                .AppendJoin(", ", e.Things.Select(t => $"{{\"name\": {Str(t.Name)}, \"at\": {Vec(t.At)}}}")).Append("]}");
        }
        return text.Append(ends.Count > 0 ? "\n  ]" : "]").ToString();
    }

    // The floor's gather script's functions with the first constants of their calls (gather_pos_001 passes 0x1e8 to
    // the quest's helper): each with the gather point it serves, named as the function.
    private static List<(long Row, string Point)> Gathers(string field, Func<string, byte[]?> read) =>
        FieldNumbers(field) is { } nums && read($"{ScriptRoot}gather/gather_{nums}.cnut") is { } bytes &&
        SquirrelScript.Read(bytes) is { } functions
            ? [.. functions.Where(f => f.Name is not null).DistinctBy(f => f.Name)
                .SelectMany(f => ScriptCallArgs.Read(f).Where(c => c.Number(0) is not null).Select(c => (c.Number(0)!.Value, f.Name!)))]
            : [];

    // "f_0171_002" as "0171_002".
    private static string? FieldNumbers(string field) => field.StartsWith("f_", StringComparison.Ordinal) ? field[2..] : null;

    private static List<FloorEndThing> Things(IEnumerable<JsonElement> placed) =>
        [.. placed.Where(p => Text(p, "name") is not null && p.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array)
            .Select(p => new FloorEndThing(Text(p, "name")!, QuestSites.Vec(p.GetProperty("at"))))];

    private static IEnumerable<JsonElement> Items(JsonElement? entry, string name) =>
        entry is { } e && e.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().AsEnumerable() : [];

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
