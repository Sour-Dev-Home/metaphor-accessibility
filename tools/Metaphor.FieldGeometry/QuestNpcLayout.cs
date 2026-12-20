using System.Buffers.Binary;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>One NPC row of a quest: the quest's number, the map id it stands on (null for none), the placed NPC's name
/// (empty for none), its script (<c>npc_QUEST_001_001</c>, the file name of <c>script/npc/npc_QUEST_001_001.cnut</c>)
/// and the talk functions its slots name, in slot order; then its <c>NpcID.bin</c> index (null for none), the flags
/// it appears and leaves by (null for none: placed only while the first is on and the second off) and the pairs that
/// hide it while their first flag is on and their second off (null for an end that is <c>0xffff</c>), then the
/// calendar gates the <c>u32</c> at <c>+0xc</c> holds (#2248): the time <see cref="Slots"/>, the five
/// <see cref="Weekdays"/> and four <see cref="Weather"/> groups as <c>1</c> or <c>0</c> characters, as
/// <c>data/calendar/people-hours.json</c> writes them, and whether the game's test (<c>0x55ce20</c>) can ever pass it
/// (<see cref="Spawns"/>; docs/findings/people-placements-static.md, "Quest givers").</summary>
public sealed record QuestNpc(int Quest, int? Map, string Npc, string Script, IReadOnlyList<string> Talks,
    int? NpcId = null, int? Appears = null, int? Leaves = null, IReadOnlyList<(int? On, int? Off)>? Hidden = null,
    IReadOnlyList<string>? Slots = null, string Weekdays = "", string Weather = "", bool Spawns = true);

/// <summary>Reads the quest NPC table, <c>COMMON/init/data/QuestNpcLayout.bin</c>, which names the quest people's
/// scripts, the numbered <c>npc_QUEST_*</c> ones no field's <c>.npctbl</c> names among them (#1870). The game's loader
/// (<c>0x55d5e0</c>, class <c>fldQuestNpcLayout</c>) walks it as: <c>QNPCL</c>, the group count at <c>+0x8</c>, then
/// from <c>+0x10</c> per group its key (the quest number), a type, a row count at <c>+0x8</c> and that many
/// <see cref="RowSize"/>-byte rows (docs/findings/field-quest-npc-layout-names-kind-1-static.md). A row
/// holds the NpcID index as the <c>u16</c> at <c>+0x2</c> and the map id at <c>+0x4</c> (<c>0xffff</c> for none), the
/// NPC, script and message names (<see cref="NameSize"/> bytes each) from <c>+0xec</c>, and 15 talk slots of
/// <see cref="SlotSize"/> bytes from <c>+0x14c</c>, each empty, <c>-</c> or a function name
/// (docs/findings/quest-npcs-from-quest-npc-layout-static.md). The loader copies the <c>u16</c> at <c>+0x0</c>, the
/// pairs at <c>+0x10</c> to <c>+0x1a</c>, the appear and leave flags at <c>+0x1c</c> and <c>+0x1e</c> and ten hiding
/// pairs from <c>+0x20</c>, and <c>0x55ce20</c> tests them (docs/findings/people-placements-static.md, "Quest givers",
/// #2249). On game build 548ddc95… (Steam build 18330018).</summary>
public static class QuestNpcLayout
{
    /// <summary>Where the table is in the archive.</summary>
    public const string Path = "COMMON/init/data/QuestNpcLayout.bin";

    /// <summary>One row's bytes.</summary>
    public const int RowSize = 0x1d4;

    /// <summary>The space each name takes.</summary>
    public const int NameSize = 0x20;

    /// <summary>The space each talk slot takes.</summary>
    public const int SlotSize = 8;

    private const int HeaderSize = 0x10;
    private const int GroupHeaderSize = 12;
    private const int ModeAt = 0x0;
    private const int NpcIdAt = 0x2;
    private const int MapAt = 0x4;
    private const int AppearsAt = 0x1c;
    private const int LeavesAt = 0x1e;
    private const int WeekdaySkipAt = 0x14;
    private const int HiddenAt = 0x20;
    private const int HiddenPairs = 10;
    private const int Spawning = 2;
    private const int StateBitsFrom = 14;
    private const uint StateBits = 0x1ffff;
    private const int GatesAt = 0xc;
    private const int NpcAt = 0xec;
    private const int ScriptAt = 0x10c;
    private const int SlotsAt = 0x14c;
    private const int Slots = 15;
    private const ushort None = 0xffff;

