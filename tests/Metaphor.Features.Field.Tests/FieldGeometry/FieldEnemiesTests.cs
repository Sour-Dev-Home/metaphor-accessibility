using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Battle;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Field enemies (#2193, docs/findings/field-enemies-static.md): the placement table, the encounter table,
/// the field AI table's sight, the join with each field's spawn points and the enemy tables, the JSON, and the
/// committed file's build. Made-up bytes only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class FieldEnemiesTests
{
    // One placement row: field, spawn record id, encounter, kind, AI row, anchor.
    internal sealed record Row(int A, int B, int Spawn, int Encounter, int Ai, int Kind = 10, int Anchor = -1,
        int Flags = 0, int Condition = -1, int Respawn = 180, float Scale = 1);

    // A placement table: ENMTBL magic, the count at +0x8, then 0x28-byte rows from +0x10.
    internal static byte[] Placements(params Row[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * EnemyPlacementTable.RowSize)];
        "ENMTBL"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), rows.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            var row = bytes.AsSpan(0x10 + (i * EnemyPlacementTable.RowSize), EnemyPlacementTable.RowSize);
            BinaryPrimitives.WriteInt32LittleEndian(row, r.Flags);
            BinaryPrimitives.WriteInt32LittleEndian(row[0x4..], r.Condition);
            short[] halves = [(short)r.A, (short)r.B, (short)r.Spawn, (short)r.Encounter, (short)r.Kind, (short)r.Ai,
                (short)r.Anchor, (short)r.Respawn];
            for (var h = 0; h < halves.Length; h++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(row[(0x8 + (h * 2))..], halves[h]);
            }
            BinaryPrimitives.WriteSingleLittleEndian(row[0x24..], r.Scale);
        }
        return bytes;
    }

    // An encounter table: 0x1c-byte rows of flags, a u32, six enemy ids, field and a cue.
    internal static byte[] Encounters(params int[][] enemies)
    {
        var bytes = new byte[enemies.Length * EncounterTable.RowSize];
        for (var i = 0; i < enemies.Length; i++)
        {
            var row = bytes.AsSpan(i * EncounterTable.RowSize, EncounterTable.RowSize);
            BinaryPrimitives.WriteInt32LittleEndian(row, 0x200000);
            for (var e = 0; e < enemies[i].Length; e++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(row[(0x8 + (e * 2))..], (ushort)enemies[i][e]);
            }
            BinaryPrimitives.WriteInt16LittleEndian(row[0x14..], -1);
        }
        return bytes;
    }

    // A field AI table: a u32, then an (offset, size) pair per field of every row, then the packed rows. Each row has
    // FieldAiTable.FieldsPerRow two-byte fields; field 8 is the radius and 9 the full angle.
    internal static byte[] Ai(params (int Radius, int Angle)[] rows)
    {
        var fields = rows.Length * FieldAiTable.FieldsPerRow;
        var data = 4 + (fields * 4);
        var bytes = new byte[data + (fields * 2)];
        for (var f = 0; f < fields; f++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4 + (f * 4)), (ushort)(f * 2));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6 + (f * 4)), 2);
        }
        for (var r = 0; r < rows.Length; r++)
        {
            var row = data + (r * FieldAiTable.FieldsPerRow * 2);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(row + 16), (short)rows[r].Radius);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(row + 18), (short)rows[r].Angle);
        }
        return bytes;
    }

    // Enemy.TBL rows of (level, max HP), EnemyAffinity.TBL with the given flags, EnemyID.bin's header and rows.
    internal static Dictionary<string, byte[]> EnemyFiles(
        (int Level, int Hp)[] enemies, params (int Id, AffinityElement Element, AffinityFlags Flags)[] affinities)
    {
        var table = new byte[enemies.Length * EnemyTables.EnemyRowSize];
        for (var i = 0; i < enemies.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan((i * EnemyTables.EnemyRowSize) + 4), (uint)enemies[i].Level);
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan((i * EnemyTables.EnemyRowSize) + 8), (uint)enemies[i].Hp);
        }
        var affinity = new byte[enemies.Length * EnemyTables.AffinityRowSize];
        foreach (var (id, element, flags) in affinities)
        {
            affinity[(id * EnemyTables.AffinityRowSize) + ((int)element * 2) + 1] = (byte)flags;
        }
        var ids = new byte[EnemyTables.IdHeaderSize];
        "ENEMY\0\0\0"u8.CopyTo(ids);
        return new()
        {
            [EnemyTables.EnemyTablePath] = table,
            [EnemyTables.AffinityTablePath] = affinity,
            [EnemyTables.IdTablePath] = ids,
        };
    }

    // f_0150_001 with two spawns: spawn 0 (facing 90°) has two variants, spawn 1 one; a row names spawn 5, which the
    // layout hasn't. Enemy 2 (level 7) is weak to fire and resists ice.
    private static Dictionary<string, byte[]> Sample()
    {
        var files = EnemyFiles([(1, 1), (3, 40), (7, 90)],
            (2, AffinityElement.Fire, AffinityFlags.Weak), (2, AffinityElement.Ice, AffinityFlags.Resist),
            (1, AffinityElement.Dark, AffinityFlags.Null));
        files[EnemyPlacementTable.Path] = Placements(
            new(150, 1, 0, 1, 1, Anchor: 0),
            new(150, 1, 0, 2, 0, Kind: 21, Flags: 257, Condition: unchecked((int)0xff01ffff)),
            new(150, 1, 1, 1, 1),
            new(150, 1, 5, 0, 0, Kind: 0),
            new(151, 1, 0, 2, 0));
        files[EncounterTable.Path] = Encounters([], [2, 2], [1, 2]);
        files[FieldAiTable.Path] = Ai((1500, 60), (1700, 135));
        files[PlacedObjects.EnemyPath(150, 1)] = FieldGeometryTests.Layout("ENM",
            ("enemy_000", new(100, 0, 200), 90, Vector3.Zero), ("enemy_001", new(300, 0, 400), 0, Vector3.Zero));
        return files;
    }

    [Fact]
    public void PlacementRowsReadTheirFieldSpawnEncounterAndAiRow()
    {
        var rows = EnemyPlacementTable.Parse(Placements(new Row(153, 13, 4, 31, 40, Kind: 21, Anchor: 4, Respawn: 600,
            Scale: 0.5f)));

        var row = Assert.Single(rows!);
        Assert.Equal((153, 13, 4, 31, 21, 40, 4, 600, 0.5f),
            (row.FieldMajor, row.FieldMinor, row.Spawn, row.Encounter, row.Kind, row.Ai, row.Anchor, row.Respawn,
                row.Scale));
        Assert.Equal("f_0153_013", row.Field);
    }

    [Fact]
    public void TablesOfTheWrongShapeAreRefused()
    {
        var placements = Placements(new Row(1, 1, 0, 0, 0));
        placements[0] = (byte)'X';
        Assert.Null(EnemyPlacementTable.Parse(placements));
        Assert.Null(EnemyPlacementTable.Parse(Placements(new Row(1, 1, 0, 0, 0)).AsSpan(..^1)));
        Assert.Null(EncounterTable.Parse(new byte[EncounterTable.RowSize + 1]));
        Assert.Null(FieldAiTable.Parse(Ai((1, 1)).AsSpan(..^2)));
        Assert.Null(FieldAiTable.Parse([1, 2, 3]));
    }

    [Fact]
    public void EncountersListTheirEnemiesWithoutEmptySlots()
    {
        var encounters = EncounterTable.Parse(Encounters([], [5, 0, 7]))!;

        Assert.Empty(encounters[0].Enemies);
        Assert.Equal([5, 7], encounters[1].Enemies);
        Assert.Equal(0x200000, encounters[1].Flags);
    }

    [Fact]
    public void TheEncounterTableTakesTheGames12ByteTailButNoOther()
    {
        var table = Encounters([], [5]);

        Assert.Equal(2, EncounterTable.Parse([.. table, .. new byte[12]])!.Count);
        Assert.Null(EncounterTable.Parse([.. table, .. new byte[8]]));
    }

    [Fact]
    public void TheAiTableGivesEachRowsSightRadiusAndFullAngle()
    {
        var sights = FieldAiTable.Parse(Ai((1500, 60), (1700, 135), (2500, 360)))!;

        Assert.Equal([new(1500, 60), new(1700, 135), new(2500, 360)], sights);
    }

    [Fact]
    public void AnAiTableWhoseSightFieldsArentTwoBytesIsRefused()
    {
        // One row whose field 8 is four bytes: the pairs still run on, so only the size check refuses it.
        var fields = FieldAiTable.FieldsPerRow;
        var bytes = new byte[4 + (fields * 4) + (fields * 2) + 2];
        var offset = 0;
        for (var f = 0; f < fields; f++)
        {
            var size = f == 8 ? 4 : 2;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4 + (f * 4)), (ushort)offset);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6 + (f * 4)), (ushort)size);
            offset += size;
        }

        Assert.Null(FieldAiTable.Parse(bytes));
    }

    [Fact]
    public void SpawnsJoinTheirRowsByRecordIdNotPosition()
    {
        // The .enm's ids start at 1, as in some of the game's fields: the row naming spawn 1 belongs to the first
        // record, and the row naming spawn 0 has no record.
        var files = Sample();
        var layout = FieldGeometryTests.Layout("ENM", ("enemy_001", new(100, 0, 200), 0, Vector3.Zero));
        BinaryPrimitives.WriteInt32LittleEndian(layout.AsSpan(0x10), 1);
        files[PlacedObjects.EnemyPath(150, 1)] = layout;

        var field = FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0150_001"])!.Fields.Single();

        var spawn = Assert.Single(field.Spawns);
        Assert.Equal(1, spawn.Id);
        Assert.Equal([1], spawn.Variants.Select(v => v.Spawn));
        Assert.Equal([0, 0, 5], field.Unplaced.Select(v => v.Spawn).Order());
    }

    [Fact]
    public void EncountersAndAiRowsPastTheirTablesAreLeftOut()
    {
        var files = Sample();
        files[EnemyPlacementTable.Path] = Placements(new Row(150, 1, 0, 9, 7), new Row(150, 1, 1, -1, -1));

        var data = FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0150_001"])!;

        Assert.Empty(data.Encounters);
        Assert.Empty(data.Sights);
        Assert.Empty(data.Enemies);
        Assert.Equal(2, data.Fields.Single().Spawns.Sum(s => s.Variants.Count));
    }

    [Fact]
    public void BuildJoinsEachSpawnWithItsRowsAndKeepsOnlyWhatTheFieldsUse()
    {
        var files = Sample();

        var data = FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0150_001"])!;

        var field = Assert.Single(data.Fields);
        Assert.Equal("f_0150_001", field.Field);
        Assert.Equal(2, field.Spawns.Count);
        var first = field.Spawns[0];
        Assert.Equal((0, "enemy_000", new Vector3(100, 0, 200), 90f), (first.Id, first.Name, first.At, first.Facing));
        Assert.Equal([1, 2], first.Variants.Select(v => v.Encounter));
        Assert.Equal([1], field.Spawns[1].Variants.Select(v => v.Spawn));
        Assert.Equal(5, Assert.Single(field.Unplaced).Spawn);
        Assert.Equal([0, 1, 2], data.Encounters.Select(e => e.Id));
        Assert.Equal([1, 2], data.Enemies.Select(e => e.Id));
        Assert.Equal([0, 1], data.Sights.Keys.Order());
        Assert.Equal(new Sight(1700, 135), data.Sights[1]);
    }

    [Fact]
    public void AFieldWithSpawnsButNoRowsStillListsItsSpawns()
    {
        var files = Sample();
        files[PlacedObjects.EnemyPath(160, 1)] = FieldGeometryTests.Layout("ENM", ("enemy_000", Vector3.Zero, 0, Vector3.Zero));

        var data = FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0160_001", "f_0001_001"])!;

        var field = Assert.Single(data.Fields);
        Assert.Equal("f_0160_001", field.Field);
        Assert.Empty(Assert.Single(field.Spawns).Variants);
    }

    [Fact]
    public void BuildIsNullWithoutATable()
    {
        var files = Sample();
        files.Remove(FieldAiTable.Path);

        Assert.Null(FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0150_001"]));
    }

    [Fact]
    public void TheJsonCarriesTheBuildSightWeaknessesAndVariants()
    {
        var files = Sample();
        var json = FieldEnemies.Write(FieldEnemies.Build(p => files.GetValueOrDefault(p), ["f_0150_001"])!);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(FieldEnemies.Format, root.GetProperty("format").GetInt32());
        Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
        Assert.Equal(FieldEnemies.Source, root.GetProperty("source").GetString());
        Assert.Contains("encounter", root.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()));
        var spawn = root.GetProperty("fields")[0].GetProperty("spawns")[0];
        Assert.Equal(90, spawn.GetProperty("facing").GetDouble());
        var variant = spawn.GetProperty("variants")[1];
        Assert.Equal((2, 0, 21, -1, 257, "0xff01ffff"), (variant.GetProperty("encounter").GetInt32(),
            variant.GetProperty("ai").GetInt32(), variant.GetProperty("kind").GetInt32(),
            variant.GetProperty("anchor").GetInt32(), variant.GetProperty("flags").GetInt32(),
            variant.GetProperty("condition").GetString()));
        var sight = root.GetProperty("sight")[1];
        Assert.Equal((1, 1700, 135), (sight.GetProperty("ai").GetInt32(), sight.GetProperty("radius").GetInt32(),
            sight.GetProperty("angle").GetInt32()));
        Assert.Equal([1, 2], root.GetProperty("encounters")[2].GetProperty("enemies").EnumerateArray().Select(e => e.GetInt32()));
        var enemy = root.GetProperty("enemies")[1];
        Assert.Equal((2, 7, 90), (enemy.GetProperty("id").GetInt32(), enemy.GetProperty("level").GetInt32(),
            enemy.GetProperty("hp").GetInt32()));
        Assert.Equal(["fire"], enemy.GetProperty("weak").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["ice"], enemy.GetProperty("resist").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["dark"], root.GetProperty("enemies")[0].GetProperty("null").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(0, root.GetProperty("enemies")[0].GetProperty("weak").GetArrayLength());
    }

    [Fact]
    public void TheRunWritesTheFileAndTheCheckFindsItCurrentThenStale()
    {
        var root = Directory.CreateTempSubdirectory("field-enemies-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields"));
            File.WriteAllText(Path.Combine(root, FieldEnemiesRun.ReleasedFields), "f_0150_001\n");
            var files = Sample();
            byte[]? Read(string p) => files.GetValueOrDefault(p);
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.Equal(0, FieldEnemiesRun.Run([], Read, root, output, error));
            Assert.True(File.Exists(Path.Combine(root, FieldEnemiesRun.DataPath)));
            Assert.Equal(0, FieldEnemiesRun.Run(["--check"], Read, root, output, error));
            Assert.Contains("is current", output.ToString(), StringComparison.Ordinal);

            files[EncounterTable.Path] = Encounters([], [2], [1, 2]);
            Assert.Equal(1, FieldEnemiesRun.Run(["--check"], Read, root, output, error));
            Assert.Contains("is stale", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, FieldEnemiesRun.Run(["--bogus"], Read, root, output, error));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TheRunFailsWhenATableCannotBeRead()
    {
        var root = Directory.CreateTempSubdirectory("field-enemies-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields"));
            File.WriteAllText(Path.Combine(root, FieldEnemiesRun.ReleasedFields), "f_0150_001\n");
            var error = new StringWriter();

            Assert.Equal(1, FieldEnemiesRun.Run([], _ => null, root, new StringWriter(), error));
            Assert.Contains("couldn't read", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // The committed file is pinned to the build the world model is, and lists released fields only (#2193): a new
    // game build or a field leaving the list fails here until the file is regenerated.
    [Fact]
    public void TheCommittedFileIsOnTheWorldModelsBuildAndHoldsReleasedFieldsOnly()
    {
        var repo = Repository();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, FieldEnemiesRun.DataPath)));
        var released = File.ReadAllLines(Path.Combine(repo, FieldEnemiesRun.ReleasedFields)).Select(l => l.Trim())
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(GeometryJson.Build, doc.RootElement.GetProperty("build").GetString());
        Assert.Equal(FieldEnemies.Format, doc.RootElement.GetProperty("format").GetInt32());
        var fields = doc.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()!)
            .ToList();
        Assert.NotEmpty(fields);
        Assert.All(fields, f => Assert.Contains(f, released));
    }

    private static string Repository()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Metaphor.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Metaphor.slnx");
    }
}
