using System.Buffers.Binary;
using System.Text;

namespace Metaphor.StoryFlags;

/// <summary>One named row of a field's people table (<c>layout/npc/f_*.npctbl</c>) with every gate the engine tests it
/// by (#2191): the window <see cref="From"/> and <see cref="Until"/> (<c>+0x12</c>, <c>+0x14</c>), the day or night
/// pair, the five weekdays and four weather groups (<c>+0x7e</c> to <c>+0x88</c>), up to ten flag windows that hide the
/// person (<c>+0x16</c>), a day-count window (<c>+0x68</c>), day windows that hide them (<c>+0x6a</c>) and a holiday mode
/// (<c>+0x41</c>). <c>fldNpcLayout::vf5</c> (<c>0x5a37f0</c>) loads them and <c>0x5a3450</c> tests them, on game build
/// 548ddc95… (Steam build 18330018; docs/findings/people-placements-static.md). <see cref="Script"/> (<c>+0xec</c>) is the
/// file the loader formats as <c>%s.msg</c>, the person's messages; <see cref="Code"/> (<c>+0xcc</c>) the one it formats
/// as <c>%s.cnut</c>, their script; <see cref="Talks"/> the functions named in the 17 eight-byte slots from
/// <c>+0x10c</c>, of which <see cref="Function"/> is the first.</summary>
public sealed record PersonRow(
    string Field, int Row, string Name, string Script, string Function, int? From, int? Until,
    string DayNight, string Weekdays, string Weather,
    IReadOnlyList<(int? On, int? Off)> Hidden, (int? From, int? Until)? Days, IReadOnlyList<(int? From, int? Until)> HiddenDays,
    int Holiday, string Code = "-", IReadOnlyList<string>? Talks = null)
{
    /// <summary>The functions the row's slots name, without the <c>-</c>, <c>#</c> and <c>$</c> markers or empty slots,
    /// in slot order, each once; which slot runs when isn't read.</summary>
    public IReadOnlyList<string> Talks { get; } = Talks ?? [];

    /// <summary>The time slots the day or night bytes allow: the day byte <c>+0x7e</c> fills the time list's entries 1
    /// to 4 (<c>asa</c> to <c>yugata</c>), the night byte <c>+0x7f</c> entries 0, 5 and 6.</summary>
    public IReadOnlyList<string> Slots => PeopleTable.DaySlots(DayNight[0] == '1', DayNight[1] == '1');
}

/// <summary>One record of the follower layout (<c>COMMON/init/data/FollowerLayout.bin</c>), where a Follower (the game's
/// word for a bond character) stands (#2191): its group key, its index in the group, its NpcID, the map number, the
/// <c>.npc</c> record it stands at, its script and function, the flags at <c>+0x10</c> to <c>+0x1a</c> and the bits at
/// <c>+0x1c</c>. <c>0x539820</c> loads them; the test that uses them is in <c>.text1</c>, so what the flags and bits
/// mean is read from the data only, <c>[NEEDS VERIFICATION]</c> (docs/findings/people-placements-static.md).</summary>
public sealed record FollowerRow(
    int Group, int Index, int Npc, int Map, string Name, string Script, string Function,
    IReadOnlyList<int> From, IReadOnlyList<int> Until, IReadOnlyList<string> Slots, string Weekdays, string Extra, string Unread);

/// <summary>Reads the people tables and the follower layout from the extracted game files (#2191).</summary>
public static class PeopleTable
{
    /// <summary>A people table's row size and where its rows start (docs/findings/world-model-objects-static.md).</summary>
    public const int RowSize = 0x194, RowsAt = 0x10;

    /// <summary>A follower layout record's size (docs/findings/field-follower-layout-names-kind-5-static.md).</summary>
    public const int FollowerSize = 0xa8;

    private const int ShowFrom = 0x12, ShowUntil = 0x14, HiddenAt = 0x16, Windows = 10, HolidayAt = 0x41;
    private const int DaysAt = 0x68, HiddenDaysAt = 0x6a, DayAt = 0x7e, WeekdaysAt = 0x80, WeatherAt = 0x85;
    private const int NameAt = 0xac, CodeAt = 0xcc, ScriptAt = 0xec, FunctionAt = 0x10c, NameSize = 0x20;
    private const int TalkSlots = 17, TalkSize = 8;

    /// <summary>The time slots for the day and night bytes, in time index order.</summary>
    public static IReadOnlyList<string> DaySlots(bool day, bool night) =>
        [.. CalendarSlots.Names.Where((_, i) => i is >= 1 and <= 4 ? day : night)];

