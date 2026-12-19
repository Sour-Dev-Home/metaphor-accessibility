using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The <c>--footprints</c> stage (#2189): made-up <c>.DCL</c> bytes in the shape
/// docs/findings/prop-footprints-from-dcl-boxes-static.md gives, placed by made-up layout records; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class PropFootprintsRunTests
{
    // A version-210 file of the shapes given: (kind, half sizes, quaternion, centre).
    private static byte[] Dcl(params (int Kind, Vector3 Half, Quaternion Turn, Vector3 Centre)[] shapes)
    {
        var bytes = new byte[0xc + (shapes.Length * 0xcc)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, 210);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), shapes.Length);
        for (var i = 0; i < shapes.Length; i++)
        {
            var at = 0xc + (i * 0xcc);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), i);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 4), shapes[i].Kind);
            // Half sizes at +0x10, four zero bytes, the quaternion at +0x20, the centre at +0x30.
            float[] floats = [shapes[i].Half.X, shapes[i].Half.Y, shapes[i].Half.Z, 0, shapes[i].Turn.X,
                shapes[i].Turn.Y, shapes[i].Turn.Z, shapes[i].Turn.W, shapes[i].Centre.X, shapes[i].Centre.Y,
                shapes[i].Centre.Z];
            for (var f = 0; f < floats.Length; f++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 0x10 + (f * 4)), floats[f]);
            }
        }
        return bytes;
    }

    private static LayoutRecord Record(Vector3 position, float yaw, Vector3? scale = null, float tilt = 0) =>
        new(3, "obj_003", position, new(tilt, yaw, 0), scale ?? Vector3.One, default);

    [Fact]
    public void AModelsDclFileIsNamedByItsRawType() =>
        Assert.Equal("COMMON/model/field/collision/o_0004_746_00.DCL", PropFootprintsRun.DclPath(0x02ea0004));

    [Fact]
    public void BoxShapesAreReadAndOtherKindsLeftOut()
    {
        var boxes = PropFootprintsRun.ParseDcl(Dcl(
            (1, new(60, 73, 62), Quaternion.Identity, new(0, 73, 0)),
            (0, new(82, 0, 0), Quaternion.Identity, default)));

        Assert.Equal([new DclBox(new(60, 73, 62), Quaternion.Identity, new(0, 73, 0))], boxes);
        Assert.Null(PropFootprintsRun.ParseDcl(new byte[8]));
    }

    [Fact]
    public void ABoxIsPlacedByTheRecordsPositionTurnAndScale()
    {
        var box = new DclBox(new(5, 9, 3), Quaternion.Identity, new(10, 0, 0));

        var placed = Assert.Single(PropFootprintsRun.Place(Record(new(1000, 50, 2000), 90, new(2, 1, 2)), [box]));

        // Local +x turned a quarter goes to −z (Matrix4x4.CreateRotationY), so the offset (20, 0) lands at (0, −20).
        Assert.Equal(1000, placed.Centre.X, 3);
        Assert.Equal(1980, placed.Centre.Y, 3);
        Assert.Equal(new Vector2(10, 6), placed.Half);
        Assert.Equal(90, placed.Yaw, 3);
        Assert.Equal(50, placed.Base);
    }

    [Fact]
    public void ABoxsOwnTurnAddsToTheRecords()
    {
        var box = new DclBox(new(5, 9, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 3), default);

        Assert.Equal(90, Assert.Single(PropFootprintsRun.Place(Record(default, 30), [box])).Yaw, 3);
    }

    [Fact]
    public void ABoxOverheadHasNoFootprint() =>
        Assert.Empty(PropFootprintsRun.Place(Record(default, 0),
            [new DclBox(new(5, 9, 3), Quaternion.Identity, new(0, 300, 0))]));

    [Fact]
    public void ATiltedRecordHasNoFootprint() =>
        Assert.Empty(PropFootprintsRun.Place(Record(default, 0, tilt: 90),
            [new DclBox(new(5, 9, 3), Quaternion.Identity, default)]));

    [Fact]
    public void TheFileReadsBackWithOnlyTheSolidProps()
    {
        var solid = new PropFootprint(0, "obj_000", 0x02ea0004, 526.8f, [new(new(-11268.9f, 2641.4f), new(60.6f, 62.4f), 4, 526.8f)]);
        var none = new PropFootprint(1, "obj_001", 0x00010021, 10, []);

        var text = PropFootprintsRun.Write("f_0151_007", [solid, none]);
        var (field, boxes) = PropFootprints.Parse(new MemoryStream(Encoding.UTF8.GetBytes(text)));

        Assert.Contains("\"solid\": false", text, StringComparison.Ordinal);
        Assert.Equal("f_0151_007", field);
        var read = Assert.Single(boxes);
        Assert.Equal(-11268.9f, read.Centre.X, 1);
        Assert.Equal(62.4f, read.Half.Y, 1);
        Assert.Equal(526.8f, read.Base, 1);
    }
}
