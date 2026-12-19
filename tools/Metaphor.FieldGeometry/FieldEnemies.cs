using System.Globalization;
using System.Numerics;
using System.Text;
using Metaphor.Core.Battle;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>An enemy spawn point of a field (its <c>.enm</c> record: id, which placement rows name it by, name, position, facing in degrees about
/// the vertical, forward being (sin, 0, cos)) with the placement rows that fill it.</summary>
public sealed record EnemySpawn(int Id, string Name, Vector3 At, float Facing, IReadOnlyList<EnemyPlacement> Variants);

/// <summary>A field's enemies: its spawn points, and placement rows naming a spawn index its <c>.enm</c> hasn't.
/// </summary>
public sealed record FieldEnemyMap(string Field, IReadOnlyList<EnemySpawn> Spawns, IReadOnlyList<EnemyPlacement> Unplaced);

/// <summary>Field enemies for a set of fields, with the sight of each AI row, the encounters and the enemies they
/// use.</summary>
public sealed record FieldEnemyData(IReadOnlyList<FieldEnemyMap> Fields, IReadOnlyDictionary<int, Sight> Sights,
    IReadOnlyList<Encounter> Encounters, IReadOnlyList<EnemyRow> Enemies);

/// <summary>Field enemies (#2193): each field's spawn points (<c>.enm</c>, <see cref="PlacedObjects.EnemyPath"/>)
/// joined with the placement table's rows by field and spawn index, each row's encounter and the enemies in it
/// (level, HP and the ten elements' affinities from <see cref="EnemyTables"/>), and each AI row's sight radius and
/// angle. On game build 548ddc95… (Steam build 18330018; docs/findings/field-enemies-static.md).</summary>
public static class FieldEnemies
{
    /// <summary>The file's format version.</summary>
    public const int Format = 1;

    /// <summary>What the file is made by and from.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --field-enemies, docs/findings/field-enemies-static.md";

    /// <summary>The values the finding hasn't settled.</summary>
    public static IReadOnlyList<string> Unverified { get; } =
        ["encounter", "kind", "anchor", "flags", "condition", "respawn", "scale"];

    /// <summary>The fields among <paramref name="fields"/> with a spawn point or a placement row, read through
    /// <paramref name="read"/> (null for a file the archive hasn't); null when a table can't be read.</summary>
    public static FieldEnemyData? Build(Func<string, byte[]?> read, IEnumerable<string> fields)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(fields);
        if (read(EnemyPlacementTable.Path) is not { } placementBytes ||
            EnemyPlacementTable.Parse(placementBytes) is not { } placements ||
            read(EncounterTable.Path) is not { } encounterBytes || EncounterTable.Parse(encounterBytes) is not { } encounters ||
            read(FieldAiTable.Path) is not { } aiBytes || FieldAiTable.Parse(aiBytes) is not { } sights ||
            read(EnemyTables.EnemyTablePath) is not { } enemyBytes || read(EnemyTables.AffinityTablePath) is not { } affinityBytes ||
            read(EnemyTables.IdTablePath) is not { } idBytes ||
            EnemyTables.Parse(enemyBytes, affinityBytes, idBytes, []) is not { } enemies)
        {
            return null;
        }
        var byField = placements.ToLookup(p => p.Field, StringComparer.Ordinal);
        var maps = new List<FieldEnemyMap>();
        foreach (var field in fields)
        {
            var (a, b) = (int.Parse(field[2..6], CultureInfo.InvariantCulture), int.Parse(field[7..], CultureInfo.InvariantCulture));
            var records = read(PlacedObjects.EnemyPath(a, b)) is { } bytes ? LayoutRecords.Parse(bytes, "ENM") ?? [] : [];
            var rows = byField[field].ToList();
            if (records.Count == 0 && rows.Count == 0)
            {
                continue;
            }
            var spawns = records.Select(r => new EnemySpawn(r.Id, r.Name, r.Position, r.Rotation.Y,
                [.. rows.Where(p => p.Spawn == r.Id)])).ToList();
            var ids = records.Select(r => r.Id).ToHashSet();
            maps.Add(new(field, spawns, [.. rows.Where(p => !ids.Contains(p.Spawn))]));
        }
        var used = maps.SelectMany(m => m.Spawns.SelectMany(s => s.Variants).Concat(m.Unplaced)).ToList();
        var usedEncounters = used.Select(p => p.Encounter).Where(e => e >= 0 && e < encounters.Count).Distinct().Order()
            .Select(e => encounters[e]).ToList();
        var usedEnemies = usedEncounters.SelectMany(e => e.Enemies).Distinct().Order()
            .Select(enemies.Row).OfType<EnemyRow>().ToList();
        var usedSights = used.Select(p => p.Ai).Where(r => r >= 0 && r < sights.Count).Distinct().Order()
            .ToDictionary(r => r, r => sights[r]);
        return new(maps, usedSights, usedEncounters, usedEnemies);
    }

    /// <summary>The data as our JSON: a line per spawn, AI row, encounter and enemy.</summary>
    public static string Write(FieldEnemyData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(GeometryJson.Build))
            .Append(",\n  \"source\": ").Append(Str(Source)).Append(",\n  \"unverified\": [")
            .AppendJoin(", ", Unverified.Select(Str)).Append("],\n  \"fields\": [");
        for (var f = 0; f < data.Fields.Count; f++)
        {
            var field = data.Fields[f];
            text.Append(f == 0 ? "\n" : ",\n").Append("    {\"field\": ").Append(Str(field.Field)).Append(", \"spawns\": [");
            for (var s = 0; s < field.Spawns.Count; s++)
            {
                var spawn = field.Spawns[s];
                text.Append(s == 0 ? "\n" : ",\n").Append("      {\"id\": ").Append(Int(spawn.Id)).Append(", \"name\": ")
                    .Append(Str(spawn.Name)).Append(", \"at\": ").Append(Vec(spawn.At)).Append(", \"facing\": ")
                    .Append(Num(spawn.Facing)).Append(", \"variants\": [").AppendJoin(", ", spawn.Variants.Select(v => Variant(v, false)))
                    .Append("]}");
            }
            text.Append(field.Spawns.Count == 0 ? "]" : "\n    ]").Append(", \"unplaced\": [")
                .AppendJoin(", ", field.Unplaced.Select(v => Variant(v, true))).Append("]}");
        }
        text.Append(data.Fields.Count == 0 ? "]" : "\n  ]").Append(",\n  \"sight\": [");
        text.AppendJoin(",", data.Sights.Select(s => $"\n    {{\"ai\": {Int(s.Key)}, \"radius\": {Int(s.Value.Radius)}, \"angle\": {Int(s.Value.Angle)}}}"));
        text.Append(data.Sights.Count == 0 ? "]" : "\n  ]").Append(",\n  \"encounters\": [");
        text.AppendJoin(",", data.Encounters.Select(e =>
            $"\n    {{\"id\": {Int(e.Id)}, \"flags\": {Flag(e.Flags)}, \"enemies\": [{string.Join(", ", e.Enemies.Select(Int))}]}}"));
        text.Append(data.Encounters.Count == 0 ? "]" : "\n  ]").Append(",\n  \"enemies\": [");
        text.AppendJoin(",", data.Enemies.Select(Enemy));
        text.Append(data.Enemies.Count == 0 ? "]" : "\n  ]").Append("\n}\n");
        return text.ToString();
    }

    // A placement row; its spawn index only where the spawn it sits under doesn't already say it.
    private static string Variant(EnemyPlacement p, bool spawn) =>
        (spawn ? $"{{\"spawn\": {Int(p.Spawn)}, " : "{") + $"\"encounter\": {Int(p.Encounter)}, \"ai\": {Int(p.Ai)}, \"kind\": {Int(p.Kind)}, " +
        $"\"anchor\": {Int(p.Anchor)}, \"flags\": {Int(p.Flags)}, \"condition\": {Flag(p.Condition)}, " +
        $"\"respawn\": {Int(p.Respawn)}, \"scale\": {Real(p.Scale)}}}";

    private static string Enemy(EnemyRow e)
    {
        string Elements(AffinityFlags flag) => "[" + string.Join(", ", Enum.GetValues<AffinityElement>()
            .Where(el => e.Affinity(el).Flags.HasFlag(flag))
            .Select(el => Str(el.ToString().ToLowerInvariant()))) + "]";
        return $"\n    {{\"id\": {Int(e.Id)}, \"level\": {Int(e.Level)}, \"hp\": {Int(e.MaxHp)}, " +
            $"\"weak\": {Elements(AffinityFlags.Weak)}, \"resist\": {Elements(AffinityFlags.Resist)}, " +
            $"\"null\": {Elements(AffinityFlags.Null)}, \"repel\": {Elements(AffinityFlags.Repel)}, " +
            $"\"drain\": {Elements(AffinityFlags.Drain)}}}";
    }

    // A float to three decimals at most, as the table's scale values need (0.8, 1.25).
    private static string Real(float value) => float.IsFinite(value)
        ? Math.Round(value, 3).ToString("0.0##", CultureInfo.InvariantCulture)
        : "null";
}
