using System.Buffers.Binary;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>The game's one gimmick table, <c>layout/gimmick/f_0000_000.gmctbl</c>: <c>GMCTBL</c>, the row count at
/// <c>+0x8</c>, then <c>0xec</c>-byte rows from <c>+0x10</c>, each with its field's two numbers (<c>u16</c>s at
/// <c>+0xc</c> and <c>+0xe</c>), a message label's hash at <c>+0x1c</c> (16 bytes; the hash of the empty label is no
/// label) and a <c>.gmk</c> record's name at <c>+0x2c</c> (32 bytes). On game build 548ddc95… (Steam build 18330018)
/// every label it holds that a message file has is an <c>AccessPointName.msg</c> one
/// (docs/findings/world-model-objects-classified-static.md).</summary>
public static class GimmickTable
{
    /// <summary>The table's archive path.</summary>
    public const string Path = "COMMON/field/source/layout/gimmick/f_0000_000.gmctbl";

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int RowSize = 0xec;
    private const int FieldAt = 0xc;
    private const int LabelAt = 0x1c;
    private const int LabelSize = 16;
    private const int NameAt = 0x2c;
    private const int NameSize = 0x20;

    // MD5 of the empty string: a row with no label.
    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    private static ReadOnlySpan<byte> Magic => "GMCTBL"u8;

    /// <summary>Each row's label hash (upper-case hex as <c>MessageLibrary.LabelHash</c> writes it; null for none), by
    /// field <c>f_&lt;a&gt;_&lt;b&gt;</c> and record name, the first row of a pair winning; or null when
    /// <paramref name="bytes"/> don't start with the magic or the count runs past the end.</summary>
    public static IReadOnlyDictionary<(int A, int B, string Name), string?>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var rows = new Dictionary<(int, int, string), string?>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var name = row.Slice(NameAt, NameSize);
            var end = name.IndexOf((byte)0);
            var label = Convert.ToHexString(row.Slice(LabelAt, LabelSize));
            rows.TryAdd((BinaryPrimitives.ReadUInt16LittleEndian(row[FieldAt..]),
                    BinaryPrimitives.ReadUInt16LittleEndian(row[(FieldAt + 2)..]),
                    Encoding.ASCII.GetString(end < 0 ? name : name[..end])),
                label == NoLabel ? null : label);
        }
        return rows;
    }
}
