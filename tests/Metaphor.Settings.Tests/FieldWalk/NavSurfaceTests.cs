using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk's ground on a map of the game's (#2037): the navmesh's cells, and the floor of the file's
/// triangle mesh they leave out, short of its walls. Made-up bytes, except on the two chapter 1 maps.</summary>
[Trait("Category", "Unit")]
public sealed class NavSurfaceTests
{
    private const float Cell = 20;
    private const int Size = 8;

    // Two floors of cells (x 0 to 160 and 320 to 480, z 0 to 160) and nothing but mesh floor between them, its sides
    // open at z -20 and walled at z 180.
    private static readonly (Vector3[] Vertices, int[] Indices) Floor = Quad(new(-20, 0, -20), new(500, 0, -20), new(500, 0, 180), new(-20, 0, 180));
    private static readonly (Vector3[] Vertices, int[] Indices) SideWall = Upright(-20, 180, 500, 180);

    [Fact]
    public void TheFloorTheCellsLeaveOutIsGround()
    {
        Assert.Null(Surface(withMesh: false, Floor, SideWall).GroundAt(240, 80, 0, 30));
        Assert.Equal(0, Surface(withMesh: true, Floor, SideWall).GroundAt(240, 80, 0, 30));
    }

    [Fact]
    public void ABodysWidthFromAWallAndPastTheFloorsEdgeIsNotGround()
    {
        var surface = Surface(withMesh: true, Floor, SideWall);

        Assert.NotNull(surface.GroundAt(240, 180 - FakeFieldGame.BodyRadius - 5, 0, 30));
        Assert.Null(surface.GroundAt(240, 180 - FakeFieldGame.BodyRadius + 5, 0, 30));
        Assert.NotNull(surface.GroundAt(240, -15, 0, 30));
        Assert.Null(surface.GroundAt(240, -25, 0, 30));
    }

    [Fact]
    public void AWallAcrossTheFloorStopsThePlayer()
    {
        var surface = Surface(withMesh: true, Floor, SideWall, Upright(240, -20, 240, 180));

        Assert.NotNull(surface.GroundAt(185, 80, 0, 30));
        Assert.Null(surface.GroundAt(195, 80, 0, 30));
        Assert.Null(surface.GroundAt(240, 80, 0, 30));
    }

    [Fact]
    public void AFloorOutOfStepOrUnderALowCeilingIsNotGround()
    {
        Assert.Null(Surface(withMesh: true, Floor).GroundAt(240, 80, 100, 30));
        // The made-up file's agent is 15 high.
        Assert.Null(Surface(withMesh: true, Floor, Quad(new(160, 10, -20), new(320, 10, -20), new(320, 10, 180), new(160, 10, 180)))
            .GroundAt(240, 80, 0, 5));
    }

    // As under the stairs of f_0002_001 (map 5) at (-571, 1760): a ramp rises from the floor it stands on.
    [Fact]
    public void ThePlayerWalksUpARampNotIntoTheFloorBelowIt()
    {
        var surface = Surface(withMesh: true, Floor, Quad(new(160, 0, -20), new(320, 16, -20), new(320, 16, 180), new(160, 0, 180)));

        Assert.Equal(1.5f, surface.GroundAt(175, 80, 0, 5)!.Value, 3);
    }

    // The made-up agent steps 2 and is 15 high: a riser of 2 is a step; a fence just over it, a bar at the head and one
    // between are walls.
    [Theory]
    [InlineData(-5, 2, true)]
    [InlineData(-5, 4, false)]
    [InlineData(14, 30, false)]
    [InlineData(6, 8, false)]
    public void AWallAtAnyHeightOfTheBodyStopsThePlayerAndAStepDoesNot(float bottom, float top, bool ground)
    {
        var bar = Quad(new(240, bottom, -20), new(240, bottom, 180), new(240, top, 180), new(240, top, -20));

        Assert.Equal(ground, Surface(withMesh: true, Floor, bar).GroundAt(230, 80, 0, 5) is not null);
    }

    // #1580: a listed hole from x 215 to 265 is walked over where a body clears the walls, and never counts as one where
    // there is floor, or where the ground refuses the player for a wall.
    [Fact]
    public void AListedHoleIsGroundOnlyWhereNoFloorAndNoWallIs()
    {
        var floors = new[]
        {
            Quad(new(-20, 0, -20), new(215, 0, -20), new(215, 0, 180), new(-20, 0, 180)),
            Quad(new(265, 0, -20), new(500, 0, -20), new(500, 0, 180), new(265, 0, 180)),
        };
        WorldMap Map(params (Vector3[] Vertices, int[] Indices)[] walls) => new(
            9, "Stair Head", 9002, 1, [], [], Surface: Surface(withMesh: true, [.. floors, .. walls]))
        {
            Holes = [new(new(215, 0, 80), new(265, 0, 80))],
        };
        var pillar = Upright(240, 100, 240, 130);

        Assert.Equal(0, Map().GroundAt(240, 110, 0, 30));
        Assert.Null(Map().HoleAt(205, 80, 0, 30));
        Assert.Null(Map(pillar).GroundAt(240 - 5, 110, 0, 30));
        Assert.Null(Map(pillar).HoleAt(240 - 5, 110, 0, 30));
        Assert.Equal(0, Map(pillar).GroundAt(240, 40, 0, 30));
    }

    [Fact]
    public void OfTwoFloorsInStepThePlayerKeepsToTheirOwn()
    {
        // A mesh floor 25 above the first cells.
        var surface = Surface(withMesh: true, Floor, Quad(new(-20, 25, -20), new(160, 25, -20), new(160, 25, 180), new(-20, 25, 180)));

        Assert.Equal(25, surface.GroundAt(80, 80, 25, 30));
        Assert.Equal(0, surface.GroundAt(80, 80, 0, 30));
    }

    [Fact]
    public void AMapOfTheWorldModelWalksOnItsMeshToo()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-nav-surface-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "index.json"), """
                {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
                """);
            File.WriteAllText(Path.Combine(folder, "f_0009_001.json"), """
                {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7]}]}
                """);
            var bytes = Nav(Floor);

            var world = FieldFilesWorld.Load(folder, (_, _) => new WalkGraph(NavMeshFile.Parse(bytes)!), (_, _) => NavSourceMesh.Parse(bytes));

            Assert.Equal(0, world.Map(7)!.GroundAt(240, 80, 0, 30));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Map 164's opening at x 11000 to 11480 and map 176's path from z -13720 to -14540
    // (docs/findings/navmesh-gaps-island-stairs-edge-static.md, game build 548ddc95).
    [GameArchiveFact]
    public void TheNarrowFloorsOfMaps164And176AreGround()
    {
        var game = GameArchive.Find(Environment.GetEnvironmentVariable)!;
        var (cells, wide) = (Map(game, 153, 9, withMesh: false), Map(game, 153, 9, withMesh: true));

        // About 100 units across in cells, 200 for a body of radius 50 in the mesh.
        Assert.InRange(Across(cells), 80, 120);
        Assert.InRange(Across(wide), 160, 240);

        // Unbroken from cells to cells, without leaving the path's height by more than a step at a time.
        var (path, before) = (Map(game, 153, 21, withMesh: true), Map(game, 153, 21, withMesh: false));
        Assert.True(Along(path), "the path breaks off");
        Assert.False(Along(before));
        Assert.True(Along((NavSurface)RealMapsTests.GameWalks().World.Map(176)!.Surface!), "the walks' world has no mesh");

        static int Across(NavSurface map) =>
            Enumerable.Range(0, 100).Count(i => map.GroundAt(11240, -3700 + (i * 5), 0, FakeFieldGame.Climb) is not null) * 5;
    }

    // Whether every 20 units of map 176's path have ground somewhere across it, each in step with the one before.
    private static bool Along(NavSurface map)
    {
        var height = Enumerable.Range(-20, 40).Select(i => i * 50f)
            .Select(y => map.Graph!.CellAt(new Vector3(20, y, -13700), 50) is { } cell ? map.Graph.Centre(cell).Y : (float?)null)
            .First(y => y is not null);
        for (var z = -13700; z >= -14560; z -= 20)
        {
            height = Enumerable.Range(-10, 30).Select(i => map.GroundAt(i * 10, z, height!.Value, FakeFieldGame.Climb))
                .FirstOrDefault(y => y is not null);
            if (height is null)
            {
                return false;
            }
        }
        return true;
    }

    private static NavSurface Map(GameArchive game, int a, int b, bool withMesh) =>
        new(() => game.Nav(a, b), withMesh ? () => game.Mesh(a, b) : null);

    private static NavSurface Surface(bool withMesh, params (Vector3[] Vertices, int[] Indices)[] parts)
    {
        var bytes = Nav(parts);
        return new(() => new WalkGraph(NavMeshFile.Parse(bytes)!), withMesh ? () => NavSourceMesh.Parse(bytes) : null);
    }

    private static byte[] Nav(params (Vector3[] Vertices, int[] Indices)[] parts) => NavBytes.File(
        [NavBytes.Layer.Open(0, 0, Size, Cell).Entry(), NavBytes.Layer.Open(2, 0, Size, Cell).Entry()],
        cellSize: Cell, tileCells: Size, gap: Source(parts));

    // The block between a version-3 header and the first tile: vertices, indices, then two zero counts.
    private static byte[] Source((Vector3[] Vertices, int[] Indices)[] parts)
    {
        var bytes = new List<byte>(BitConverter.GetBytes(parts.Sum(part => part.Vertices.Length)));
        foreach (var v in parts.SelectMany(part => part.Vertices))
        {
            bytes.AddRange([.. BitConverter.GetBytes(v.X), .. BitConverter.GetBytes(v.Y), .. BitConverter.GetBytes(v.Z)]);
        }
        bytes.AddRange(BitConverter.GetBytes(parts.Sum(part => part.Indices.Length)));
        var first = 0;
        foreach (var (vertices, indices) in parts)
        {
            bytes.AddRange(indices.SelectMany(i => BitConverter.GetBytes(i + first)));
            first += vertices.Length;
        }
        bytes.AddRange(new byte[8]);
        return [.. bytes];
    }

    private static (Vector3[] Vertices, int[] Indices) Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
        ([a, b, c, d], [0, 1, 2, 0, 2, 3]);

    // A wall from the floor to 200 up, between two spots.
    private static (Vector3[] Vertices, int[] Indices) Upright(float x0, float z0, float x1, float z1) =>
        Quad(new(x0, -5, z0), new(x1, -5, z1), new(x1, 200, z1), new(x0, 200, z0));
}
