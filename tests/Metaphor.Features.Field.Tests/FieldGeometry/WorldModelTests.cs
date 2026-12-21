using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The world model's one pass (#1869): a status per field from how its files read and parse, an index with
/// every map id, and a file per field in the shape the chapter file had. Made-up bytes and maps only.</summary>
[Trait("Category", "Unit")]
public sealed class WorldModelTests
{
    private static readonly byte[] Hit = FieldGeometryTests.Layout("COL", ("e_1", new(0, 0, 0), 0, new(10, 10, 10)));

    // A MapData.bin: magic, the row count at +8, then 0x2c-byte rows whose u16s at +8 and +0xa name the file.
    private static byte[] MapData(params (int A, int B)?[] rows)
    {
        var bytes = new byte[NavMapFiles.HeaderSize + (rows.Length * NavMapFiles.RowSize)];
        "MAPD"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = NavMapFiles.HeaderSize + (i * NavMapFiles.RowSize);
            BitConverter.GetBytes((ushort)(rows[i]?.A ?? 0xffff)).CopyTo(bytes, at + 8);
            BitConverter.GetBytes((ushort)(rows[i]?.B ?? 0xffff)).CopyTo(bytes, at + 0xa);
        }
        return bytes;
    }

    private static Func<string, CpkFile> Lookup(Dictionary<string, CpkFile> files) =>
        path => files.TryGetValue(path, out var file) ? file : new(null, CpkFileStatus.NotFound);

    private static CpkFile Read(byte[] bytes) => new(bytes, CpkFileStatus.Read);

    private static ArchiveCache Cache(Dictionary<string, CpkFile> files) =>
        new(paths => paths.ToDictionary(p => p, Lookup(files), StringComparer.Ordinal));

    [Fact]
    public void AFieldWhoseFilesAllParseIsParsed()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [FieldGeometryBuilder.NavPath(1, 1)] = Read(FieldGeometryTests.Stairs()),
            [FieldExits.HitPath(1, 1)] = Read(Hit),
        };

        var (status, reasons) = WorldModel.Check(1, 1, Lookup(files));

        Assert.Equal(MapStatus.Parsed, status);
        Assert.Empty(reasons);
    }

    [Fact]
    public void AFieldWithNoNavIsPartialAndOneWithNothingIsFailed()
    {
        var hitOnly = new Dictionary<string, CpkFile> { [FieldExits.HitPath(1, 1)] = Read(Hit) };

        Assert.Equal("Partial: no .NAV", Normal(WorldModel.Check(1, 1, Lookup(hitOnly))));
        Assert.Equal("Failed: no files", Normal(WorldModel.Check(1, 1, Lookup([]))));
    }

    [Fact]
    public void AFieldWithOnlyASceneLayoutIsASceneStageNotFailed()
    {
        var sceneOnly = new Dictionary<string, CpkFile> { [DoorPlaces.ScenePath(1, 1)] = Read(DoorPlacesTests.Scene([])) };
        var packedScene = new Dictionary<string, CpkFile> { [DoorPlaces.ScenePath(1, 1)] = new(null, CpkFileStatus.Packed) };

        // #2202: a scene layout alone is what an event's stage has, so the index tells it apart from a field with nothing.
        Assert.Equal("SceneStage: no .NAV or layout files, only a scene .layout",
            Normal(WorldModel.Check(1, 1, Lookup(sceneOnly))));
        Assert.Equal("Failed: no .NAV; scene .layout packed", Normal(WorldModel.Check(1, 1, Lookup(packedScene))));
    }

    [Fact]
    public void TheIndexWritesASceneStageAsSceneStage()
    {
        using var index = JsonDocument.Parse(WorldModel.WriteIndex(
            [new(5, "f_0017_001", MapStatus.SceneStage, ["no .NAV or layout files, only a scene .layout"])]));

        Assert.Equal("scene-stage", index.RootElement.GetProperty("maps")[0].GetProperty("status").GetString());
    }

    [Fact]
    public void ASceneLayoutThatDoesNotParseMakesAParsedFieldPartial()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [FieldGeometryBuilder.NavPath(1, 1)] = Read(FieldGeometryTests.Stairs()),
            [DoorPlaces.ScenePath(1, 1)] = Read([1, 2, 3]),
        };

        Assert.Equal("Partial: scene .layout unparsed", Normal(WorldModel.Check(1, 1, Lookup(files))));
    }

    [Fact]
    public void APackedFileAndOneThatDoesNotParseAreReasons()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [FieldGeometryBuilder.NavPath(1, 1)] = new(null, CpkFileStatus.Packed),
            [FieldExits.HitPath(1, 1)] = Read([1, 2, 3]),
            [FieldGeometryBuilder.PosPath(1, 1)] = Read(FieldGeometryTests.Layout("POS", ("p", Vector3.Zero, 0, Vector3.Zero))),
        };

        Assert.Equal("Partial: .NAV packed; .hit unparsed",
            Normal(WorldModel.Check(1, 1, Lookup(files))));
    }

    [Fact]
    public void GenerateWritesAFileAFieldAndIndexesEveryMap()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [NavMapFiles.ArchivePath] = Read(MapData((1, 1), null, (1, 1), (2, 2))),
            [FieldGeometryBuilder.NavPath(1, 1)] = Read(FieldGeometryTests.Stairs()),
        };
        var written = new Dictionary<string, string>();
        var log = new List<string>();

        var entries = WorldModel.Generate(Cache(files), (name, json) => written.Add(name, json), log.Add);

        Assert.Equal(["f_0001_001.json", "index.json"], written.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["f_0001_001: parsed", "f_0002_002: failed (no files)"], log);
        Assert.Equal(
        [
            new(0, "f_0001_001", MapStatus.Parsed, []),
            new(1, null, MapStatus.Failed, ["MapData.bin names no field"]),
            new(2, "f_0001_001", MapStatus.Parsed, []),
            new(3, "f_0002_002", MapStatus.Failed, ["no files"]),
        ], entries!.Select(e => e with { Reasons = [.. e.Reasons] }), new EntryComparer());

        using var field = JsonDocument.Parse(written["f_0001_001.json"]);
        Assert.Equal(WorldModel.Format, field.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(GeometryJson.Build, field.RootElement.GetProperty("build").GetString());
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(written["f_0001_001.json"])));
        Assert.Equal([0, 2], links["f_0001_001"].Maps);

        using var index = JsonDocument.Parse(written["index.json"]);
        var maps = index.RootElement.GetProperty("maps").EnumerateArray().ToList();
        Assert.Equal(4, maps.Count);
        Assert.Equal("failed", maps[1].GetProperty("status").GetString());
        Assert.Equal(WorldModel.IndexFormat, index.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(JsonValueKind.Null, maps[1].GetProperty("field").ValueKind);
        Assert.Equal("MapData.bin names no field", maps[1].GetProperty("reasons")[0].GetString());
    }

    [Fact]
    public void TheRunRemovesAFieldFileThisPassDidNotWrite()
    {
        var folder = Directory.CreateTempSubdirectory("world-model-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "f_0002_002.json"), "{}");
            File.WriteAllText(Path.Combine(folder.FullName, "notes.txt"), "kept");
            var files = new Dictionary<string, CpkFile>
            {
                [NavMapFiles.ArchivePath] = Read(MapData((1, 1), (2, 2))),
                [FieldGeometryBuilder.NavPath(1, 1)] = Read(FieldGeometryTests.Stairs()),
            };
            var output = new StringWriter();

            Assert.Equal(0, WorldModelRun.Run(Cache(files), folder.FullName, output, TextWriter.Null));

            Assert.Equal(["f_0001_001.json", "index.json", "notes.txt"],
                folder.GetFiles().Select(f => f.Name).Order(StringComparer.Ordinal));
            Assert.StartsWith("wrote 1 of 2 fields and the index of 2 maps: 1 parsed, 1 failed", output.ToString(),
                StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // The --all pass into the repository's own folder writes the same report --guidance-report does (#2212).
    [Fact]
    public void TheRunIntoTheRepositoryWritesTheWholeGuidanceReport()
    {
        var root = Directory.CreateTempSubdirectory("world-model-root-");
        try
        {
            var folder = Path.Combine(root.FullName, WorldModel.Folder);
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(Path.Combine(root.FullName, "data", "objectives"));
            File.WriteAllText(Path.Combine(root.FullName, FieldEnemiesRun.DataPath), """
                {"fields": [{"field": "f_0001_001", "spawns": [{"id": 0, "name": "enemy_000", "at": [0, 0, 0], "facing": 0,
                  "variants": []}]}], "sight": [], "encounters": [], "enemies": []}
                """);
            var files = new Dictionary<string, CpkFile>
            {
                [NavMapFiles.ArchivePath] = Read(MapData((1, 1))),
                [FieldGeometryBuilder.NavPath(1, 1)] = Read(FieldGeometryTests.Stairs()),
            };

            Assert.Equal(0, WorldModelRun.Run(Cache(files), folder, TextWriter.Null, TextWriter.Null));

            using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName, GuidanceReportRun.ReportPath)));
            Assert.Equal("enemy_000", report.RootElement.GetProperty("enemyAreas")[0].GetProperty("unfilled")[0].GetString());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void GenerateWithNoMapTableWritesNothing()
    {
        var written = new List<string>();

        Assert.Null(WorldModel.Generate(Cache([]), (name, _) => written.Add(name), _ => { }));
        Assert.Empty(written);
    }

    [Fact]
    public void TheCacheReadsAFileOnceAndForgetsOnlyBigOnes()
    {
        var calls = 0;
        var cache = new ArchiveCache(paths =>
        {
            calls++;
            return paths.ToDictionary(p => p, p => Read(new byte[p == "big" ? ArchiveCache.KeptSize + 1 : 4]),
                StringComparer.Ordinal);
        });

        cache.Prefetch(["big", "small"]);
        cache.Read("small");
        cache.Forget();
        cache.Read("small");
        Assert.Equal(1, calls);
        cache.Read("big");
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData("--all", "f_0150_002")]
    [InlineData("--all", "--objective-routes", "1-2")]
    [InlineData("f_0150_002", "--out-dir", "x")]
    [InlineData("--all", "--out", "x.json")]
    [InlineData("--all", "--interactables", "x.json")]
    [InlineData("--all", "--trail", "x.txt")]
    public void AllTakesNoFieldsOrRowsAndOutDirNeedsAll(params string[] rest)
    {
        var folder = Directory.CreateTempSubdirectory("field-geometry-");
        try
        {
            var exe = Path.Combine(folder.FullName, "game.exe");
            File.WriteAllBytes(exe, []);
            File.WriteAllBytes(Path.Combine(folder.FullName, "base.cpk"), []);
            string? Environment(string name) => name == "METAPHOR_GAME_EXE" ? exe : null;

            Assert.Equal(2, FieldGeometryCommand.Run(["base.cpk", .. rest], Environment, TextWriter.Null, TextWriter.Null));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AllOnAnArchiveWithNoMapTableFailsAndWritesNothing()
    {
        var folder = Directory.CreateTempSubdirectory("field-geometry-");
        try
        {
            var exe = Path.Combine(folder.FullName, "game.exe");
            File.WriteAllBytes(exe, []);
            File.WriteAllBytes(Path.Combine(folder.FullName, "base.cpk"), []);
            string? Environment(string name) => name == "METAPHOR_GAME_EXE" ? exe : null;
            var outDir = Path.Combine(folder.FullName, "maps");

            var code = FieldGeometryCommand.Run(["base.cpk", "--all", "--out-dir", outDir], Environment, TextWriter.Null,
                TextWriter.Null);

            Assert.Equal(1, code);
            Assert.Empty(Directory.GetFiles(outDir));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // The status and reasons as one line, so a tuple compares by value.
    private static string Normal((MapStatus Status, IReadOnlyList<string> Reasons) result) =>
        $"{result.Status}: {string.Join("; ", result.Reasons)}";

    private sealed class EntryComparer : IEqualityComparer<MapEntry>
    {
        public bool Equals(MapEntry? x, MapEntry? y) => x is not null && y is not null && x.Map == y.Map &&
            x.Field == y.Field && x.Status == y.Status && x.Reasons.SequenceEqual(y.Reasons);

        public int GetHashCode(MapEntry obj) => obj.Map;
    }
}
