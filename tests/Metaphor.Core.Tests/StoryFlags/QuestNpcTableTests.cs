using System.Buffers.Binary;
using System.Text;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The quest NPC table, <c>QuestNpcLayout.bin</c> (#1870): each quest's NPC rows read, and their talks linked
/// to the field their map id names. Hand-made tables with made-up names only, never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class QuestNpcTableTests
{
    private sealed record Row(int Map, string Npc, string Script, params string[] Slots);

    [Fact]
    public void EachQuestsRowsGiveTheirMapScriptAndTalks()
    {
        // A talk two slots name is listed once; empty and "-" slots name none.
        var bytes = Table(
            (0, []),
            (1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01", "-", "talk03", "talk01")]),
            (26, [new Row(0xffff, "", "npc_QUEST_026_001", "talk01"), new Row(1, "npc_002", "npc_QUEST_026_002", "", "talk02")]));

        var rows = QuestNpcTable.Parse(bytes)!;

        Assert.Equal(
            ["1:2:npc_001:npc_QUEST_001_001:talk01,talk03", "26::-:npc_QUEST_026_001:talk01", "26:1:npc_002:npc_QUEST_026_002:talk02"],
            rows.Select(r => $"{r.Quest}:{r.Map}:{(r.Npc.Length == 0 ? "-" : r.Npc)}:{r.Script}:{string.Join(',', r.Talks)}"));
    }

    [Fact]
    public void AnythingButTheTableIsNull()
    {
        var bytes = Table((1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01")]));
        var magic = (byte[])bytes.Clone();
        magic[0] = (byte)'X';

        Assert.Null(QuestNpcTable.Parse(magic));
        Assert.Null(QuestNpcTable.Parse(bytes.AsSpan(0, bytes.Length - 1)));
        Assert.Null(QuestNpcTable.Parse([.. bytes, 0]));
    }

    [Fact]
    public void ATalkIsLinkedToTheFieldItsMapNamesAndARowWithNoneStaysUnlinked()
    {
        var rows = QuestNpcTable.Parse(Table(
            (1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01")]),
            (26, [new Row(0xffff, "", "npc_QUEST_026_001", "talk01"), new Row(2, "npc_0001_002_A_01", ""),
                new Row(2, "npc_003", "npc_QUEST_026_003", "-")])))!;
        var tables = new TriggerTables();

        var linked = QuestNpcTable.Link(tables, rows, map => map == 2 ? (1, 2) : null);

        Assert.Equal(1, linked);
        Assert.Equal(["npc_QUEST_001_001"], tables.Talks.Keys);
        var talk = StoryEvents.For(Node("npc_QUEST_001_001", "talk01"), tables);
        Assert.Equal("talk", talk.Trigger);
        Assert.Equal("f_0001_002", talk.Place!.Field);
        Assert.Equal("npc_QUEST_001_001", talk.Place.Key);
        Assert.Equal(["npc_001"], talk.Place.Names!);
        Assert.Equal("call", StoryEvents.For(Node("npc_QUEST_001_001", "talk02"), tables).Trigger);
        Assert.Equal("call", StoryEvents.For(Node("npc_QUEST_026_001", "talk01"), tables).Trigger);
    }

    [Fact]
    public void TheEventFolderReadsTheQuestTableBesideTheMapTable()
    {
        var root = Directory.CreateTempSubdirectory("quest-npcs-");
        try
        {
            var data = Directory.CreateDirectory(Path.Combine(root.FullName, "COMMON", "init", "data")).FullName;
            File.WriteAllBytes(Path.Combine(data, "QuestNpcLayout.bin"),
                Table((1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01")])));
            File.WriteAllBytes(Path.Combine(data, "MapData.bin"), Maps((2, 1, 2)));

            var tables = EventFolder.Tables(root.FullName, out var counts);

            Assert.Equal(1, counts[QuestNpcTable.FileName]);
            Assert.Equal("f_0001_002", Assert.Single(tables.Talks["npc_QUEST_001_001"]).Field);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static StoryNode Node(string script, string function) =>
        new($"COMMON/field/source/script/npc/{script}.cnut", function, [], [], [0x10], [], [], null);

    // QNPCL, the group count at +0x8, then per group the quest, a u16 kind (0xffff), the row count and 0x1d4-byte rows:
    // the map id at +0x4, the NPC, script and message names at +0xec, +0x10c and +0x12c, 15 8-byte talk slots at +0x14c.
    private static byte[] Table(params (int Quest, Row[] Rows)[] groups)
    {
        var header = new byte[0x10];
        Encoding.ASCII.GetBytes("QNPCL").CopyTo(header, 0);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(8), groups.Length);
        var bytes = new List<byte>(header);
        foreach (var (quest, rows) in groups)
        {
            var head = new byte[12];
            BinaryPrimitives.WriteInt32LittleEndian(head, quest);
            BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(4), 0xffff);
            BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), rows.Length);
            bytes.AddRange(head);
            foreach (var row in rows)
            {
                var entry = new byte[0x1d4];
                entry.AsSpan().Fill(0xff);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), (ushort)row.Map);
                Name(entry, 0xec, 0x20, row.Npc);
                Name(entry, 0x10c, 0x20, row.Script);
                Name(entry, 0x12c, 0x20, row.Script);
                for (var i = 0; i < 15; i++)
                {
                    Name(entry, 0x14c + (8 * i), 8, i < row.Slots.Length ? row.Slots[i] : "");
                }
                bytes.AddRange(entry);
            }
        }
        return [.. bytes];
    }

    private static void Name(byte[] entry, int at, int size, string name)
    {
        entry.AsSpan(at, size).Clear();
        Encoding.ASCII.GetBytes(name).CopyTo(entry, at);
    }

    // MAPD, the row count at +0x8, 0x2c-byte rows from +0x10 with the field file numbers at +0x8 and +0xa.
    private static byte[] Maps(params (int Map, int A, int B)[] maps)
    {
        var count = maps.Max(m => m.Map) + 1;
        var bytes = new byte[0x10 + (0x2c * count)];
        bytes.AsSpan(0x10).Fill(0xff);
        Encoding.ASCII.GetBytes("MAPD").CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), count);
        foreach (var (map, a, b) in maps)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10 + (0x2c * map) + 8), (ushort)a);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10 + (0x2c * map) + 0xa), (ushort)b);
        }
        return bytes;
    }
}
