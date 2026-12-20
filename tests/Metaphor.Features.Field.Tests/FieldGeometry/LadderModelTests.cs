using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>A ladder model's ends: its <c>ladder_bottom</c> and <c>ladder_top</c> nodes' positions, each node its name's
/// length, the name, a 4-byte hash and then the position (docs/findings/dungeon-markers-short-of-triggers-static.md).
/// Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class LadderModelTests
{
    // A model holding the named nodes in order, with filler before, between and after.
    internal static byte[] Model(params (string Name, Vector3 At)[] nodes)
    {
        var bytes = new List<byte>(new byte[16]);
        foreach (var (name, at) in nodes)
        {
            var node = new byte[2 + name.Length + 4 + 40];
            BinaryPrimitives.WriteUInt16LittleEndian(node, (ushort)name.Length);
            Encoding.ASCII.GetBytes(name).CopyTo(node, 2);
            var position = 2 + name.Length + 4;
            BinaryPrimitives.WriteSingleLittleEndian(node.AsSpan(position), at.X);
            BinaryPrimitives.WriteSingleLittleEndian(node.AsSpan(position + 4), at.Y);
            BinaryPrimitives.WriteSingleLittleEndian(node.AsSpan(position + 8), at.Z);
            bytes.AddRange(node);
            bytes.AddRange(new byte[8]);
        }
        return [.. bytes];
    }

    // Map 187's long ladder: ladder_top 1,920 above ladder_bottom, 42 across and 7 back.
    [Fact]
    public void AModelWithBothNodesGivesTheirPositions() =>
        Assert.Equal((Vector3.Zero, new Vector3(42, 1920, -7)),
            LadderModel.Ends(Model(("ladder_top", new(42, 1920, -7)), ("ladder_bottom", Vector3.Zero))));

    // The asset name holds "ladder_top" too, but no length of its own stands before it there.
    [Fact]
    public void ANameWithoutItsLengthBeforeItIsNotTheNode()
    {
        var decoy = Encoding.ASCII.GetBytes("xxHugeWaterTankRoom_ladder_top_gimmick");
        var model = decoy.Concat(Model(("ladder_bottom", Vector3.Zero), ("ladder_top", new(0, 800, 0)))).ToArray();

        Assert.Equal((Vector3.Zero, new Vector3(0, 800, 0)), LadderModel.Ends(model));
    }

    [Fact]
    public void AModelLackingANodeIsNoLadder()
    {
        Assert.Null(LadderModel.Ends(Model(("ladder_top", new(0, 800, 0)))));
        Assert.Null(LadderModel.Ends(Model(("door_open", Vector3.Zero))));
    }

    [Fact]
    public void AnEntrysModelIsItsKindAndModelNumbers() =>
        Assert.Equal("COMMON/model/field/object/o_0006_327_00.GMD", LadderModel.Path(6, 327));
}
