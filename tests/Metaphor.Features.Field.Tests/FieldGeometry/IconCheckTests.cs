using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The minimap check (#1869 check (b), docs/findings/world-model-minimap-icons-static.md): each icon point in
/// world <c>x, z</c> against the nearest model feature, props and enemy spawns aside. Made-up files only.</summary>
[Trait("Category", "Unit")]
public sealed class IconCheckTests
{
    private const string Yard = """
        {"fields": [{"field": "f_0001_001", "maps": [1],
          "volumes": [{"name": "e_1", "at": [1000, 0, 1000], "to": null}],
          "arrivals": [],
          "doors": [{"name": "door_0001", "at": [0, 0, 0], "to": null}],
          "objects": [{"kind": "prop", "name": "box", "at": [5000, 0, 5000]}, {"kind": "enemy", "name": "e", "at": [-5000, 0, 0]},
            {"kind": "npc", "name": "npc_000", "at": [5000, 0, 5400]}]}]}
        """;

    [Fact]
    public void AnIconNamesTheNearestFeatureButNeverAPropOrAnEnemy()
    {
        var lines = IconCheck.Compare("f_0001_001", Yard, [(4, 0, 100, 0), (1, 1, 5000, 5000), (1, 2, -5000, 0)]);

        Assert.Equal(
        [
            "near f_0001_001 kind 4 #0 (100, 0): nearest door door_0001 at 100",
            "far f_0001_001 kind 1 #1 (5000, 5000): nearest npc npc_000 at 400",
            "far f_0001_001 kind 1 #2 (-5000, 0): nearest door door_0001 at 5000",
        ], lines.Select(l => l.ToString()));
        Assert.Equal(["icons kind 1: 0 of 2 near a feature", "icons kind 4: 1 of 1 near a feature"], IconCheck.Counts(lines));
    }

    [Fact]
    public void AFieldWithNoFeatureSaysSo()
    {
        var line = Assert.Single(IconCheck.Compare("f_0002_001",
            """{"fields": [{"field": "f_0002_001", "volumes": [], "arrivals": [], "doors": [], "objects": []}]}""",
            [(4, 0, 0, 0)]));

        Assert.False(line.Near);
        Assert.Equal("far f_0002_001 kind 4 #0 (0, 0): no feature", line.ToString());
    }

    // Three fields with icons: f_0001_001 has a model and map 1's frame; f_0002_001 has no model file; f_0003_001's
    // model names map 9, which has no frame. Map 1's record 1: x = 1000 - 10·px, z = 1000 - 10·py, so (0, 0) is e_1
    // and (100, 100) the door.
    private static string[] RunOn(bool released, params string[] releasedFields)
    {
        var root = Directory.CreateTempSubdirectory("check-icons").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, WorldModel.Folder));
            File.WriteAllText(Path.Combine(root, WorldModel.Folder, "f_0001_001.json"), Yard);
            File.WriteAllText(Path.Combine(root, WorldModel.Folder, "f_0003_001.json"),
                """{"fields": [{"field": "f_0003_001", "maps": [9], "volumes": [], "arrivals": [], "doors": [], "objects": []}]}""");
            File.WriteAllLines(Path.Combine(root, WorldCheckRun.ReleasedList), ["# released", .. releasedFields]);
            var files = new Dictionary<string, byte[]>
            {
                [Metaphor.Features.Field.MapIconPoints.ExistingPath] =
                    MapIconPointsTests.Existing((1, 1, 0), (2, 1, 0), (3, 1, 0)),
                [Metaphor.Features.Field.MapIconPoints.ArchivePath(1, 1, 0)] =
                    MapIconPointsTests.File((0, 0, 4, 0), (100, 100, 4, 1)),
                [Metaphor.Features.Field.MapIconPoints.ArchivePath(2, 1, 0)] = MapIconPointsTests.File((0, 0, 2, 0)),
                [Metaphor.Features.Field.MapIconPoints.ArchivePath(3, 1, 0)] = MapIconPointsTests.File((0, 0, 2, 0)),
                [Metaphor.Features.Field.MiniMapFrames.SetDataPath] = MiniMapFramesTests.Sets((1, [(1, -1)])),
                [Metaphor.Features.Field.MiniMapFrames.DataPath] =
                    MiniMapFramesTests.Data((0, 0, 0, 1), (1, 1000, 1000, 10)),
            };
            var output = new StringWriter();

            Assert.Equal(0, IconCheck.Run(path => files.GetValueOrDefault(path), root, released, output, TextWriter.Null));
            return output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheRunPutsEachFieldsIconsInTheWorldWithItsMapsFrameAndCountsTheFieldsItSkips()
    {
        Assert.Equal(
        [
            "near f_0001_001 kind 4 #0 (1000, 1000): nearest volume e_1 at 0",
            "near f_0001_001 kind 4 #1 (0, 0): nearest door door_0001 at 0",
            "icons kind 4: 2 of 2 near a feature",
            "icons: 1 fields compared, 2 with icons skipped (no model file or no minimap frame)",
        ], RunOn(released: false));
    }

    [Fact]
    public void WithReleasedTheRunLooksOnlyAtTheReleasedFields()
    {
        Assert.Equal(
            ["icons: 0 fields compared, 1 with icons skipped (no model file or no minimap frame)"],
            RunOn(released: true, "f_0003_001"));
    }

    [Fact]
    public void TheRunStopsWhenTheTablesCantBeRead()
    {
        var error = new StringWriter();

        Assert.Equal(1, IconCheck.Run(_ => null, ".", released: false, TextWriter.Null, error));
        Assert.Contains("can't be read", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("base.cpk f_0001_001 --released", true)]
    [InlineData("base.cpk --check-icons f_0001_001", true)]
    [InlineData("base.cpk --check-icons --all", true)]
    [InlineData("base.cpk --check-icons --out x.txt", true)]
    [InlineData("base.cpk --check-icons --out-dir x", true)]
    [InlineData("base.cpk --check-icons --interactables x.json", true)]
    [InlineData("base.cpk --check-icons --trail x.txt", true)]
    [InlineData("base.cpk --check-icons --objective-routes 1-2", true)]
    [InlineData("base.cpk --check-icons", false)]
    [InlineData("base.cpk --check-icons --released", false)]
    public void TheIconCheckTakesOnlyTheArchiveAndReleased(string args, bool usage)
    {
        var folder = Directory.CreateTempSubdirectory("check-icons-args");
        try
        {
            var exe = Path.Combine(folder.FullName, "game.exe");
            File.WriteAllBytes(exe, []);
            File.WriteAllBytes(Path.Combine(folder.FullName, "base.cpk"), []);
            var error = new StringWriter();

            var code = FieldGeometryCommand.Run(args.Split(' '),
                name => name == "METAPHOR_GAME_EXE" ? exe : null, TextWriter.Null, error);

            Assert.Equal(usage, code == 2 && error.ToString().StartsWith("usage:", StringComparison.Ordinal));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}

