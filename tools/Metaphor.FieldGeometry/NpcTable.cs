using System.Buffers.Binary;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>A person's script link from the field's <c>.npctbl</c>: the talk script (the <c>.cnut</c>), the message file
/// (the <c>.msg</c>) and the function a talk runs, each null where the row holds <c>-</c> or nothing.</summary>
public readonly record struct NpcScript(string? Script, string? Messages, string? Function);

/// <summary>A field's <c>COMMON/field/source/layout/npc/f_&lt;a&gt;_&lt;b&gt;.npctbl</c>: <c>NPCTBL</c>, the count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>, each with the <c>.npc</c> record's name at
/// <c>+0xac</c>, the talk script at <c>+0xcc</c>, the message file at <c>+0xec</c> and the function at <c>+0x10c</c> (32
/// bytes each). All 150 files in the archive are exactly that long, on game build 548ddc95… (Steam build 18330018;
/// docs/findings/world-model-objects-static.md). <c>fldNpcLayout::vf5</c> (<c>0x5a37f0</c>) formats <c>+0xcc</c> as
/// <c>%s.cnut</c> and <c>+0xec</c> as <c>%s.msg</c> (docs/findings/people-placements-static.md, #2339).</summary>
public static class NpcTable
{
    /// <summary>A row's size.</summary>
    public const int RowSize = 0x194;

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int NameAt = 0xac;
    private const int ScriptAt = 0xcc;
    private const int MessagesAt = 0xec;
    private const int FunctionAt = 0x10c;
    private const int TextSize = 0x20;

    /// <summary>The field's table.</summary>
    public static string Path(int a, int b) =>
        $"COMMON/field/source/layout/npc/{Metaphor.Features.Field.MapIconPoints.FieldName(a, b)}.npctbl";

    /// <summary>Each row's script link by the <c>.npc</c> record name it names (the first row of a name wins), or null
    /// when <paramref name="bytes"/> doesn't start with <c>NPCTBL</c> or the count runs past the end.</summary>
    public static IReadOnlyDictionary<string, NpcScript>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..8].SequenceEqual("NPCTBL\0\0"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var rows = new Dictionary<string, NpcScript>(StringComparer.Ordinal);
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            rows.TryAdd(Text(row, NameAt) ?? "", new(Text(row, ScriptAt), Text(row, MessagesAt), Text(row, FunctionAt)));
        }
        rows.Remove("");
        return rows;
    }

    private static string? Text(ReadOnlySpan<byte> row, int at)
    {
        var field = row.Slice(at, TextSize);
        var end = field.IndexOf((byte)0);
        var text = Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
        return text is "" or "-" ? null : text;
    }
}
