using System.Buffers.Binary;
using System.Text;

namespace Metaphor.TravelNetwork;

/// <summary>A row of the fast travel list (#2195): its id (its row), the map it takes the player to and that map's
/// field, whether the field is in a released chapter, the flags it needs set and clear, its gate (the row's
/// <c>+0xe</c> cell, tested by code not read; -1 for none, otherwise [NEEDS VERIFICATION]), the function of
/// <c>shortcut_stop.cnut</c> that may stop it, and whether any of its four limit bytes is set (none is on build
/// 548ddc95; what they limit is [NEEDS VERIFICATION]).</summary>
public sealed record FastTravelPoint(
    int Id, int Map, string? Field, bool Released, IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff, int Gate,
    string? Check, bool Limited);

/// <summary>Reads <c>COMMON/init/data/MapShortcut.bin</c>, the rows the fast travel list is built from (#2195). Layout
/// on game build 548ddc95… (Steam build 18330018), read offline and by <c>0x3bf680</c>, which builds the list
/// (docs/findings/travel-network-static.md#fast-travel): <c>MAPSC</c>, a row count at <c>+0x8</c>, then rows of
/// <c>0x48</c> bytes from <c>+0x10</c>. In a row: the map at <c>+0x0</c>; a flag that must be set at <c>+0xc</c>; the
/// gate at <c>+0xe</c>; two flags that must be clear at <c>+0x10</c> and <c>+0x12</c>; four limit bytes at
/// <c>+0x14</c>; the check function's name at <c>+0x28</c>, 32 bytes, NUL-ended. <c>0xffff</c> is "none".</summary>
public static class FastTravelTable
{
    /// <summary>Bytes before the first row.</summary>
    public const int HeaderSize = 0x10;

    /// <summary>Bytes per row.</summary>
    public const int RowSize = 0x48;

    /// <summary><c>FLD_ACT_UNLOCK_MAP</c> (7177, <c>0x1c09</c>): <c>0x3bf680</c> builds no list while it is clear.</summary>
    public const int UnlockFlag = 7177;

    /// <summary><c>FLD_MAP_JUMP_OFF</c> (7099, <c>0x1bbb</c>): while it is set, <c>0x3bf680</c> lists rows as not
    /// usable.</summary>
    public const int OffFlag = 7099;

    private const int None = 0xffff;
    private const int MapCell = 0x0;
    private const int NeedsCell = 0xc;
    private const int GateCell = 0xe;
    private const int FirstOffCell = 0x10;
    private const int SecondOffCell = 0x12;
    private const int LimitBytes = 0x14;
    private const int CheckName = 0x28;
    private const int CheckNameSize = 32;

    private static ReadOnlySpan<byte> Magic => "MAPSC"u8;

    /// <summary>Every row, or null when <paramref name="bytes"/> don't start with <c>MAPSC</c> or don't hold the rows
    /// the count says. <paramref name="fieldOf"/> gives a map id's field (null when unknown) and
    /// <paramref name="released"/> whether a field is in a released chapter.</summary>
    public static IReadOnlyList<FastTravelPoint>? Parse(ReadOnlySpan<byte> bytes, Func<int, string?> fieldOf,
        Func<string, bool> released)
    {
        ArgumentNullException.ThrowIfNull(fieldOf);
        ArgumentNullException.ThrowIfNull(released);
        if (bytes.Length < HeaderSize || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || (long)count * RowSize > bytes.Length - HeaderSize)
        {
            return null;
        }
        var points = new List<FastTravelPoint>(count);
        for (var id = 0; id < count; id++)
        {
            var row = bytes.Slice(HeaderSize + (id * RowSize), RowSize);
            var map = Cell(row, MapCell);
            var field = map == None ? null : fieldOf(map);
            var name = row.Slice(CheckName, CheckNameSize);
            var end = name.IndexOf((byte)0);
            var check = Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
            points.Add(new FastTravelPoint(
                id, map == None ? -1 : map, field, field is not null && released(field), Flags(row, NeedsCell),
                Flags(row, FirstOffCell, SecondOffCell), Cell(row, GateCell) is var gate && gate == None ? -1 : gate,
                check.Length == 0 ? null : check, row.Slice(LimitBytes, 4).ContainsAnyExcept((byte)0)));
        }
        return points;
    }

    private static int Cell(ReadOnlySpan<byte> row, int at) => BinaryPrimitives.ReadUInt16LittleEndian(row[at..]);

    private static int[] Flags(ReadOnlySpan<byte> row, params ReadOnlySpan<int> cells)
    {
        var flags = new List<int>();
        foreach (var at in cells)
        {
            if (Cell(row, at) is var flag && flag != None)
            {
                flags.Add(flag);
            }
        }
        return [.. flags];
    }
}
