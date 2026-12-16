using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>A field's action spots and the one table that says where each lands (#2054,
/// docs/findings/field-action-spots-join-areas-static.md). Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class ActionTableTests
{
    // An .acttbl: ACTTBL, the count at +0x8, then 0xa0-byte rows with the kind at +0x0, the flag at +0x4, the field at
    // +0x8 and +0xc, the spot's name at +0x20 and the landing's at +0x40.
    private static byte[] Table(params ActionRow[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * ActionTable.RowSize)];
        "ACTTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * ActionTable.RowSize);
            bytes[at] = (byte)rows[i].Kind;
            BitConverter.GetBytes((ushort)(rows[i].Flag ?? 0xffff)).CopyTo(bytes, at + 0x4);
            BitConverter.GetBytes(rows[i].A).CopyTo(bytes, at + 0x8);
            BitConverter.GetBytes(rows[i].B).CopyTo(bytes, at + 0xc);
            Encoding.ASCII.GetBytes(rows[i].Name).CopyTo(bytes, at + 0x20);
            Encoding.ASCII.GetBytes(rows[i].Target).CopyTo(bytes, at + 0x40);
        }
        return bytes;
    }

    private static byte[] Spots(params (string Name, Vector3 At)[] spots) =>
        FieldGeometryTests.Layout("ACT", [.. spots.Select(s => (s.Name, s.At, 0f, new Vector3(100)))]);

    [Fact]
    public void ARowGivesItsKindFlagFieldAndNames()
    {
        var jump = new ActionRow(3, null, 151, 5, "in_1", "out_1");
        var drop = new ActionRow(2, 0x2b54, 153, 13, "down_001", "down_T_001");

        Assert.Equal([jump, drop], ActionTable.Parse(Table(jump, default(ActionRow) with { Name = "", Target = "" }, drop)));
    }

    [Fact]
    public void AnotherMagicOrACountPastTheEndIsNoTable()
    {
        var bytes = Table(new ActionRow(3, null, 1, 1, "a", "b"));
        bytes[8] = 2;

        Assert.Null(ActionTable.Parse(bytes));
        Assert.Null(ActionTable.Parse("DORTBL\0\0\0\0\0\0\0\0\0\0"u8));
    }

    [Fact]
    public void AFieldTakesOnlyItsOwnRowsSinceEveryFieldUsesTheSameNames()
    {
        var files = new Dictionary<string, byte[]>
        {
            [ActionTable.Path] = Table(
                new ActionRow(1, null, 1, 2, "in_1", "out_2"), new ActionRow(3, 0x2b54, 1, 1, "in_1", "out_1")),
            [ActionTable.SpotsPath(1, 1)] = Spots(("in_1", new(10, 1, 20)), ("out_2", new(5, 5, 5)), ("out_1", new(700, 2, 20)), ("in_9", default)),
        };

        var field = FieldGeometryBuilder.Build(1, 1, path => files.GetValueOrDefault(path), null);

        var crossing = Assert.Single(field.Crossings!);
        Assert.Equal((0, "in_1", 3, 0x2b54), (crossing.Id, crossing.Name, crossing.Kind, crossing.Flag));
        Assert.Equal((new Vector3(10, 1, 20), new Vector3(700, 2, 20), new Vector3(100)), (crossing.At, crossing.Land, crossing.Size));
        using var json = JsonDocument.Parse(WorldModel.WriteField(field));
        var row = Assert.Single(json.RootElement.GetProperty("fields")[0].GetProperty("crossings").EnumerateArray());
        Assert.Equal("0x2b54", row.GetProperty("flag").GetString());
        Assert.Equal(700, row.GetProperty("land")[0].GetSingle());
    }

    [Fact]
    public void AFieldWithNoSpotsHasNoListSoItsFileIsUnchanged() =>
        Assert.DoesNotContain("crossings",
            WorldModel.WriteField(FieldGeometryBuilder.Build(1, 1, _ => null, null)), StringComparison.Ordinal);
}
