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

    [Fact]
    public void TheRunPutsEachFieldsIconsInTheWorldWithItsMapsFrame()
    {
        var root = Directory.CreateTempSubdirectory("check-icons").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, WorldModel.Folder));
            File.WriteAllText(Path.Combine(root, WorldModel.Folder, "f_0001_001.json"), Yard);
            // Map 1's record 1: x = 1000 - 10·px, z = 1000 - 10·py, so (0, 0) is e_1 and (100, 100) the door.
            var files = new Dictionary<string, byte[]>
            {
                [Metaphor.Features.Field.MapIconPoints.ExistingPath] = MapIconPointsTests.Existing((1, 1, 0), (2, 1, 0)),
                [Metaphor.Features.Field.MapIconPoints.ArchivePath(1, 1, 0)] = MapIconPointsTests.File((0, 0, 4, 0), (100, 100, 4, 1)),
                [Metaphor.Features.Field.MiniMapFrames.SetDataPath] = MiniMapFramesTests.Sets((1, [(1, -1)])),
                [Metaphor.Features.Field.MiniMapFrames.DataPath] = MiniMapFramesTests.Data((0, 0, 0, 1), (1, 1000, 1000, 10)),
            };
            var output = new StringWriter();

            var code = IconCheck.Run(path => files.GetValueOrDefault(path), root, released: false, output, TextWriter.Null);

            Assert.Equal(0, code);
            Assert.Equal(
            [
                "near f_0001_001 kind 4 #0 (1000, 1000): nearest volume e_1 at 0",
                "near f_0001_001 kind 4 #1 (0, 0): nearest door door_0001 at 0",
                "icons kind 4: 2 of 2 near a feature",
            ], output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheRunStopsWhenTheTablesCantBeRead()
    {
        var error = new StringWriter();

        Assert.Equal(1, IconCheck.Run(_ => null, ".", released: false, TextWriter.Null, error));
        Assert.Contains("can't be read", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("base.cpk --released")]
    [InlineData("base.cpk --check-icons f_0001_001")]
    [InlineData("base.cpk --check-icons --all")]
    [InlineData("--check-icons")]
    public void TheIconCheckTakesOnlyTheArchiveAndReleased(string args)
    {
        Assert.Equal(2, FieldGeometryCommand.Run(args.Split(' '), _ => null, TextWriter.Null, TextWriter.Null));
    }
}
