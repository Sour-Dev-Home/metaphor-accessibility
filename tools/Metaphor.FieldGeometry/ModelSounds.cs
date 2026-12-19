using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>One sound a field object's model carries (#2196): its name in the file, the cue id it plays from the
/// field sound bank, the near and far distances (-1 for none given), the two small numbers at <c>+0x74</c> and
/// <c>+0x9e</c>, and where on the model it sounds, as an offset from the model's origin.</summary>
public readonly record struct ModelSound(string Name, int Cue, float Near, float Far, int Mode, int Slot, Vector3 Offset);

/// <summary>The sound files of a field object's model, <c>model/field/object/asu/o_&lt;kind&gt;_&lt;model&gt;_00.asuobj</c>
/// (sounds an animation plays) and <c>.../asx/...asxobj</c> (the ambient ones): a header of the version (2), the row
/// count and 0x100, a 0x100-byte archive path (empty in every file read), then <see cref="RowSize"/>-byte rows. A row
/// has its type at <c>+0x0</c>, the node's name at <c>+0x4</c> and the sound's name at <c>+0x24</c>, an offset (three
/// floats) at <c>+0x50</c>, a 3 and a 1 or 2 at <c>+0x70</c> and <c>+0x74</c>, the cue id at <c>+0x90</c>, the near and far
/// distances at <c>+0x94</c> and <c>+0x98</c>, and a small number at <c>+0x9e</c>. On game build 548ddc95… (Steam build
/// 18330018). The file lengths fit the counts exactly in all 264 files; what each small number means, and the units of
/// the distances, are [NEEDS VERIFICATION] (docs/findings/field-ambient-sounds-static.md).</summary>
public static class ModelSounds
{
    /// <summary>A row's size.</summary>
    public const int RowSize = 0xb0;

    private const int First = 0x100;
    private const int CountAt = 4;
    private const int NameAt = 0x24;
    private const int NameSize = 0x20;
    private const int OffsetAt = 0x50;
    private const int ModeAt = 0x74;
    private const int CueAt = 0x90;
    private const int NearAt = 0x94;
    private const int FarAt = 0x98;
    private const int SlotAt = 0x9e;
    private const string Layout = "COMMON/model/field/object/";

    /// <summary>The ambient sound file of model <paramref name="model"/> of group <paramref name="kind"/>.</summary>
    public static string AmbientPath(int kind, int model) => $"{Layout}asx/o_{kind:D4}_{model:D3}_00.asxobj";

    /// <summary>The animation sound file of the same model.</summary>
    public static string AnimationPath(int kind, int model) => $"{Layout}asu/o_{kind:D4}_{model:D3}_00.asuobj";

    /// <summary>The rows of <paramref name="bytes"/>, or null when the header isn't version 2 with the 0x100 path
    /// field or the count doesn't fit the length.</summary>
    public static IReadOnlyList<ModelSound>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 2 ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]) != First)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var rows = new ModelSound[count];
        for (var i = 0; i < rows.Length; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var name = row.Slice(NameAt, NameSize);
            var end = name.IndexOf((byte)0);
            rows[i] = new(Encoding.ASCII.GetString(end < 0 ? name : name[..end]),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(row[CueAt..]),
                BinaryPrimitives.ReadSingleLittleEndian(row[NearAt..]), BinaryPrimitives.ReadSingleLittleEndian(row[FarAt..]),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(row[ModeAt..]), BinaryPrimitives.ReadUInt16LittleEndian(row[SlotAt..]),
                new(BinaryPrimitives.ReadSingleLittleEndian(row[OffsetAt..]),
                    BinaryPrimitives.ReadSingleLittleEndian(row[(OffsetAt + 4)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(row[(OffsetAt + 8)..])));
        }
        return rows;
    }
}
