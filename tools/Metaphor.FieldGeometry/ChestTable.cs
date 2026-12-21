using System.Buffers.Binary;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One used row of the chest table: its index, the field and the chest record (<c>tbox/*.tbx</c> id) it
/// belongs to, and the item it holds (null for <c>0xffff</c>).</summary>
public readonly record struct ChestRow(int Row, int A, int B, int Chest, int? Item)
{
    /// <summary>The field the row's chest stands in, as <c>f_aaaa_bbb</c>.</summary>
    public string Field => MapIconPoints.FieldName(A, B);
}

/// <summary>The chest table <c>COMMON/field/source/layout/tbox/f_0000_000.tbxtbl</c>: <c>TBXTBL</c>, the count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>: <c>u16</c>s at <c>+0x8</c> field major,
/// <c>+0xa</c> minor, <c>+0xc</c> the chest record's id, <c>+0xe</c> the item. The layout is read from the data only,
/// the gather table's with the field 4 bytes on: 165 of the 176 used rows name a chest the world model places by that
/// id on that field; that <c>+0xe</c> is what the chest gives is [NEEDS VERIFICATION]. On game build 548ddc95… (Steam
/// build 18330018; docs/findings/side-quests-static.md).</summary>
public static class ChestTable
{
    /// <summary>The table's path in the archive.</summary>
    public const string Path = "COMMON/field/source/layout/tbox/f_0000_000.tbxtbl";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x2c;

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int FieldAt = 0x8;
    private const int ChestAt = 0xc;
    private const int ItemAt = 0xe;
    private const ushort None = 0xffff;

    private static ReadOnlySpan<byte> Magic => "TBXTBL"u8;

    /// <summary>The used rows in <paramref name="bytes"/> (those naming a field other than <c>f_0000_000</c>), or null
    /// when the bytes aren't a chest table or the count runs past them.</summary>
    public static IReadOnlyList<ChestRow>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..Magic.Length].SequenceEqual(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var rows = new List<ChestRow>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var a = U16(row, FieldAt);
            var b = U16(row, FieldAt + 2);
            if (a == 0 && b == 0)
            {
                continue;
            }
            var item = U16(row, ItemAt);
            rows.Add(new(i, a, b, U16(row, ChestAt), item == None ? null : item));
        }
        return rows;
    }

    private static int U16(ReadOnlySpan<byte> row, int at) => BinaryPrimitives.ReadUInt16LittleEndian(row[at..]);
}
