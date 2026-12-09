using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Metaphor.FieldWalk;

/// <summary>A small CPK archive written in memory, for tests and virtual walks that open the archive through the
/// composed modules. Format as Metaphor.Core.Tests' CpkArchiveTests writes it: an @UTF table of contents at 0x100 and
/// the content from 0x400. Not a copy of any game file.</summary>
public static class TestCpk
{
    private sealed record Column(string Name, byte Type, bool PerRow, object? Default = null);

    /// <summary>An archive holding <paramref name="files"/>, each stored uncompressed.</summary>
    public static MemoryStream Archive(params (string Dir, string Name, byte[] Data)[] files)
    {
        const int TocOffset = 0x100;
        const int ContentOffset = 0x400;
        var starts = new int[files.Length];
        var end = ContentOffset;
        for (var i = 0; i < files.Length; i++)
        {
            starts[i] = end;
            end += files[i].Data.Length;
        }
        var header = Table(
            [new("TocOffset", 6, true), new("ContentOffset", 6, true), new("Files", 4, true)],
            [[TocOffset, ContentOffset, files.Length]]);
        var toc = Table(
            [new("DirName", 10, true), new("FileName", 10, true), new("FileSize", 4, true),
             new("ExtractSize", 4, true), new("FileOffset", 6, true), new("UserString", 10, false, "<NULL>")],
            files.Select((f, i) => new object[] { f.Dir, f.Name, f.Data.Length, f.Data.Length, (ulong)(starts[i] - TocOffset) })
                .ToList());
        var bytes = new byte[end];
        Container("CPK ", header).CopyTo(bytes, 0);
        Container("TOC ", toc).CopyTo(bytes, TocOffset);
        for (var i = 0; i < files.Length; i++)
        {
            files[i].Data.CopyTo(bytes, starts[i]);
        }
        return new MemoryStream(bytes);
    }

    private static byte[] Container(string magic, byte[] table)
    {
        var bytes = new byte[16 + table.Length];
        Encoding.ASCII.GetBytes(magic).CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), table.Length);
        table.CopyTo(bytes, 16);
        return bytes;
    }

    private static byte[] BigEndian(int length, Action<Span<byte>> write)
    {
        var bytes = new byte[length];
        write(bytes);
        return bytes;
    }

    private static byte[] Table(List<Column> columns, List<object[]> rows)
    {
        var strings = new MemoryStream();
        var stringAt = new Dictionary<string, int>();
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
        byte[] Value(byte type, object value) => type switch
        {
            4 => BigEndian(4, w => BinaryPrimitives.WriteUInt32BigEndian(w, Convert.ToUInt32(value, CultureInfo.InvariantCulture))),
            6 => BigEndian(8, w => BinaryPrimitives.WriteUInt64BigEndian(w, Convert.ToUInt64(value, CultureInfo.InvariantCulture))),
            10 => BigEndian(4, w => BinaryPrimitives.WriteInt32BigEndian(w, Str((string)value))),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
        var columnBytes = new MemoryStream();
        foreach (var column in columns)
        {
            columnBytes.WriteByte((byte)(0x10 | column.Type | (column.PerRow ? 0x40 : 0) | (column.Default is null ? 0 : 0x20)));
            columnBytes.Write(BigEndian(4, w => BinaryPrimitives.WriteInt32BigEndian(w, Str(column.Name))));
            if (column.Default is { } value)
            {
                columnBytes.Write(Value(column.Type, value));
            }
        }
        var rowBytes = new MemoryStream();
        var rowSize = 0;
        var perRow = columns.Where(c => c.PerRow).ToList();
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
        var size = stringsOffset + (int)strings.Length;
        var table = new byte[size];
        "@UTF"u8.CopyTo(table);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(4), size - 8);
        table[9] = 1;
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x0a), (ushort)(rowsOffset - 8));
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x0c), stringsOffset - 8);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x10), size - 8);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x18), (ushort)columns.Count);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0x1a), (ushort)rowSize);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(0x1c), rows.Count);
        columnBytes.ToArray().CopyTo(table, 0x20);
        rowBytes.ToArray().CopyTo(table, rowsOffset);
        strings.ToArray().CopyTo(table, stringsOffset);
        return table;
    }
}
