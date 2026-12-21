using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The <c>--collision</c> stage (#2461): made-up <c>.COL</c> bytes in the shape
/// docs/findings/field-col-meshes-static.md gives; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class CollisionTests
{
    // A wall 200 long and 100 high across z = 0, standing on y = 0, as two triangles.
    private static readonly Vector3[] Wall = [new(-100, 0, 0), new(100, 0, 0), new(100, 100, 0), new(-100, 100, 0)];
    private static readonly int[] TwoTriangles = [0, 1, 2, 0, 2, 3];

    private static byte[] Mesh(uint flags, int width, Vector3[] vertices, int[] indices)
    {
        var bytes = new byte[28 + (vertices.Length * 12) + (indices.Length * width)];
        "NXS\u0001MESH"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 15);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), flags);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), vertices.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), indices.Length / 3);
        for (var i = 0; i < vertices.Length; i++)
        {
            float[] v = [vertices[i].X, vertices[i].Y, vertices[i].Z];
            for (var f = 0; f < 3; f++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(28 + (i * 12) + (f * 4)), v[f]);
            }
        }
        var at = 28 + (vertices.Length * 12);
        foreach (var index in indices)
        {
            if (width == 1)
            {
                bytes[at] = (byte)index;
            }
            else
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), (ushort)index);
            }
            at += width;
        }
        return bytes;
    }

    private static byte[] Col(params byte[][] meshes)
    {
        var bytes = new List<byte> { 7, 0, 0, (byte)meshes.Length, 0 };
        foreach (var mesh in meshes)
        {
            bytes.AddRange([3, 0, 7, 0]);
            bytes.AddRange(BitConverter.GetBytes(mesh.Length));
            bytes.AddRange(mesh);
        }
        return [.. bytes];
    }

    [Theory]
    [InlineData(1u << 2, 1)]
    [InlineData(1u << 3, 2)]
    public void TheMeshesOfAColFileAreReadAtEitherIndexWidth(uint flags, int width)
    {
        var meshes = ColFile.Parse(Col(Mesh(flags, width, Wall, TwoTriangles), Mesh(flags, width, Wall, [0, 1, 2])));

        Assert.NotNull(meshes);
        Assert.Equal(2, meshes.Count);
        Assert.Equal((3, 7), (meshes[0].Group, meshes[0].Tag));
        Assert.Equal(Wall, meshes[0].Vertices);
        Assert.Equal(TwoTriangles, meshes[0].Indices);
        Assert.Equal([0, 1, 2], meshes[1].Indices);
    }

    [Fact]
    public void BytesAfterTheLastListedMeshAreIgnored() =>
        Assert.Single(ColFile.Parse([.. Col(Mesh(4, 1, Wall, TwoTriangles)), 0x30, 0x18, 0x30])!);

    [Fact]
    public void ACutOrWrongFileIsRefused()
    {
        var good = Col(Mesh(4, 1, Wall, TwoTriangles));

        Assert.Null(ColFile.Parse(good.AsSpan(0, good.Length - 1)));
        Assert.Null(ColFile.Parse(Col(Mesh(4, 1, Wall, [0, 1, 9]))));
        var version = (byte[])good.Clone();
        version[5 + 8 + 8] = 14;
        Assert.Null(ColFile.Parse(version));
        Assert.Empty(ColFile.Parse([7, 0, 0, 0, 0])!);
    }

    [Fact]
    public void AVersion1FilesHeaderIsThreeBytes()
    {
        var mesh = Mesh(4, 1, Wall, TwoTriangles);
        byte[] file = [1, 1, 0, 3, 0, 7, 0, .. BitConverter.GetBytes(mesh.Length), .. mesh];

        var read = Assert.Single(ColFile.Parse(file)!);

        Assert.Equal((3, 7, 2), (read.Group, read.Tag, read.Indices.Count / 3));
    }

    [Fact]
    public void OnlyTheInBandPartOfASlantedWallIsInTheWay()
    {
        // 70 degrees from flat, from z = 0 at the floor to z = 100 at its top: at 50 up it stands at z = 18.2.
        var top = 100 * MathF.Tan(70 * (MathF.PI / 180));
        var ground = Ground(Triangle(new(-100, 0, 0), new(100, 0, 0), new(0, top, 100)));

        var hit = ground.Nearest(new(0, 0, -20), 50, 150);

        Assert.Equal(20 + (50 * 100 / top), hit!.Value.Distance, 1);
    }

    [Fact]
    public void APrefabsEntriesAreMovedByItsOffsetAndATurnedPrefabIsSkipped()
    {
        var scene = DoorPlacesTests.Scene([("a_pf.layout", new(100, 0, 0), false), ("b_pf.layout", default, true)]);
        var prefab = DoorPlacesTests.Scene([], (4, 0, new(1, 2, 3)));

        var placed = CollisionRun.Placements(150, 4, path => path == DoorPlaces.ScenePath(150, 4) ? scene
            : path == DoorPlaces.PrefabPath("a_pf.layout") ? prefab
            : path == DoorPlaces.PrefabPath("b_pf.layout") ? prefab : null, out var skipped);

        Assert.Equal(new Vector3(101, 2, 3), Assert.Single(placed).At);
        Assert.Equal(1, skipped);
    }

    [Fact]
    public void ARunCountsEachReleasedFieldAndReportsItsSpots()
    {
        var root = Directory.CreateTempSubdirectory("collision").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "fields"));
            File.WriteAllText(Path.Combine(root, "data", "fields", "released-fields.txt"), "f_0150_004\n");
            var nav = NavBytes.File([NavBytes.Layer.Open(0, 0).Entry()]);
            var scene = DoorPlacesTests.Scene([], (4, 0, default));
            var scale = scene.Length - LayoutScene.EntrySize + 0x80;
            for (var i = 0; i < 3; i++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(scene.AsSpan(scale + (i * 4)), 1);
            }
            // A floor over the whole 40 by 40 tile, in mesh units (a hundredth).
            var col = Col(Mesh(4, 1, [new(-1, 0, -1), new(2, 0, -1), new(-1, 0, 2)], [0, 1, 2]));
            var output = new StringWriter();

            var code = CollisionRun.Run(path => path == FieldGeometryBuilder.NavPath(150, 4) ? nav
                    : path == DoorPlaces.ScenePath(150, 4) ? scene
                    : path == "COMMON/model/field/collision/o_0004_222_00.COL" ? col : null,
                root, [new ColSpot("f_0150_004", new(5, 0, 5))], output, TextWriter.Null);

            Assert.Equal(0, code);
            Assert.Contains("f_0150_004 1 1 1 1 0 0 16 16 0 0", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("spot 5,0,5: walkable cell, floor 0, on mesh True, no steep mesh within 1000",
                output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheCommandNeedsAnArchive()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--collision"], _ => null, TextWriter.Null, error));
        Assert.Equal(CollisionRun.Usage, error.ToString().Trim());
    }

    private static CollisionGround Ground(params ColTriangle[] triangles) => new(triangles, 100);

    private static ColTriangle Triangle(Vector3 a, Vector3 b, Vector3 c) => new(a, b, c, "m", 0, 0);

    private static ColTriangle[] WallTriangles(float bottom, float top) =>
    [
        Triangle(new(-100, bottom, 0), new(100, bottom, 0), new(100, top, 0)),
        Triangle(new(-100, bottom, 0), new(100, top, 0), new(-100, top, 0)),
    ];

    [Fact]
    public void AWallInTheBandIsFoundAtItsDistanceAcrossTheGround()
    {
        var ground = Ground(WallTriangles(0, 100));

        Assert.Equal(80, ground.Nearest(new(0, 0, 80), 50, 150)!.Value.Distance, 2);
        Assert.Null(ground.Nearest(new(0, 0, 120), 50, 150));
    }

    [Fact]
    public void AStepAnOverhangAndAFloorAreNotInTheWay()
    {
        Assert.Null(Ground(WallTriangles(0, 40)).Nearest(new(0, 0, 10), 50, 150));
        Assert.Null(Ground(WallTriangles(200, 300)).Nearest(new(0, 0, 10), 50, 150));
        // A flat slab at knee height is walked on, not bumped.
        Assert.Null(Ground(Triangle(new(-50, 80, -50), new(50, 80, -50), new(0, 80, 50))).Nearest(default, 50, 150));
    }

    [Fact]
    public void AFloorTriangleHoldsTheGroundNearItsHeight()
    {
        var ground = Ground(Triangle(new(-50, 10, -50), new(50, 10, -50), new(0, 10, 50)));

        Assert.True(ground.HoldsFloor(default, 50));
        Assert.False(ground.HoldsFloor(new(0, 100, 0), 50));
        Assert.False(ground.HoldsFloor(new(80, 10, 0), 50));
    }

    [Fact]
    public void FloorsAreCountedByWhatTheMeshesDoAtThem()
    {
        var ground = Ground([.. WallTriangles(0, 100), Triangle(new(-50, 0, 50), new(50, 0, 50), new(0, 0, 150))]);

        var counts = CollisionRun.Count([new(0, 0, 90), new(0, 0, 40), new(900, 0, 900)], ground, 50, 150, 100, 20);

        Assert.Equal(new CollisionCounts(3, 1, 2, 1), counts);
    }

    [Fact]
    public void APlacementScalesTurnsAndMovesTheMesh()
    {
        var placement = new ColPlacement(4, 788, new(1000, 0, 0),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), new(2, 1, 1));

        var at = placement.Place(new(0.1f, 0.05f, 0));

        Assert.Equal(1000, at.X, 2);
        Assert.Equal(5, at.Y, 2);
        Assert.Equal(-20, at.Z, 2);
        Assert.Equal("COMMON/model/field/collision/o_0004_788_00.COL", placement.Path);
    }

    [Fact]
    public void AFieldPlacesItsObjectRecordsAndSceneEntries()
    {
        var scene = DoorPlacesTests.Scene([], (4, 0, new(5, 6, 7)));
        // The entry's scale at +0x80 of its record, which the fixture leaves zero.
        var scale = scene.Length - LayoutScene.EntrySize + 0x80;
        for (var i = 0; i < 3; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(scene.AsSpan(scale + (i * 4)), 2);
        }
        var obj = new byte[0x10 + (2 * LayoutRecords.RecordSize)];
        Encoding.ASCII.GetBytes("OBJ\0").CopyTo(obj, 0);
        BinaryPrimitives.WriteInt32LittleEndian(obj.AsSpan(0xc), 2);
        foreach (var (i, tilt) in new[] { (0, 0f), (1, 30f) })
        {
            var record = 0x10 + (i * LayoutRecords.RecordSize);
            BinaryPrimitives.WriteSingleLittleEndian(obj.AsSpan(record + 0x50), tilt);
            BinaryPrimitives.WriteInt32LittleEndian(obj.AsSpan(record + 0x68), 0x02ea0004);
        }

        var placed = CollisionRun.Placements(150, 4, path => path == DoorPlaces.ScenePath(150, 4) ? scene
            : path == InteractablesBuilder.ObjectPath(150, 4) ? obj : null, out var skipped);

        Assert.Equal(1, skipped);
        Assert.Equal([(4, 746), (4, 222)], placed.Select(p => (p.Folder, p.Model)));
        Assert.Equal((new Vector3(5, 6, 7), new Vector3(2)), (placed[1].At, placed[1].Scale));
    }

    [Fact]
    public void SpotsAreReadFromTheArguments()
    {
        Assert.Equal([new ColSpot("f_0150_004", new(-1, 2, 3))],
            CollisionRun.Spots(["--spot", "f_0150_004", "-1", "2", "3"])!);
        Assert.Null(CollisionRun.Spots(["--spot", "f_0150_004", "-1", "2"]));
        Assert.Null(CollisionRun.Spots(["--spot", "f_0150_004", "x", "2", "3"]));
    }
}
