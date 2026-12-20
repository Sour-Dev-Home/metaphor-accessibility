using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>A row of <see cref="LadderTable"/>: the ladder <paramref name="Id"/> of field <c>f_&lt;a&gt;_&lt;b&gt;</c>, the
/// story flag it waits for and the one that shuts it (null for none), and whether the row is on at all.</summary>
public readonly record struct LadderRow(int A, int B, int Id, int? Flag, int? Until, bool On = true);

/// <summary>A ladder of a field: the scene entry whose instance number is its row's id, where it stands, its ends (the
/// field's <c>in_</c> and <c>out_</c> volumes beside it; null when it has none), the walkable areas there, and its row's
/// flags and on byte. It goes both ways.</summary>
public readonly record struct Ladder(int Id, Vector3 At, Vector3? Bottom, Vector3? Top, int? Area, int? TopArea,
    int? Flag, int? Until, bool On = true);

/// <summary>The game's one ladder table, <c>layout/ladder/f_0000_000.ladtbl</c>: <c>LADTBL</c>, the row count at
/// <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>, each with its field's two numbers and the ladder's
/// id (<c>u32</c>s at <c>+0x0</c>, <c>+0x4</c> and <c>+0x8</c>) and two story flags (<c>u16</c>s at <c>+0xc</c> and
/// <c>+0xe</c>, <c>0xffff</c> for none), and a byte at <c>+0x12</c>, 0 for a row that is off. A ladder (<c>fldGmcLadder</c>) takes the row whose id is its scene entry's
/// instance number, as a door does its <c>.doortbl</c> row, and offers its prompt only with the row on, its first flag
/// set and its second off. That the file's byte and two flags are those is read from the warship, not the loader
/// (docs/findings/ladders-join-the-warship-decks-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public static class LadderTable
{
    /// <summary>The table's archive path.</summary>
    public const string Path = "COMMON/field/source/layout/ladder/f_0000_000.ladtbl";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x34;

    /// <summary>How far across, in world units, a ladder's end volume may stand from it: the ladder's own volumes are
    /// 150 each way from its ends (<c>fldGmcLadder::vf7</c>).</summary>
    public const float Reach = 150;

    private const int First = 0x10;
    private const int CountAt = 0x8;
    private const int FlagAt = 0xc;
    private const int UntilAt = 0xe;
    private const int OnAt = 0x12;
    private const ushort NoFlag = 0xffff;

    private static ReadOnlySpan<byte> Magic => "LADTBL"u8;

    /// <summary>The rows that name a field, in file order, or null when <paramref name="bytes"/> aren't a ladder table.
    /// </summary>
    public static IReadOnlyList<LadderRow>? Parse(ReadOnlySpan<byte> bytes)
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
        var rows = new List<LadderRow>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var (a, b) = (BinaryPrimitives.ReadInt32LittleEndian(row), BinaryPrimitives.ReadInt32LittleEndian(row[4..]));
            if (a != 0 || b != 0)
            {
                rows.Add(new(a, b, BinaryPrimitives.ReadInt32LittleEndian(row[8..]), Flag(row[FlagAt..]), Flag(row[UntilAt..]),
                    row[OnAt] != 0));
            }
        }
        return rows;
    }

    /// <summary>The ladders of field <c>f_&lt;a&gt;_&lt;b&gt;</c>: each of its rows in <paramref name="table"/> whose id
    /// one scene entry holds (<paramref name="entries"/>, <see cref="DoorPlaces.Entries"/>), then each entry whose model
    /// is a ladder (<paramref name="modelEnds"/>) and whose id no row of the table holds. <c>fldGmcLadder::vf7</c> binds
    /// no row to such a ladder, and <c>vf3</c> offers the prompt of a ladder with no row: it waits for no flag and is
    /// never shut (docs/findings/dungeon-markers-short-of-triggers-static.md). An end is the <c>in_</c> (bottom) or
    /// <c>out_</c> (top) volume nearest the ladder within <see cref="Reach"/>, else the model's node of that end placed
    /// at the ladder. <paramref name="areaAt"/> gives the walkable area at a point.</summary>
    public static IReadOnlyList<Ladder> Ladders(int a, int b, IReadOnlyList<LadderRow> table,
        IReadOnlyDictionary<int, SceneEntry> entries, IReadOnlyList<Volume> volumes, Func<Vector3, int?> areaAt,
        Func<SceneEntry, (Vector3 Bottom, Vector3 Top)?>? modelEnds = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(volumes);
        ArgumentNullException.ThrowIfNull(areaAt);
        Ladder Place(int id, SceneEntry entry, int? flag, int? until, bool on)
        {
            var at = entry.At;
            Volume? End(string prefix) => volumes.Where(v => v.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                    int.TryParse(v.Name.AsSpan(prefix.Length), out _) && Across(v.At, at) <= Reach)
                .Select(v => (Volume?)v).MinBy(v => Across(v!.Value.At, at));
            var (bottom, top) = (End("in_"), End("out_"));
            var nodes = bottom is null || top is null ? modelEnds?.Invoke(entry) : null;
            var low = bottom?.At ?? (nodes is { } n ? at + Vector3.Transform(n.Bottom, entry.Rotation) : null);
            var high = top?.At ?? (nodes is { } m ? at + Vector3.Transform(m.Top, entry.Rotation) : null);
            return new(id, at, low, high, bottom?.Area ?? areaAt(low ?? at),
                high is { } up ? top?.Area ?? areaAt(up) : null, flag, until, on);
        }
        var ladders = new List<Ladder>();
        foreach (var row in table.Where(r => (r.A, r.B) == (a, b)))
        {
            if (entries.TryGetValue(row.Id, out var entry))
            {
                ladders.Add(Place(row.Id, entry, row.Flag, row.Until, row.On));
            }
        }
        if (modelEnds is null)
        {
            return ladders;
        }
        // vf7 matches a row by id alone, so an id any row holds is left out: which row it binds isn't known.
        var ids = table.Select(r => r.Id).ToHashSet();
        foreach (var entry in entries.Values.Where(e => !ids.Contains(e.Instance)).OrderBy(e => e.Instance))
        {
            if (modelEnds(entry) is not null)
            {
                ladders.Add(Place(entry.Instance, entry, null, null, true));
            }
        }
        return ladders;
    }

    private static float Across(Vector3 p, Vector3 q) => new Vector2(p.X - q.X, p.Z - q.Z).Length();

    private static int? Flag(ReadOnlySpan<byte> at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(at) is var flag && flag != NoFlag ? flag : null;
}