    /// <summary>A people table's rows that name a person, or null when the bytes aren't a people table.</summary>
    public static IReadOnlyList<PersonRow>? Rows(string field, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < RowsAt || !bytes[..6].SequenceEqual("NPCTBL"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || RowsAt + (long)count * RowSize != bytes.Length)
        {
            return null;
        }
        var rows = new List<PersonRow>();
        for (var i = 0; i < count; i++)
        {
            var row = bytes.Slice(RowsAt + i * RowSize, RowSize);
            var name = Text(row.Slice(NameAt, NameSize));
            if (name.Length == 0 || name == "-")
            {
                continue;
            }
            var hidden = new List<(int?, int?)>();
            var hiddenDays = new List<(int?, int?)>();
            for (var k = 0; k < Windows; k++)
            {
                if (Pair(Flag(row, HiddenAt + 4 * k), Flag(row, HiddenAt + 4 * k + 2)) is { } flags)
                {
                    hidden.Add(flags);
                }
                if (Pair(Day(row[HiddenDaysAt + 2 * k]), Day(row[HiddenDaysAt + 2 * k + 1])) is { } days)
                {
                    hiddenDays.Add(days);
                }
            }
            rows.Add(new(field, i, name, Text(row.Slice(ScriptAt, NameSize)), Text(row.Slice(FunctionAt, NameSize)),
                Flag(row, ShowFrom), Flag(row, ShowUntil), Bits(row.Slice(DayAt, 2)), Bits(row.Slice(WeekdaysAt, 5)),
                Bits(row.Slice(WeatherAt, 4)), hidden, Pair(Day(row[DaysAt]), Day(row[DaysAt + 1])), hiddenDays, row[HolidayAt],
                Text(row.Slice(CodeAt, NameSize)), TalkNames(row)));
        }
        return rows;
    }

    /// <summary>The follower layout's records: <c>FLWLYT</c>, a group count at <c>+0x8</c>, then from <c>+0x10</c> per
    /// group a <c>u16</c> key, a <c>u16</c> count and that many records; null when the walk doesn't end exactly at the
    /// end of the bytes.</summary>
    public static IReadOnlyList<FollowerRow>? Followers(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < RowsAt || !bytes[..6].SequenceEqual("FLWLYT"u8))
        {
            return null;
        }
        var groups = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        var rows = new List<FollowerRow>();
        var at = RowsAt;
        for (var g = 0; g < groups; g++)
        {
            if (at + 4 > bytes.Length)
            {
                return null;
            }
            int key = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]), count = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at + 2)..]);
            at += 4;
            for (var i = 0; i < count; i++, at += FollowerSize)
            {
                if (at + FollowerSize > bytes.Length)
                {
                    return null;
                }
                rows.Add(Follower(key, i, bytes.Slice(at, FollowerSize).ToArray()));
            }
        }
        return at == bytes.Length ? rows : null;
    }

    // The u16s as 0x539820 copies them: NpcID +0x0, map +0x2, unread +0x4 to +0xe, three "from" flags +0x10 and three
    // "until" flags +0x16 (the split is read from the data), the bits +0x1c (bit 13 isn't copied).
    private static FollowerRow Follower(int key, int index, byte[] r)
    {
        int U(int at) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(at));
        List<int> Flags(int at) => [.. Enumerable.Range(0, 3).Select(k => U(at + 2 * k)).Where(f => f != 0xffff)];
        var bits = U(0x1c);
        string Bit(int from, int count) => new([.. Enumerable.Range(from, count).Select(b => (bits >> b & 1) != 0 ? '1' : '0')]);
        var unread = string.Join(' ', Enumerable.Range(0, 6).Select(k => U(4 + 2 * k).ToString("x4", System.Globalization.CultureInfo.InvariantCulture)));
        return new(key, index, U(0), U(2), Text(r.AsSpan(0x28, NameSize)), Text(r.AsSpan(0x48, NameSize)), Text(r.AsSpan(0x68, NameSize)),
            Flags(0x10), Flags(0x16), [.. CalendarSlots.Names.Where((_, i) => (bits >> (i + 1) & 1) != 0)],
            Bit(8, 5), Bit(14, 2), unread);
    }

    private static (int?, int?)? Pair(int? a, int? b) => a is null && b is null ? null : (a, b);

    private static int? Flag(ReadOnlySpan<byte> row, int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(row[at..]) is var v && v != 0xffff ? v : null;

    private static int? Day(byte b) => b == 0xff ? null : b;

    private static string Bits(ReadOnlySpan<byte> bytes)
    {
        var s = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            s.Append(b != 0 ? '1' : '0');
        }
        return s.ToString();
    }

    // The 17 eight-byte function slots from +0x10c that fldNpcLayout::vf5 walks, skipping "-", "#", "$" and empty ones.
    private static List<string> TalkNames(ReadOnlySpan<byte> row)
    {
        var names = new List<string>();
        for (var k = 0; k < TalkSlots; k++)
        {
            var name = Text(row.Slice(FunctionAt + k * TalkSize, TalkSize));
            if (name is not ("" or "-" or "#" or "$") && !names.Contains(name))
            {
                names.Add(name);
            }
        }
        return names;
    }

    private static string Text(ReadOnlySpan<byte> bytes)
    {
        var end = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
