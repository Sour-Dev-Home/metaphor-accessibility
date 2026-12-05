using System.Buffers.Binary;

namespace Metaphor.FieldGeometry;

/// <summary>One row of the gather table: its index (the taken bit the game sets), the field and gather point it
/// belongs to, whether byte <c>+0x1</c> is 1 (in chapter 1 an access point, a named thing such as a Gold Beetle or a
/// bookshelf; elsewhere [NEEDS VERIFICATION]), the item it gives, the count field ([NEEDS VERIFICATION]), two flags,
/// and its prompt label's MD5.</summary>
public readonly record struct GatherRow(int Bit, int A, int B, int Point, bool Access, int? Item, int Count,
    int? FlagA, int? FlagB, string? Label);

/// <summary>The gather table <c>COMMON/field/source/layout/gather/f_0000_000.gpstbl</c>: <c>GPSTBL</c>, the count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>. A row's index is the taken bit a pickup's unit
/// logs, on game build 548ddc95… (Steam build 18330018; docs/findings/field-items-chapter1-static.md).</summary>
public static class GatherTable
{
    /// <summary>The table's path in the archive.</summary>
    public const string Path = "COMMON/field/source/layout/gather/f_0000_000.gpstbl";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x2c;

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int AccessAt = 0x1;
    private const int FieldAt = 0x4;
    private const int PointAt = 0x8;
    private const int ItemAt = 0xa;
    private const int AmountAt = 0x10;
    private const int FlagAAt = 0x16;
    private const int FlagBAt = 0x18;
    private const int LabelAt = 0x1c;
    private const int LabelSize = 16;
    private const ushort None = 0xffff;
    // The MD5 of the empty string, which a row with no label holds.
    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    private static ReadOnlySpan<byte> Magic => "GPSTBL"u8;

    /// <summary>The used rows in <paramref name="bytes"/> (those naming a field other than <c>f_0000_000</c>), or null
    /// when the bytes aren't a gather table.</summary>
    public static IReadOnlyList<GatherRow>? Parse(ReadOnlySpan<byte> bytes)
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
        var rows = new List<GatherRow>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var a = U16(row, FieldAt);
            var b = U16(row, FieldAt + 2);
            if (a == 0 && b == 0)
            {
                continue;
            }
            var label = row.Slice(LabelAt, LabelSize);
            var hash = Convert.ToHexString(label);
            rows.Add(new(i, a, b, U16(row, PointAt), row[AccessAt] == 1, Optional(U16(row, ItemAt)),
                U16(row, AmountAt), Optional(U16(row, FlagAAt)), Optional(U16(row, FlagBAt)),
                hash == NoLabel || !label.ContainsAnyExcept((byte)0) ? null : hash));
        }
        return rows;
    }

    private static int U16(ReadOnlySpan<byte> row, int at) => BinaryPrimitives.ReadUInt16LittleEndian(row[at..]);

    private static int? Optional(int value) => value == None ? null : value;
}
