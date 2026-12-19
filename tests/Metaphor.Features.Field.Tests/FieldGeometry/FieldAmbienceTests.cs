using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>A field's fixed sound sources (#2196, docs/findings/field-ambient-sounds-static.md): the model sound
/// files, the cue kinds, the join with the scene layout, the crowd volumes, the JSON and the committed file's build.
/// Made-up bytes only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class FieldAmbienceTests
{
    private const string Field = "f_0001_001";

    // A model sound file: version 2, the count, 0x100, a 0x100-byte path field, then 0xb0-byte rows.
    internal static byte[] Sounds(params (int Cue, float Near, float Far, int Mode, int Slot, Vector3 Offset)[] rows)
    {
        var bytes = new byte[0x100 + (rows.Length * ModelSounds.RowSize)];
        BitConverter.GetBytes(2).CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 4);
        BitConverter.GetBytes(0x100).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x100 + (i * ModelSounds.RowSize);
            BitConverter.GetBytes(2).CopyTo(bytes, at);
            Encoding.ASCII.GetBytes($"add_sound_{i + 1}").CopyTo(bytes, at + 0x24);
            Vec(bytes, at + 0x50, rows[i].Offset);
            BitConverter.GetBytes(3).CopyTo(bytes, at + 0x70);
            BitConverter.GetBytes(rows[i].Mode).CopyTo(bytes, at + 0x74);
            BitConverter.GetBytes(rows[i].Cue).CopyTo(bytes, at + 0x90);
            BitConverter.GetBytes(rows[i].Near).CopyTo(bytes, at + 0x94);
            BitConverter.GetBytes(rows[i].Far).CopyTo(bytes, at + 0x98);
            BitConverter.GetBytes((ushort)rows[i].Slot).CopyTo(bytes, at + 0x9e);
        }
        return bytes;
    }

    private static void Vec(byte[] bytes, int at, Vector3 v)
    {
        BitConverter.GetBytes(v.X).CopyTo(bytes, at);
        BitConverter.GetBytes(v.Y).CopyTo(bytes, at + 4);
        BitConverter.GetBytes(v.Z).CopyTo(bytes, at + 8);
    }

    // A scene with one entry of the kind (model 222) at the position, turned a quarter about the vertical when asked.
    private static byte[] SceneOf(int kind, Vector3 at, bool turn = false)
    {
        var bytes = DoorPlacesTests.Scene([], (kind, 0, at));
        if (turn)
        {
            var entry = bytes.Length - LayoutScene.EntrySize;
            BitConverter.GetBytes(0.70710677f).CopyTo(bytes, entry + 0x74);
            BitConverter.GetBytes(0.70710677f).CopyTo(bytes, entry + 0x7c);
        }
        return bytes;
    }

    private static Dictionary<string, byte[]> Sample()
    {
        var files = new Dictionary<string, byte[]>
        {
            [DoorPlaces.ScenePath(1, 1)] = SceneOf(4, new(100, 10, 200), turn: true),
            [ModelSounds.AmbientPath(4, 222)] = Sounds((28, 1000, 3000, 2, 0, new(100, 0, 0)), (28, 1000, 3000, 2, 0, new(100, 0, 0))),
            [ModelSounds.AnimationPath(4, 222)] = Sounds((15, -1, -1, 1, 0, default), (15, -1, -1, 1, 2, default), (4, -1, -1, 1, 1, default)),
        };
        return files;
    }

    [Fact]
    public void ModelSoundsReadTheRowsAndRefuseABadHeaderOrCount()
    {
        var rows = ModelSounds.Parse(Sounds((28, 1000, 3000, 2, 3, new(1, 2, 3))));

        Assert.NotNull(rows);
        var row = Assert.Single(rows);
        Assert.Equal(("add_sound_1", 28, 1000f, 3000f, 2, 3), (row.Name, row.Cue, row.Near, row.Far, row.Mode, row.Slot));
        Assert.Equal(new Vector3(1, 2, 3), row.Offset);
        var wrong = Sounds((1, 0, 0, 1, 0, default));
        BitConverter.GetBytes(1).CopyTo(wrong, 0);
        Assert.Null(ModelSounds.Parse(wrong));
        var long_ = Sounds((1, 0, 0, 1, 0, default));
        BitConverter.GetBytes(9).CopyTo(long_, 4);
        Assert.Null(ModelSounds.Parse(long_));
        Assert.Null(ModelSounds.Parse(new byte[10]));
    }

    [Fact]
    public void LoopingCuesHaveAKindAndTheRestAreEvents()
    {
        Assert.Equal(29, AmbientCues.LoopCount);
        Assert.Equal(AmbientCues.Fire, AmbientCues.Kind(15));
        Assert.Equal(AmbientCues.Water, AmbientCues.Kind(30));
        Assert.Equal(AmbientCues.Ship, AmbientCues.Kind(1105));
        Assert.True(AmbientCues.Loops(85));
        Assert.Equal(AmbientCues.Event, AmbientCues.Kind(4));
        Assert.False(AmbientCues.Loops(4));
        Assert.Contains(AmbientCues.Kind(25), AmbientCues.Kinds);
    }

    [Fact]
    public void BuildJoinsTheSceneToTheAmbientFileAndTheLoopingAnimationCues()
    {
        var files = Sample();

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        // The two identical ambient rows are one emitter; the animation file gives its one looping cue (slots 0 and 2),
        // not the door cue.
        Assert.Equal([(28, "asx", "water"), (15, "asu", "fire")], field.Emitters.Select(e => (e.Cue, e.Source, e.CueKind))
            .OrderBy(e => e.Item2 == "asx" ? 0 : 1));
        var water = field.Emitters.Single(e => e.Cue == 28);
        Assert.Equal(new Vector3(100, 10, 200), water.At);
        Assert.Equal((1000f, 3000f), (water.Near, water.Far));
        // A quarter turn about the vertical takes the offset (100, 0, 0) to (0, 0, -100).
        Assert.Equal(0f, water.Spot!.Value.X - 100f, 1);
        Assert.Equal(-100f, water.Spot.Value.Z - 200f, 1);
        var fire = field.Emitters.Single(e => e.Cue == 15);
        Assert.Null(fire.Spot);
        Assert.Equal([0, 2], fire.Slots);
        Assert.True(fire.Loops);
        Assert.Equal(0, field.Unplaced);
    }

    [Fact]
    public void ASoundOfAPrefabTurnedOrScaledIsUnplacedAndAFieldWithNoSoundsIsLeftOut()
    {
        var files = Sample();
        files[DoorPlaces.ScenePath(1, 1)] = DoorPlacesTests.Scene([("a_pf.layout", new(1, 2, 3), true)]);
        files[DoorPlaces.PrefabPath("a_pf.layout")] = SceneOf(4, new(5, 5, 5));

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        Assert.Empty(field.Emitters);
        Assert.Equal(2, field.Unplaced);
        Assert.Empty(FieldAmbienceReader.Build(_ => null, [Field]));
        files.Remove(ModelSounds.AmbientPath(4, 222));
        files.Remove(ModelSounds.AnimationPath(4, 222));
        Assert.Empty(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));
    }

    [Fact]
    public void CrowdVolumesCarryTheirPlaceSizeAndHowManyTableRowsNameThem()
    {
        var ght = new byte[0x10 + (2 * LayoutRecords.RecordSize)];
        "GCL\0"u8.CopyTo(ght);
        BitConverter.GetBytes(2).CopyTo(ght, 0xc);
        for (var i = 0; i < 2; i++)
        {
            var at = 0x10 + (i * LayoutRecords.RecordSize);
            BitConverter.GetBytes(i).CopyTo(ght, at);
            Encoding.ASCII.GetBytes($"collision_gaya_{i:D3}").CopyTo(ght, at + 4);
            Vec(ght, at + 0x44, new(10 * (i + 1), 0, 20));
            Vec(ght, at + 0x68, new(2560, 1456, 100));
        }
        var table = new byte[0x10 + (3 * 0xcc)];
        "GAYATBL\0"u8.CopyTo(table);
        foreach (var (row, name) in new[] { (0, "collision_gaya_000"), (1, "collision_gaya_000"), (2, "collision_gaya_001") })
        {
            Encoding.ASCII.GetBytes(name).CopyTo(table, 0x10 + (row * 0xcc) + 0x8c);
        }
        var files = new Dictionary<string, byte[]>
        {
            ["COMMON/field/source/layout/collision/f_0001_001.ght"] = ght,
            ["COMMON/field/source/layout/collision/f_0001_001.ghttbl"] = table,
        };

        // Unused flag slots are 0xffff. The first row of volume 0 names flags 4478 and 4475, its second 4475 again;
        // volume 1's row none.
        for (var row = 0; row < 3; row++)
        {
            table.AsSpan(0x10 + (row * 0xcc) + 0x14, 0x1c).Fill(0xff);
        }
        BitConverter.GetBytes((ushort)4478).CopyTo(table, 0x10 + 0x14);
        BitConverter.GetBytes((ushort)4475).CopyTo(table, 0x10 + 0x16);
        BitConverter.GetBytes((ushort)4475).CopyTo(table, 0x10 + 0xcc + 0x2e);

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        Assert.Empty(field.Emitters);
        Assert.Equal([(0, new Vector3(10, 0, 20), new Vector3(2560, 1456, 100), 2), (1, new Vector3(20, 0, 20), new Vector3(2560, 1456, 100), 1)],
            field.Crowds.Select(c => (c.Id, c.At, c.Size, c.Rows)));
        Assert.Equal([4475, 4478], field.Crowds[0].Flags);
        Assert.Empty(field.Crowds[1].Flags);
    }

    // A placed-object record (.obj or .gmk) whose raw type is category 9901, model 207 (0x00cf26ad).
    private static byte[] Records(string magic, Vector3 at, float yawDegrees)
    {
        var bytes = new byte[0x10 + LayoutRecords.RecordSize];
        Encoding.ASCII.GetBytes(magic + "\0").CopyTo(bytes, 0);
        BitConverter.GetBytes(1).CopyTo(bytes, 0xc);
        Encoding.ASCII.GetBytes("e_1").CopyTo(bytes, 0x10 + 4);
        Vec(bytes, 0x10 + 0x44, at);
        Vec(bytes, 0x10 + 0x50, new(0, yawDegrees, 0));
        Vec(bytes, 0x10 + 0x5c, Vector3.One);
        BitConverter.GetBytes(0x00cf26ad).CopyTo(bytes, 0x10 + 0x68);
        return bytes;
    }

    [Fact]
    public void ObjectAndGimmickRecordsJoinTheirRawTypeToTheModelsSounds()
    {
        var files = new Dictionary<string, byte[]>
        {
            [InteractablesBuilder.ObjectPath(1, 1)] = Records("OBJ", new(1, 2, 3), 0),
            [InteractablesBuilder.GimmickPath(1, 1)] = Records("GMK", new(50, 0, 60), 90),
            [ModelSounds.AmbientPath(9901, 207)] = Sounds((15, 500, 2000, 1, 0, new(10, 0, 0))),
        };

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        Assert.Equal([("gmk", new Vector3(50, 0, 60)), ("obj", new Vector3(1, 2, 3))],
            field.Emitters.Select(e => (e.From, e.At!.Value)).OrderBy(e => e.From, StringComparer.Ordinal));
        Assert.All(field.Emitters, e => Assert.Equal((9901, 207, 15, "fire"), (e.Kind, e.Model, e.Cue, e.CueKind)));
        var obj = field.Emitters.Single(e => e.From == "obj");
        Assert.Equal(new Vector3(11, 2, 3), obj.Spot);
        // A quarter turn about the vertical takes the offset (10, 0, 0) to (0, 0, -10).
        var gmk = field.Emitters.Single(e => e.From == "gmk");
        Assert.Equal(50f, gmk.Spot!.Value.X, 1);
        Assert.Equal(50f, gmk.Spot.Value.Z, 1);
        Assert.Equal(0, field.Unplaced);
    }

    // resrcSndEnv.bin: "RSND", the count, then 0x98-byte rows: a map id at +0, the map's area and number as two u16s
    // at +0xc, the snapshot name at +0x18, four (flag, cue) pairs at +0x58.
    private static byte[] Beds(params (int Area, int Number, string Snapshot, (int Flag, int Cue)[] Cues)[] rows) =>
        Beds([.. rows.Select(r => (-1, r.Area, r.Number, r.Snapshot, r.Cues))]);

    private static byte[] Beds((int Map, int Area, int Number, string Snapshot, (int Flag, int Cue)[] Cues)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * AmbienceBeds.RowSize)];
        "RSND"u8.CopyTo(bytes);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 4);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * AmbienceBeds.RowSize);
            bytes.AsSpan(at, 0x58).Fill(0xff);
            bytes.AsSpan(at + 0x18, 0x40).Clear();
            BitConverter.GetBytes(rows[i].Map).CopyTo(bytes, at);
            BitConverter.GetBytes((ushort)rows[i].Area).CopyTo(bytes, at + 0xc);
            BitConverter.GetBytes((ushort)rows[i].Number).CopyTo(bytes, at + 0xe);
            Encoding.ASCII.GetBytes(rows[i].Snapshot).CopyTo(bytes, at + 0x18);
            bytes.AsSpan(at + 0x58, 0x20).Fill(0xff);
            for (var c = 0; c < rows[i].Cues.Length; c++)
            {
                BitConverter.GetBytes(rows[i].Cues[c].Flag).CopyTo(bytes, at + 0x58 + (c * 8));
                BitConverter.GetBytes(rows[i].Cues[c].Cue).CopyTo(bytes, at + 0x5c + (c * 8));
            }
        }
        return bytes;
    }

    [Fact]
    public void TheBedTableReadsEachMapsSnapshotAndItsFlaggedCuesFirstRowWinning()
    {
        var beds = AmbienceBeds.Parse(Beds(
            (1, 1, "Snapshot_Field_CITY", [(4474, 624), (4471, 628), (-1, 624)]),
            (150, 4, "Snapshot_Field_PLAIN", [(-1, 609)]),
            (150, 4, "Snapshot_Field_ROOM", [(-1, 613)]),
            (2, 4, "Snapshot_Field_CITY", [])));

        Assert.NotNull(beds);
        var city = beds.Fields["f_0001_001"];
        Assert.Equal("city", city.Reverb);
        Assert.Equal([(4474, 624, "crowd"), (4471, 628, "bell"), (-1, 624, "crowd")], city.Cues.Select(c => (c.Flag ?? -1, c.Cue, c.Kind)));
        Assert.Null(city.Cues[2].Flag);
        Assert.Equal(("plain", "desert"), (beds.Fields["f_0150_004"].Reverb, beds.Fields["f_0150_004"].Cues.Single().Kind));
        Assert.Empty(beds.Fields["f_0002_004"].Cues);
        Assert.Empty(beds.Maps);
        Assert.True(AmbienceBeds.OpenAir("desert"));
        Assert.False(AmbienceBeds.OpenAir("cave"));
        Assert.Equal(AmbienceBeds.Other, AmbienceBeds.Kind(9999));
        Assert.Null(AmbienceBeds.Parse(new byte[8]));
        var bad = Beds((1, 1, "x", []));
        BitConverter.GetBytes(5).CopyTo(bad, 4);
        Assert.Null(AmbienceBeds.Parse(bad));
    }

    [Fact]
    public void AFieldWithNoRowOfItsOwnTakesTheRowOfItsMapId()
    {
        var beds = AmbienceBeds.Parse(Beds([(181, 1154, 5, "Snapshot_Field_STONE_ROOM", [(-1, 602)]), (7, 1, 1, "Snapshot_Field_CITY", [(-1, 600)])]));

        Assert.NotNull(beds);
        var byMap = beds.For("f_0154_005", [180, 181]);
        Assert.Equal(("map", "cave"), (byMap!.Key, byMap.Cues.Single().Kind));
        Assert.Equal("field", beds.For("f_0001_001", [181])!.Key);
        Assert.Null(beds.For("f_0154_005", [3]));
    }

    // MapData.bin: "MAPD", the count at +8, 0x2c-byte rows from +0x10 with the field's two u16s at +0x8 and +0xa.
    private static byte[] MapData(params (int A, int B)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * 0x2c)];
        "MAPD"u8.CopyTo(bytes);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            BitConverter.GetBytes((ushort)rows[i].A).CopyTo(bytes, 0x10 + (i * 0x2c) + 0x8);
            BitConverter.GetBytes((ushort)rows[i].B).CopyTo(bytes, 0x10 + (i * 0x2c) + 0xa);
        }
        return bytes;
    }

    [Fact]
    public void BuildFindsTheBedByTheMapIdsMapDataGivesTheField()
    {
        var files = new Dictionary<string, byte[]>
        {
            // Map 2 is f_0001_001; the bed row has map id 2 but names another field.
            [AmbienceBeds.Path] = Beds([(2, 1154, 5, "Snapshot_Field_STONE_ROOM", [(-1, 602)])]),
            [Metaphor.Core.Navigation.NavMapFiles.ArchivePath] = MapData((0xffff, 0xffff), (3, 3), (1, 1)),
        };

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        Assert.Equal(("map", "cave"), (field.Bed!.Key, field.Bed.Cues.Single().Kind));
        files.Remove(Metaphor.Core.Navigation.NavMapFiles.ArchivePath);
        Assert.Empty(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));
    }

    [Fact]
    public void AFieldGetsItsBedAndAFieldWithOnlyABedIsKept()
    {
        var files = new Dictionary<string, byte[]> { [AmbienceBeds.Path] = Beds((1, 1, "Snapshot_Field_CITY", [(-1, 600)])) };

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field, "f_0002_001"]));

        Assert.Equal(Field, field.Field);
        Assert.Equal("wind", field.Bed!.Cues.Single().Kind);
        var json = FieldAmbienceReader.Write([field]);
        using var doc = JsonDocument.Parse(json);
        var bed = doc.RootElement.GetProperty("fields")[0].GetProperty("bed");
        Assert.Equal("city", bed.GetProperty("reverb").GetString());
        Assert.Equal("field", bed.GetProperty("key").GetString());
        Assert.True(bed.GetProperty("open_air").GetBoolean());
        var cue = bed.GetProperty("cues")[0];
        Assert.Equal((JsonValueKind.Null, 600, "wind"), (cue.GetProperty("flag").ValueKind, cue.GetProperty("cue").GetInt32(), cue.GetProperty("kind").GetString()));
    }

    [Fact]
    public void TheJsonCarriesTheBuildTheUnverifiedListAndNoCueNames()
    {
        var files = Sample();
        var json = FieldAmbienceReader.Write(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
        Assert.Equal(FieldAmbienceReader.Format, root.GetProperty("format").GetInt32());
        Assert.Contains("near", root.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()));
        var emitter = root.GetProperty("fields")[0].GetProperty("emitters")[0];
        Assert.Equal(4, emitter.GetProperty("model")[0].GetInt32());
        Assert.False(emitter.GetProperty("spot").ValueKind == JsonValueKind.Null && emitter.GetProperty("cue").GetInt32() == 28);
        Assert.DoesNotContain("add_sound", json, StringComparison.Ordinal);
        Assert.Equal("scene", emitter.GetProperty("from").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("fields")[0].GetProperty("bed").ValueKind);
    }

    [Fact]
    public void TheRunWritesTheFileAndTheCheckFindsItCurrentThenStale()
    {
        var root = Directory.CreateTempSubdirectory("field-ambient-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields"));
            File.WriteAllText(Path.Combine(root, FieldEnemiesRun.ReleasedFields), Field + "\n");
            var files = Sample();
            byte[]? Read(string p) => files.GetValueOrDefault(p);
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.Equal(0, FieldAmbienceRun.Run([], Read, root, output, error));
            Assert.True(File.Exists(Path.Combine(root, FieldAmbienceRun.DataPath)));
            Assert.Equal(0, FieldAmbienceRun.Run(["--check"], Read, root, output, error));
            Assert.Contains("is current", output.ToString(), StringComparison.Ordinal);

            files[ModelSounds.AmbientPath(4, 222)] = Sounds((30, -1, -1, 1, 0, default));
            Assert.Equal(1, FieldAmbienceRun.Run(["--check"], Read, root, output, error));
            Assert.Contains("is stale", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, FieldAmbienceRun.Run(["--bogus"], Read, root, output, error));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // The committed file is pinned to the build the world model is, and lists released fields only: a new game
    // build or a field leaving the list fails here until the file is regenerated.
    [Fact]
    public void TheCommittedFileIsOnTheWorldModelsBuildAndHoldsReleasedFieldsOnly()
    {
        var repo = Repository();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, FieldAmbienceRun.DataPath)));
        var released = File.ReadAllLines(Path.Combine(repo, FieldEnemiesRun.ReleasedFields)).Select(l => l.Trim())
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(GeometryJson.Build, doc.RootElement.GetProperty("build").GetString());
        Assert.Equal(FieldAmbienceReader.Format, doc.RootElement.GetProperty("format").GetInt32());
        var fields = doc.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()!).ToList();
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