    // The time list's seven entries, yoake to shinya, as the people table names them (CalendarSlots.Names in
    // Metaphor.StoryFlags, which references this project, so the names are repeated here): 0x55d5e0 fills it from bit 2,
    // bit 1 four times, then bit 2 twice (bit 1 day, bit 2 night; docs/findings/people-placements-static.md).
    private static readonly string[] SlotNames = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    private static ReadOnlySpan<byte> Magic => "QNPCL"u8;

    /// <summary>The rows in <paramref name="bytes"/>, in file order; null when the bytes aren't the table or its groups
    /// don't end where the bytes do.</summary>
    public static IReadOnlyList<QuestNpc>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var groups = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        var rows = new List<QuestNpc>();
        var at = HeaderSize;
        for (var g = 0u; g < groups; g++)
        {
            if (bytes.Length - at < GroupHeaderSize)
            {
                return null;
            }
            var quest = BinaryPrimitives.ReadInt32LittleEndian(bytes[at..]);
            var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(at + 8)..]);
            at += GroupHeaderSize;
            if ((ulong)count * RowSize > (ulong)(bytes.Length - at))
            {
                return null;
            }
            for (var i = 0; i < count; i++, at += RowSize)
            {
                rows.Add(Row(quest, bytes.Slice(at, RowSize)));
            }
        }
        return at == bytes.Length ? rows : null;
    }

    private static QuestNpc Row(int quest, ReadOnlySpan<byte> row)
    {
        var talks = new List<string>();
        var open = false;
        for (var s = 0; s < Slots; s++)
        {
            var name = Name(row.Slice(SlotsAt + (s * SlotSize), SlotSize));
            open |= name != "-";
            if (name.Length > 0 && name != "-" && !talks.Contains(name))
            {
                talks.Add(name);
            }
        }
        var hidden = new List<(int?, int?)>();
        for (var p = 0; p < HiddenPairs; p++)
        {
            var (on, off) = (U16(row, HiddenAt + (p * 4)), U16(row, HiddenAt + (p * 4) + 2));
            if (on is not null || off is not null)
            {
                hidden.Add((on, off));
            }
        }
        var gates = BinaryPrimitives.ReadUInt32LittleEndian(row[GatesAt..]);
        var slots = SlotNames.Where((_, i) => (gates >> (i is >= 1 and <= 4 ? 1 : 2) & 1) != 0).ToList();
        var weekdays = Bits(gates, 3, 5);
        // 0x55ce20 fails a row whose +0x0 isn't 2 or whose map is 0xffff before any other test; one whose weekday list is empty unless the pair
        // at +0x14 skips that list; one with none of the 17 gate bits from bit 14 (the list at +0xf0); and one whose 15
        // talk slots are all "-" (the list at +0x118, false only for "-"). The time and weather lists can be skipped.
        var spawns = BinaryPrimitives.ReadUInt16LittleEndian(row[ModeAt..]) == Spawning && U16(row, MapAt) is not null &&
            (weekdays.Contains('1', StringComparison.Ordinal) || U16(row, WeekdaySkipAt) is not null ||
                U16(row, WeekdaySkipAt + 2) is not null) &&
            (gates >> StateBitsFrom & StateBits) != 0 && open;
        return new(quest, U16(row, MapAt), Name(row.Slice(NpcAt, NameSize)), Name(row.Slice(ScriptAt, NameSize)), talks,
            U16(row, NpcIdAt), U16(row, AppearsAt), U16(row, LeavesAt), hidden, slots, weekdays, Bits(gates, 8, 4), spawns);
    }

    private static string Bits(uint gates, int from, int count) =>
        new([.. Enumerable.Range(from, count).Select(b => (gates >> b & 1) != 0 ? '1' : '0')]);

    private static int? U16(ReadOnlySpan<byte> row, int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(row[at..]) is var v && v != None ? v : null;

    private static string Name(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}
