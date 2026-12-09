using System.Buffers.Binary;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.StoryFlags;

/// <summary>One NPC row of a quest: the quest's number, the map id it stands on (null for none), the placed NPC's name
/// (empty for none), its script (<c>npc_QUEST_001_001</c>, the file name of <c>script/npc/npc_QUEST_001_001.cnut</c>)
/// and the talk functions its slots name, in slot order.</summary>
public sealed record QuestNpc(int Quest, int? Map, string Npc, string Script, IReadOnlyList<string> Talks);

/// <summary>Reads the quest NPC table, <c>COMMON/init/data/QuestNpcLayout.bin</c>, which names the quest people's
/// scripts, the numbered <c>npc_QUEST_*</c> ones no field's <c>.npctbl</c> names among them (#1870). The game's loader
/// (<c>0x55d5e0</c>, class <c>fldQuestNpcLayout</c>) walks it as: <c>QNPCL</c>, the group count at <c>+0x8</c>, then
/// from <c>+0x10</c> per group its key (the quest number), a type, a row count at <c>+0x8</c> and that many
/// <see cref="RowSize"/>-byte rows (docs/findings/field-quest-npc-layout-names-kind-1-static.md). A row
/// holds the map id as the <c>u16</c> at <c>+0x4</c> (<c>0xffff</c> for none), the NPC, script and message names
/// (<see cref="NameSize"/> bytes each) from <c>+0xec</c>, and 15 talk slots of <see cref="SlotSize"/> bytes from
/// <c>+0x14c</c>, each empty, <c>-</c> or a function name (docs/findings/quest-npcs-from-quest-npc-layout-static.md).
/// On game build 548ddc95… (Steam build 18330018).</summary>
public static class QuestNpcTable
{
    /// <summary>The table's file name, beside <c>MapData.bin</c> in <c>COMMON/init/data</c>.</summary>
    public const string FileName = "QuestNpcLayout.bin";

    /// <summary>One row's bytes.</summary>
    public const int RowSize = 0x1d4;

    /// <summary>The space each name takes.</summary>
    public const int NameSize = 0x20;

    /// <summary>The space each talk slot takes.</summary>
    public const int SlotSize = 8;

    private const string MapFileName = "MapData.bin";
    private const int HeaderSize = 0x10;
    private const int GroupHeaderSize = 12;
    private const int MapAt = 0x4;
    private const int NpcAt = 0xec;
    private const int ScriptAt = 0x10c;
    private const int SlotsAt = 0x14c;
    private const int Slots = 15;
    private const ushort None = 0xffff;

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

    /// <summary>Adds each row's talks to <paramref name="tables"/>, at the field <paramref name="fileOf"/> gives its map
    /// (<c>f_&lt;a&gt;_&lt;b&gt;</c>), as an <c>.npctbl</c>'s would be; a row with no script or talk, or whose map names no
    /// field, is left out. Returns
    /// how many rows were linked.</summary>
    public static int Link(TriggerTables tables, IReadOnlyList<QuestNpc> rows, Func<int, (int A, int B)?> fileOf)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(fileOf);
        var linked = 0;
        foreach (var row in rows)
        {
            if (row.Script.Length == 0 || row.Talks.Count == 0 || row.Map is not { } map || fileOf(map) is not { } file)
            {
                continue;
            }
            var field = $"f_{file.A:D4}_{file.B:D3}";
            if (!tables.Talks.TryGetValue(row.Script, out var list))
            {
                tables.Talks[row.Script] = list = [];
            }
            foreach (var talk in row.Talks)
            {
                list.Add((field, new NpcTalk(row.Script, talk, row.Npc.Length == 0 ? [] : [row.Npc])));
            }
            linked++;
        }
        return linked;
    }

    /// <summary>Links the rows of the first <see cref="FileName"/> under <paramref name="root"/> through the
    /// <c>MapData.bin</c> beside it; 0 when either is missing or unreadable.</summary>
    public static int LinkFrom(string root, TriggerTables tables)
    {
        var file = Directory.EnumerateFiles(root, FileName, SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .FirstOrDefault();
        var maps = file is null ? null : Path.Combine(Path.GetDirectoryName(file)!, MapFileName);
        if (file is null || !File.Exists(maps) || Parse(File.ReadAllBytes(file)) is not { } rows ||
            NavMapFiles.Parse(File.ReadAllBytes(maps)) is not { } files)
        {
            return 0;
        }
        return Link(tables, rows, files.FileOf);
    }

    private static QuestNpc Row(int quest, ReadOnlySpan<byte> row)
    {
        var map = BinaryPrimitives.ReadUInt16LittleEndian(row[MapAt..]);
        var talks = new List<string>();
        for (var s = 0; s < Slots; s++)
        {
            var name = Name(row.Slice(SlotsAt + (s * SlotSize), SlotSize));
            if (name.Length > 0 && name != "-" && !talks.Contains(name))
            {
                talks.Add(name);
            }
        }
        return new(quest, map == None ? null : map, Name(row.Slice(NpcAt, NameSize)), Name(row.Slice(ScriptAt, NameSize)), talks);
    }

    private static string Name(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}
