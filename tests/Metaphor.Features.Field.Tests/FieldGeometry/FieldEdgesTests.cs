using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Edges and heights (#2197): made-up <c>.NAV</c> files of one 8 × 8 tile of 10-unit cells (x and z 0 to 80,
/// an agent radius of 5 and height of 15) over made-up triangle meshes; no game data. Then the shipped files'
/// conventions.</summary>
[Trait("Category", "Unit")]
public sealed class FieldEdgesTests
{
    private const int Size = 8;
    private const float Cell = 10;

    // A floor from x0 to x1 at height y, across z -100 to 200, as two triangles.
    private static (Vector3[], int[]) Floor(float x0, float x1, float y) =>
        ([new(x0, y, -100), new(x1, y, -100), new(x1, y, 200), new(x0, y, 200)], [0, 1, 2, 0, 2, 3]);

    // A wall at x from y -500 to 100, across z -100 to 200.
    private static (Vector3[], int[]) Wall(float x) =>
        ([new(x, -500, -100), new(x, 100, -100), new(x, 100, 200), new(x, -500, 200)], [0, 1, 2, 0, 2, 3]);

    private static byte[] Mesh(params (Vector3[] Vertices, int[] Indices)[] parts)
    {
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        foreach (var (v, i) in parts)
        {
            indices.AddRange(i.Select(x => x + vertices.Count));
            vertices.AddRange(v);
        }
        return FieldGeometryTests.Source([.. vertices], [.. indices]);
    }

    // The tile with each cell's height and area as given (63 and 0 by default), over the mesh.
    private static FieldEdgesData Edges(byte[] mesh, Func<int, int, byte>? height = null, Func<int, int, byte>? area = null)
    {
        var layer = NavBytes.Layer.Open(0, 0, Size, Cell);
        var heights = new byte[Size * Size];
        var areas = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                heights[x + (y * Size)] = height?.Invoke(x, y) ?? 0;
                areas[x + (y * Size)] = area?.Invoke(x, y) ?? 63;
            }
        }
        var nav = NavBytes.File([(layer with { Heights = heights, Areas = areas }).Entry()], cellSize: Cell,
            tileCells: Size, gap: mesh);
        var graph = new WalkGraph(NavMeshFile.Parse(nav)!);
        return FieldEdges.Find(graph, NavSourceMesh.Parse(nav)!, AreaGraph.Build(graph).AreaOf);
    }

    [Fact]
    public void AnEdgeOverALowerFloorIsALedgeWithItsDrop()
    {
        var edges = Edges(Mesh(Floor(-100, 80, 0), Floor(80, 300, -50)));

        var ledge = Assert.Single(edges.Ledges);
        Assert.Equal((DropBand.Step, 50f, 50f, Size, new Vector2(1, 0)),
            (ledge.Band, ledge.Drop, ledge.MaxDrop, ledge.Cells, ledge.Out));
        Assert.Equal((new Vector3(80, 0, 5), new Vector3(80, 0, 75)), (ledge.From, ledge.To));
        Assert.All(ledge.Points, p => Assert.Equal(80, p.X));
    }

    [Theory]
    [InlineData(-200, DropBand.Fall)]
    [InlineData(-400, DropBand.High)]
    public void ADeeperFloorIsADeeperBand(float below, DropBand band) =>
        Assert.Equal(band, Assert.Single(Edges(Mesh(Floor(-100, 80, 0), Floor(80, 300, below))).Ledges).Band);

    [Fact]
    public void AWallPastTheEdgeOrALevelFloorIsNoLedge()
    {
        Assert.Empty(Edges(Mesh(Floor(-100, 80, 0), Floor(80, 300, -50), Wall(85))).Ledges);
        Assert.Empty(Edges(Mesh(Floor(-100, 300, 0))).Ledges);
    }

    [Fact]
    public void NoFloorBelowIsAnOpenLedge()
    {
        var ledge = Assert.Single(Edges(Mesh(Floor(-100, 80, 0))).Ledges);

        Assert.Equal((DropBand.Open, (float?)null), (ledge.Band, ledge.Drop));
    }

    [Fact]
    public void ASteepBankBelowIsADropToTheBank()
    {
        // From x 80 the ground falls 190 over 40, too steep to stand on; at the first probe (x 90) it is at -57.5.
        (Vector3[], int[]) bank = ([new(80, -10, -100), new(120, -200, -100), new(120, -200, 200), new(80, -10, 200)],
            [0, 1, 2, 0, 2, 3]);

        var ledge = Assert.Single(Edges(Mesh(Floor(-100, 80, 0), bank)).Ledges);

        Assert.Equal((DropBand.Step, 57.5f), (ledge.Band, ledge.Drop));
    }

    // A floor from x0 to x1 and z0 to z1 at height y.
    private static (Vector3[], int[]) Patch(float x0, float x1, float z0, float z1, float y) =>
        ([new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1)], [0, 1, 2, 0, 2, 3]);

    [Fact]
    public void AFloorJustAboveThePastTheEdgeIsNoLedge() =>
        Assert.Empty(Edges(Mesh(Floor(-100, 80, 0), Floor(80, 300, 10), Floor(80, 300, -50))).Ledges);

    [Fact]
    public void AFloorOnlyAtTheSecondProbeGivesTheDrop()
    {
        // The first probe (x 90) has nothing under it; the second (x 105) has the floor 50 below.
        var ledge = Assert.Single(Edges(Mesh(Floor(-100, 80, 0), Floor(95, 300, -50))).Ledges);

        Assert.Equal((DropBand.Step, 50f), (ledge.Band, ledge.Drop));
    }

    [Fact]
    public void OneEdgeOverTwoDepthsIsOneLedgeBandedByItsDeepest()
    {
        // Past x 80 the floor is 50 below for z under 40, 400 below beyond.
        var ledge = Assert.Single(Edges(Mesh(Floor(-100, 80, 0), Patch(80, 300, -100, 40, -50), Patch(80, 300, 40, 200, -400))).Ledges);

        Assert.Equal((DropBand.High, 50f, 400f, Size), (ledge.Band, MathF.Round(ledge.Drop!.Value), MathF.Round(ledge.MaxDrop!.Value), ledge.Cells));
    }

    [Fact]
    public void TheStageWritesEachReleasedFieldAndRemovesOthers()
    {
        var root = Directory.CreateTempSubdirectory("edges-").FullName;
        try
        {
            Assert.Equal(1, FieldEdgesRun.Run(_ => null, root, FieldEdgesRun.Folder, TextWriter.Null, TextWriter.Null));
            Directory.CreateDirectory(Path.Combine(root, FieldEdgesRun.Folder));
            File.WriteAllText(Path.Combine(root, WorldCheckRun.ReleasedList), "# released\nf_0001_001\n");
            File.WriteAllText(Path.Combine(root, FieldEdgesRun.Folder, "f_0002_002.json"), "{}");

            Assert.Equal(0, FieldEdgesRun.Run(_ => null, root, FieldEdgesRun.Folder, TextWriter.Null, TextWriter.Null));

            Assert.Equal(["f_0001_001.json"], Directory.EnumerateFiles(Path.Combine(root, FieldEdgesRun.Folder)).Select(Path.GetFileName));
            var json = File.ReadAllText(Path.Combine(root, FieldEdgesRun.Folder, "f_0001_001.json"));
            Assert.Equal("0 ledges (0 step, 0 fall, 0 high, 0 open), 0 stairs, 0 ramps, 0 water", FieldEdgesRun.Summary(json));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheEdgesStageWantsAnArchive() =>
        Assert.Equal(2, FieldGeometryCommand.Run(["--edges"], _ => null, TextWriter.Null, TextWriter.Null));

    [Fact]
    public void StairsCellsThatClimbAreStairsWithTheirWayUp()
    {
        // Columns 2 to 6 rise 10 a column, at the stairs' area; the rest is level.
        var edges = Edges(Mesh(Floor(-100, 300, 0)), (x, _) => (byte)(Math.Clamp(x - 2, 0, 4) * 10),
            (x, _) => x is >= 2 and <= 6 ? FieldEdges.StairsArea : (byte)63);

        var stairs = Assert.Single(edges.Slopes);
        Assert.Equal(("stairs", 40, 40f, new Vector2(1, 0)), (stairs.Kind, stairs.Cells, stairs.Rise, stairs.Up));
        Assert.Equal((25f, 65f), (stairs.Bottom.X, stairs.Top.X));
    }

    [Fact]
    public void SteepCellsOfAnotherAreaAreARamp()
    {
        // Every column 20 above the last, down the other way: a grade of 2 where two cells lie each side.
        var edges = Edges(Mesh(Floor(-100, 300, 0)), (x, _) => (byte)((Size - 1 - x) * 20));

        var ramp = Assert.Single(edges.Slopes);
        Assert.Equal(("ramp", 32, 60f, new Vector2(-1, 0)), (ramp.Kind, ramp.Cells, ramp.Rise, ramp.Up));
    }

    [Fact]
    public void AGentleSlopeIsNoRamp() =>
        Assert.Empty(Edges(Mesh(Floor(-100, 300, 0)), (x, _) => (byte)(x * 2)).Slopes);

    [Fact]
    public void WaterCellsAreAWaterArea()
    {
        var edges = Edges(Mesh(Floor(-100, 300, 0)), area: (x, y) => x < 2 && y < 3 ? FieldEdges.WaterAreaId : (byte)63);

        var water = Assert.Single(edges.Water);
        Assert.Equal((6, new Vector3(5, 0, 5), new Vector3(15, 0, 25)), (water.Cells, water.Min, water.Max));
    }

    [Fact]
    public void TheFileCarriesTheBuildAndReadsBack()
    {
        var ledge = new Ledge(-1, new(0, 1, 2), new(3, 1, 2), 4, DropBand.High, 400, 420, new(0, -1), [new(0, 1, 2)]);
        var json = FieldEdgesRun.Write("f_0001_001", null, new([ledge], [], []));

        using var document = JsonDocument.Parse(json);
        Assert.Equal((FieldEdgesRun.Format, GeometryJson.Build), (document.RootElement.GetProperty("format").GetInt32(),
            document.RootElement.GetProperty("build").GetString()));
        var back = Assert.Single(FieldEdgesRun.Ledges(json));
        Assert.Equal(((int?)null, DropBand.High, (float?)400, new Vector3(0, 1, 2)),
            (back.Area, back.Band, back.Drop, Assert.Single(back.Points)));
    }

    // The staleness check: one file a released field, none else, each of this format and the build the world model is.
    [Fact]
    public void EveryReleasedFieldHasAFileOfThisBuild()
    {
        var root = ObjectiveDataTests.RepositoryRoot();
        var released = WorldCheckRun.Released(root).Order(StringComparer.Ordinal).ToList();
        var folder = Path.Combine(root, FieldEdgesRun.Folder);

        Assert.Equal(released, Directory.EnumerateFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Order(StringComparer.Ordinal).ToList());
        foreach (var field in released)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, field + ".json")));
            Assert.Equal((FieldEdgesRun.Format, GeometryJson.Build, field), (document.RootElement.GetProperty("format").GetInt32(),
                document.RootElement.GetProperty("build").GetString(), document.RootElement.GetProperty("field").GetString()));
        }
    }
}
