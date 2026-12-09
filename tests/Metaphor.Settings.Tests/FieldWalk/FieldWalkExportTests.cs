using System.Text.Json;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk's export (#1871): one walk as one JSON file with its hand-made map's layout, transcript,
/// path and summary, for replaying it elsewhere; any map but a hand-made one is refused, so no game data leaves.</summary>
[Trait("Category", "Unit")]
public sealed class FieldWalkExportTests
{
    [Fact]
    public void TheBrokenBendsExportHoldsItsLayoutTranscriptPathAndWhyItFailed()
    {
        var export = WalkExport.Of("bend-broken", new FollowTheModPlayer(), budgetMilliseconds: 20_000);

        using var json = JsonDocument.Parse(export.ToJson());
        var root = json.RootElement;
        Assert.Equal(WalkExport.FormatVersion, root.GetProperty("format").GetInt32());
        var layout = root.GetProperty("layout");
        var map = Assert.Single(layout.GetProperty("maps").EnumerateArray());
        Assert.Equal(2, map.GetProperty("ground").GetArrayLength());
        Assert.Contains(map.GetProperty("walls").EnumerateArray(), wall =>
            (wall.GetProperty("x1").GetSingle(), wall.GetProperty("z1").GetSingle(), wall.GetProperty("x2").GetSingle(),
             wall.GetProperty("z2").GetSingle()) == (100f, 0f, 100f, 700f));
        Assert.Equal("trigger", map.GetProperty("things")[0].GetProperty("kind").GetString());
        var route = Assert.Single(layout.GetProperty("route").EnumerateArray());
        Assert.Equal(150f, route.GetProperty("z").GetSingle());
        Assert.Equal("Find the shrine", layout.GetProperty("objective").GetProperty("text").GetString());
        var bump = root.GetProperty("transcript").EnumerateArray()
            .First(entry => entry.GetProperty("kind").GetString() == "cue" &&
                entry.GetProperty("sound").GetProperty("name").GetString() == "Bump");
        Assert.Equal("hold", bump.GetProperty("sound").GetProperty("action").GetString());
        Assert.True(bump.GetProperty("sound").GetProperty("hertz").GetDouble() > 0);
        Assert.True(bump.TryGetProperty("heading", out _));
        Assert.True(root.GetProperty("path").GetArrayLength() > 10);
        var summary = root.GetProperty("summary");
        Assert.False(summary.GetProperty("reached").GetBoolean());
        Assert.Contains("walls", summary.GetProperty("why").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheWallsAreTheGroundsEdgesWithNoGroundBeyond()
    {
        var walls = WalkExport.Walls([new Ground(-100, 0, 100, 1000, 0), new Ground(100, 700, 1000, 1000, 0)]);

        Wall[] expected =
        [
            new(-100, 0, -100, 1000), new(100, 0, 100, 700), new(-100, 0, 100, 0), new(-100, 1000, 100, 1000),
            new(1000, 700, 1000, 1000), new(100, 700, 1000, 700), new(100, 1000, 1000, 1000),
        ];
        Assert.Equal(expected, walls);
    }

    [Fact]
    public void TheCommandWritesOneFileForAHandMadeMap()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("metaphor-walk-export-").FullName, "tower.json");

        var (code, output) = WalkCommand.Capture("export", "tower", file);

        Assert.Equal(0, code);
        Assert.Contains("wrote", output, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        Assert.True(json.RootElement.GetProperty("summary").GetProperty("reached").GetBoolean());
    }

    [Fact]
    public void ThePathKeepsAPoseEveryTenthOfASecondAndBothSidesOfADoor()
    {
        var path = Enumerable.Range(0, 20).Select(n => new WalkPose(n * 20, 3, 0, 0, n * 4, 0))
            .Append(new WalkPose(400, 3, 0, 0, 900, 0))
            .ToList();

        var thinned = WalkExport.Thin(path);

        Assert.Equal([0L, 100, 200, 300, 380, 400], thinned.Select(pose => pose.Ms));
    }

    [Fact]
    public void TheCommandTakesTheRoutePlayerAndRefusesABadLineOrAnUnwritableFile()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-walk-export-").FullName;

        Assert.Equal(0, WalkCommand.Capture("export", "tower", Path.Combine(folder, "route.json"), "--player", "route").Code);
        using (var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "route.json"))))
        {
            Assert.Equal("route", json.RootElement.GetProperty("summary").GetProperty("player").GetString());
        }
        Assert.Equal(2, WalkCommand.Capture("export", "tower").Code);
        Assert.Equal(2, WalkCommand.Capture("export", "tower", Path.Combine(folder, "x.json"), "--player", "nobody").Code);
        var (code, output) = WalkCommand.Capture("export", "tower", Path.Combine(folder, "missing", "x.json"));
        Assert.Equal((2, true), (code, output.Contains("cannot write", StringComparison.Ordinal)));
    }

    [Fact]
    public void EveryTestMapIsHandMadeAndAMapOnAWalkSurfaceIsNot()
    {
        Assert.All(TestMaps.All.Keys, name => Assert.True(WalkExport.IsHandMade(name), name));
        var real = TestMaps.Tower with
        {
            World = new InMemoryWorldModel(TestMaps.Tower.World.Maps[0] with { Surface = new NoGround() }),
        };

        Assert.False(WalkExport.IsHandMade(real));
    }

    [Theory]
    [InlineData("f_101_1")]
    [InlineData("extracted/field/f_101_1.bin")]
    [InlineData("Tower")]
    public void ExportRefusesAnyMapButAHandMadeOne(string map)
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("metaphor-walk-export-").FullName, "walk.json");

        var (code, output) = WalkCommand.Capture("export", map, file);

        Assert.Equal(2, code);
        Assert.Contains("refused", output, StringComparison.Ordinal);
        Assert.False(File.Exists(file));
        Assert.Throws<ArgumentException>(() => WalkExport.Of(map, new FollowTheModPlayer()));
    }

    private sealed class NoGround : IWalkSurface
    {
        public float? GroundAt(float x, float z, float fromY, float climb) => null;
    }
}
