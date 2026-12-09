using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>One record of a field layout file: its id, name, position, rotation in degrees and scale, plus the three
/// floats at <c>+0x68</c>, which a <c>.hit</c> volume's size is (docs/findings/field-geometry-chapter1-static.md).</summary>
public readonly record struct LayoutRecord(int Id, string Name, Vector3 Position, Vector3 Rotation, Vector3 Scale,
    Vector3 Extra)
{
    /// <summary>The int at <c>+0x68</c>, the same four bytes as <see cref="Extra"/>'s X: in <c>.obj</c>, <c>.gmk</c>
    /// and <c>.tbx</c> records a raw type such as <c>0x018726ad</c>, whose meaning is [NEEDS VERIFICATION]
    /// (docs/findings/world-model-objects-static.md).</summary>
    public int Raw => BitConverter.SingleToInt32Bits(Extra.X);
}

/// <summary>The layout files under <c>COMMON/field/source/layout/</c> that share one shape: a four-byte magic
/// (<c>COL</c>, <c>OBJ</c>, <c>NPC</c>, <c>POS</c>, <c>GMK</c>, <c>GPS</c>, <c>TBX</c>, <c>ENM</c>), a version, a date, the count at <c>+0xc</c>, then
/// <see cref="RecordSize"/>-byte records from <c>+0x10</c>, as <c>FieldExits.ParseHits</c> reads <c>.hit</c> files. On game
/// build 548ddc95… (Steam build 18330018).</summary>
public static class LayoutRecords
{
    /// <summary>A record's size.</summary>
    public const int RecordSize = 0xa0;

    private const int First = 0x10;
    private const int CountAt = 0xc;
    private const int NameAt = 0x4;
    private const int NameSize = 0x40;
    private const int PositionAt = 0x44;
    private const int RotationAt = 0x50;
    private const int ScaleAt = 0x5c;
    private const int ExtraAt = 0x68;

    /// <summary>The records in <paramref name="bytes"/>, or null when they don't start with
    /// <paramref name="magic"/> (three letters and a zero) or the count runs past the end.</summary>
    public static IReadOnlyList<LayoutRecord>? Parse(ReadOnlySpan<byte> bytes, string magic)
    {
        ArgumentNullException.ThrowIfNull(magic);
        var tag = Encoding.ASCII.GetBytes(magic + "\0");
        if (bytes.Length < First || !bytes[..tag.Length].SequenceEqual(tag))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RecordSize)
        {
            return null;
        }
        var records = new LayoutRecord[count];
        for (var i = 0; i < records.Length; i++)
        {
            var record = bytes.Slice(First + (i * RecordSize), RecordSize);
            var name = record.Slice(NameAt, NameSize);
            var end = name.IndexOf((byte)0);
            records[i] = new(BinaryPrimitives.ReadInt32LittleEndian(record),
                Encoding.ASCII.GetString(end < 0 ? name : name[..end]), Vector(record, PositionAt),
                Vector(record, RotationAt), Vector(record, ScaleAt), Vector(record, ExtraAt));
        }
        return records;
    }

    private static Vector3 Vector(ReadOnlySpan<byte> bytes, int at) => new(
        BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[(at + 4)..]),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[(at + 8)..]));
}
