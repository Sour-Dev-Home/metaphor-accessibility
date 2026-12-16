using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A row of <see cref="ActionTable"/>: what using the action spot <paramref name="Name"/> of field
/// <c>f_&lt;a&gt;_&lt;b&gt;</c> does (<paramref name="Kind"/>: 1 jump up, 2 jump down, 3 dash jump; 6 is read too, and
/// not decoded), the story flag it waits for (null for none) and the record where it lands.</summary>
public readonly record struct ActionRow(int Kind, int? Flag, int A, int B, string Name, string Target);

/// <summary>An action spot of a field and where it lands: the <c>.act</c> record's index and name, its centre, size
/// (the record's times its scale, as a volume's) and turn, the landing, the row's kind and flag, and the walkable areas
/// at both ends. It is one way: the way back, when there is one, is a spot of its own.</summary>
public readonly record struct Crossing(int Id, string Name, Vector3 At, Vector3 Size, float Turn, Vector3 Land, int Kind,
    int? Flag, int? Area, int? LandArea);

/// <summary>The game's one action table, <c>layout/action/f_0000_000.acttbl</c>: <c>ACTTBL</c>, the row count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>, each with a kind (<c>u8</c> at <c>+0x0</c>), a
/// story flag (<c>u16</c> at <c>+0x4</c>, <c>0xffff</c> for none), its field's two numbers (<c>i32</c>s at <c>+0x8</c> and
/// <c>+0xc</c>), and the names of two records of the field's <c>.act</c>: the spot at <c>+0x20</c> and its landing at
/// <c>+0x40</c>. The game joins a row to a spot by those field numbers and the name, and the row to its landing by the
/// second name (docs/findings/field-action-spots-join-areas-static.md). On game build 548ddc95… (Steam build 18330018).
/// <para>That the spots join a floor's islands is an idea of Unseen Desire's, the Persona 5 Royal access mod
/// (github.com/AquaRose7/unseen-desire, GPL-3.0, commit a849efc9baa7fd12f665f66d782ebe139b64c199,
/// database/tools/action_hits.py lines 2-9); no code of it is here.</para></summary>
public static class ActionTable
{
    /// <summary>The table's archive path.</summary>
    public const string Path = Layout + "f_0000_000.acttbl";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0xa0;

    private const string Layout = "COMMON/field/source/layout/action/";
    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int FlagAt = 0x4;
    private const int FieldAt = 0x8;
    private const int NameAt = 0x20;
    private const int TargetAt = 0x40;
    private const int NameSize = 0x20;
    private const ushort NoFlag = 0xffff;

    private static ReadOnlySpan<byte> Magic => "ACTTBL"u8;

    /// <summary>The spots of field <c>f_&lt;a&gt;_&lt;b&gt;</c>, with magic <c>ACT</c> (<see cref="LayoutRecords"/>).
    /// </summary>
    public static string SpotsPath(int a, int b) => $"{Layout}{MapIconPoints.FieldName(a, b)}.act";

    /// <summary>The rows that name a spot and a landing, in file order, or null when <paramref name="bytes"/> aren't an
    /// action table.</summary>
    public static IReadOnlyList<ActionRow>? Parse(ReadOnlySpan<byte> bytes)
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
        var rows = new List<ActionRow>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var (name, target) = (Text(row, NameAt), Text(row, TargetAt));
            if (name.Length > 0 && target.Length > 0)
            {
                var flag = BinaryPrimitives.ReadUInt16LittleEndian(row[FlagAt..]);
                rows.Add(new(row[0], flag == NoFlag ? null : flag, BinaryPrimitives.ReadInt32LittleEndian(row[FieldAt..]),
                    BinaryPrimitives.ReadInt32LittleEndian(row[(FieldAt + 4)..]), name, target));
            }
        }
        return rows;
    }

    /// <summary>The crossings of field <c>f_&lt;a&gt;_&lt;b&gt;</c>: each of its <paramref name="spots"/> with a row in
    /// <paramref name="table"/> (the first, as the game takes) whose landing is another of them.
    /// <paramref name="areaAt"/> gives the walkable area at a point.</summary>
    public static IReadOnlyList<Crossing> Crossings(int a, int b, IReadOnlyList<LayoutRecord> spots,
        IReadOnlyList<ActionRow> table, Func<Vector3, int?> areaAt)
    {
        ArgumentNullException.ThrowIfNull(spots);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(areaAt);
        var crossings = new List<Crossing>();
        for (var i = 0; i < spots.Count; i++)
        {
            var spot = spots[i];
            foreach (var row in table.Where(r => (r.A, r.B, r.Name) == (a, b, spot.Name)).Take(1))
            {
                foreach (var land in spots.Where((s, n) => n != i && s.Name == row.Target).Take(1))
                {
                    crossings.Add(new(i, spot.Name, spot.Position, spot.Extra * spot.Scale, spot.Rotation.Y, land.Position,
                        row.Kind, row.Flag, areaAt(spot.Position), areaAt(land.Position)));
                }
            }
        }
        return crossings;
    }

    private static string Text(ReadOnlySpan<byte> row, int at)
    {
        var name = row.Slice(at, NameSize);
        var end = name.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
    }
}
