using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Metaphor.Core.Tests;

/// <summary>A column of a made-up <c>@UTF</c> table: its name, CRI type code (0 byte, 2 ushort, 4 uint, 5 int, 8 float,
/// 10 string, 11 data), and either a value per row or one default for all.</summary>
internal sealed record UtfColumn(string Name, byte Type, bool PerRow, object? Default = null);

/// <summary>Builds made-up <c>@UTF</c> tables in the layout CriFsV2Lib and vgmstream read
/// (docs/raw-sources/cri-cpk-table-layout-2026-11-21.md, docs/raw-sources/cri-acb-cue-tables-2026-12-05.md):
/// big-endian, offsets from +8, a string pool, then a data pool for type 11 values. No game data.</summary>
internal static class UtfTableBuilder
{
    /// <summary>A table with these columns and rows; each row holds a value per per-row column, in order.</summary>
    public static byte[] Table(IReadOnlyList<UtfColumn> columns, IReadOnlyList<object[]> rows)
    {
        var strings = new MemoryStream();
        var stringAt = new Dictionary<string, int>();
        var data = new MemoryStream();
        int Str(string s)
        {
            if (!stringAt.TryGetValue(s, out var at))
            {
                at = (int)strings.Length;
                stringAt[s] = at;
                strings.Write(Encoding.UTF8.GetBytes(s));
                strings.WriteByte(0);
            }
            return at;
        }
        Str("<NULL>");
        byte[] Value(byte type, object value)
        {
            var bytes = new byte[type switch { 0 => 1, 2 => 2, 11 => 8, _ => 4 }];
            var span = bytes.AsSpan();
            var invariant = CultureInfo.InvariantCulture;
            switch (type)
            {
                case 0: bytes[0] = Convert.ToByte(value, invariant); break;
                case 2: BinaryPrimitives.WriteUInt16BigEndian(span, Convert.ToUInt16(value, invariant)); break;
                case 4: BinaryPrimitives.WriteUInt32BigEndian(span, Convert.ToUInt32(value, invariant)); break;
                case 5: BinaryPrimitives.WriteInt32BigEndian(span, Convert.ToInt32(value, invariant)); break;
                case 8: BinaryPrimitives.WriteSingleBigEndian(span, Convert.ToSingle(value, invariant)); break;
                case 10: BinaryPrimitives.WriteInt32BigEndian(span, Str((string)value)); break;
                case 11:
                    var blob = (byte[])value;
                    BinaryPrimitives.WriteUInt32BigEndian(span, (uint)data.Length);
                    BinaryPrimitives.WriteUInt32BigEndian(span[4..], (uint)blob.Length);
                    data.Write(blob);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
            return bytes;
        }
        var columnBytes = new MemoryStream();
        foreach (var column in columns)
        {
            columnBytes.WriteByte((byte)(0x10 | column.Type | (column.PerRow ? 0x40 : 0) | (column.Default is null ? 0 : 0x20)));
            columnBytes.Write(BigEndianInt(Str(column.Name)));
            if (column.Default is { } value)
            {
                columnBytes.Write(Value(column.Type, value));
            }
        }
        var perRow = columns.Where(c => c.PerRow).ToList();
        var rowBytes = new MemoryStream();
        var rowSize = 0;
        foreach (var row in rows)
        {
            var start = rowBytes.Length;
            for (var i = 0; i < perRow.Count; i++)
            {
                rowBytes.Write(Value(perRow[i].Type, row[i]));
            }
            rowSize = (int)(rowBytes.Length - start);
        }
        var rowsOffset = 0x20 + (int)columnBytes.Length;
        var stringsOffset = rowsOffset + (int)rowBytes.Length;
        var dataOffset = stringsOffset + (int)strings.Length;
        var size = dataOffset + (int)data.Length;
        var table = new byte[size];
        "@UTF"u8.CopyTo(table);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(4), size - 8);
        table[9] = 1;
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x0a), (ushort)(rowsOffset - 8));
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x0c), stringsOffset - 8);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x10), dataOffset - 8);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x18), (ushort)columns.Count);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x1a), (ushort)rowSize);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x1c), rows.Count);
        columnBytes.ToArray().CopyTo(table, 0x20);
        rowBytes.ToArray().CopyTo(table, rowsOffset);
        strings.ToArray().CopyTo(table, stringsOffset);
        data.ToArray().CopyTo(table, dataOffset);
        return table;
    }

    /// <summary>A one-row table of named data columns, as an ACB's header holds its sub-tables.</summary>
    public static byte[] Header(params (string Name, byte[] Data)[] tables) =>
        Table([.. tables.Select(t => new UtfColumn(t.Name, 11, true))], [[.. tables.Select(t => (object)t.Data)]]);

    private static byte[] BigEndianInt(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }
}
