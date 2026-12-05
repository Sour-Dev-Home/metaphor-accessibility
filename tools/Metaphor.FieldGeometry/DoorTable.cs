using System.Buffers.Binary;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>A used <c>.doortbl</c> row: the door's id, its name (<c>door_0001</c>) and the MD5 of the label that names
/// where it leads, in 32 upper-case hex digits, or null for none
/// (docs/findings/field-people-and-door-labels-static.md).</summary>
public readonly record struct DoorRow(int Id, string Name, string? Label);

/// <summary>A field's door link table, <c>layout/door/f_&lt;a&gt;_&lt;b&gt;.doortbl</c>: <c>DORTBL</c>, the row count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>; a row whose id is -1 is unused. On game build
/// 548ddc95… (Steam build 18330018).</summary>
public static class DoorTable
{
    /// <summary>A row's size.</summary>
    public const int RowSize = 0x70;

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int NameAt = 0x4;
    private const int NameSize = 0x20;
    private const int LabelAt = 0x26;
    private const int LabelSize = 16;
    // The MD5 of the empty string, which a row with no label holds.
    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    private static ReadOnlySpan<byte> Magic => "DORTBL"u8;

    /// <summary>The used rows in <paramref name="bytes"/>, in file order, or null when the bytes aren't a door table.
    /// </summary>
    public static IReadOnlyList<DoorRow>? Parse(ReadOnlySpan<byte> bytes)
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
        var rows = new List<DoorRow>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var id = BinaryPrimitives.ReadInt32LittleEndian(row);
            if (id < 0)
            {
                continue;
            }
            var name = row.Slice(NameAt, NameSize);
            var end = name.IndexOf((byte)0);
            var hash = row.Slice(LabelAt, LabelSize);
            var label = Convert.ToHexString(hash);
            rows.Add(new(id, Encoding.ASCII.GetString(end < 0 ? name : name[..end]),
                label == NoLabel || !hash.ContainsAnyExcept((byte)0) ? null : label));
        }
        return rows;
    }
}
