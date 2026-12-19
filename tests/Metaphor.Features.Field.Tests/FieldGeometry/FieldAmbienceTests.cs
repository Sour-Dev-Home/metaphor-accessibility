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

        var field = Assert.Single(FieldAmbienceReader.Build(p => files.GetValueOrDefault(p), [Field]));

        Assert.Empty(field.Emitters);
        Assert.Equal([new CrowdVolume(0, new(10, 0, 20), new(2560, 1456, 100), 2), new CrowdVolume(1, new(20, 0, 20), new(2560, 1456, 100), 1)],
            field.Crowds);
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
