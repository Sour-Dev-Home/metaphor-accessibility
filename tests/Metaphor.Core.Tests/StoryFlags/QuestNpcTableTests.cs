using System.Buffers.Binary;
using System.Text;
using Metaphor.FieldGeometry;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The quest NPC table, <c>QuestNpcLayout.bin</c> (#1870): each quest's NPC rows read, and their talks linked
/// to the field their map id names. Hand-made tables with made-up names only, never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class QuestNpcTableTests
{
    private sealed record Row(int Map, string Npc, string Script, params string[] Slots)
    {
        public int NpcId { get; init; } = 0xffff;

        public int[] Flags { get; init; } = [];

        public uint? Gates { get; init; }

        public int Mode { get; init; } = 0xffff;

        public int WeekdaySkip { get; init; } = 0xffff;

        public int WeekdaySkipOff { get; init; } = 0xffff;
    }

    [Fact]
    public void EachQuestsRowsGiveTheirMapScriptAndTalks()
    {
        // A talk two slots name is listed once; empty and "-" slots name none.
        var bytes = Table(
            (0, []),
            (1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01", "-", "talk03", "talk01")]),
            (26, [new Row(0xffff, "", "npc_QUEST_026_001", "talk01"), new Row(1, "npc_002", "npc_QUEST_026_002", "", "talk02")]));

        var rows = QuestNpcLayout.Parse(bytes)!;

        Assert.Equal(
            ["1:2:npc_001:npc_QUEST_001_001:talk01,talk03", "26::-:npc_QUEST_026_001:talk01", "26:1:npc_002:npc_QUEST_026_002:talk02"],
            rows.Select(r => $"{r.Quest}:{r.Map}:{(r.Npc.Length == 0 ? "-" : r.Npc)}:{r.Script}:{string.Join(',', r.Talks)}"));
    }

    // The NpcID at +0x2, the appear and leave flags at +0x1c and +0x1e and the phase flags from +0x20, 0xffff for none.
    // The u32 at +0xc: bit 1 day, bit 2 night, bits 3 to 7 the weekdays, bits 8 to 11 the weather groups.
    [Fact]
    public void ARowGivesItsTimeSlotsWeekdaysAndWeatherGroupsFromTheGateBits()
    {
        var rows = QuestNpcLayout.Parse(Table(
            (4, [new Row(1, "npc_001", "s") { Gates = 0b0010_00110_010 },
                new Row(1, "npc_002", "s") { Gates = 0b1001_11111_100 },
                new Row(1, "npc_003", "s") { Gates = 0 }])))!;

        Assert.Empty(rows[2].Slots!);
        Assert.Equal(["asa", "gozen", "hiru", "yugata"], rows[0].Slots!);
        Assert.Equal(("01100", "0100"), (rows[0].Weekdays, rows[0].Weather));
        Assert.Equal(["yoake", "yoru", "shinya"], rows[1].Slots!);
        Assert.Equal(("11111", "1001"), (rows[1].Weekdays, rows[1].Weather));
        Assert.Equal(("00000", "0000"), (rows[2].Weekdays, rows[2].Weather));
    }

    [Fact]
    public void ARowGivesItsNpcIdAppearAndLeaveFlagsAndHidingPairs()
    {
        // From +0x20, ten pairs that hide the row while the first flag is on and the second off (0x55d5e0, 0x55ce20).
        var rows = QuestNpcLayout.Parse(Table(
            (3, [new Row(1, "npc_001", "npc_QUEST_003_001", "talk01") { NpcId = 28, Flags = [0x1d0b, 0x1d9d, 0x1174, 0xffff, 0xffff, 0x117e, 0x1186, 0x1199,
                    .. Enumerable.Repeat(0xffff, 12), 0x11a0, 0x11a1] },
                new Row(1, "npc_002", "") ])))!;

        Assert.Equal((28, 0x1d0b, 0x1d9d), (rows[0].NpcId, rows[0].Appears, rows[0].Leaves));
        // The tenth pair, at +0x44, is the last one read.
        Assert.Equal([(0x1174, null), (null, 0x117e), (0x1186, 0x1199), (0x11a0, 0x11a1)], rows[0].Hidden!);
        Assert.Equal((null, null, null), (rows[1].NpcId, rows[1].Appears, rows[1].Leaves));
        Assert.Empty(rows[1].Hidden!);
    }

    [Fact]
    public void ARowSpawnsOnlyWhenNoListTheGameTestsIsShutForGood()
    {
        // 0x55ce20 fails a row whose +0x0 isn't 2; one with no weekday bit unless the +0x14 pair skips the list; one
        // with none of the gate bits 14 to 30; and one whose talk slots are all "-".
        const uint open = 0x4000 | 0b1111_11111_110;
        var rows = QuestNpcLayout.Parse(Table(
            (4, [new Row(1, "a", "s") { Mode = 2, Gates = open },
                new Row(1, "b", "s") { Gates = open },
                new Row(1, "c", "s") { Mode = 1, Gates = open },
                new Row(1, "d", "s") { Mode = 2, Gates = open & ~0b11111_000u },
                new Row(1, "e", "s") { Mode = 2, Gates = open & ~0b11111_000u, WeekdaySkip = 0x1174 },
                new Row(1, "f", "s") { Mode = 2, Gates = 0b1111_11111_110 },
                new Row(1, "g", "s", [.. Enumerable.Repeat("-", 15)]) { Mode = 2, Gates = open },
                new Row(0xffff, "h", "s") { Mode = 2, Gates = open },
                new Row(1, "i", "s") { Mode = 2, Gates = open & ~0b11111_000u, WeekdaySkip = 0xffff, WeekdaySkipOff = 0x1186 }])))!;

        Assert.Equal([true, false, false, false, true, false, false, false, true], rows.Select(r => r.Spawns));
    }

    [Fact]
    public void AnythingButTheTableIsNull()
    {
        var bytes = Table((1, [new Row(2, "npc_001", "npc_QUEST_001_001", "talk01")]));
        var magic = (byte[])bytes.Clone();
        magic[0] = (byte)'X';

        Assert.Null(QuestNpcLayout.Parse(magic));
        Assert.Null(QuestNpcLayout.Parse(bytes.AsSpan(0, bytes.Length - 1)));
        Assert.Null(QuestNpcLayout.Parse([.. bytes, 0]));
    }

    [Fact]
    public void ATalkIsLinkedToTheFieldItsMapNamesAndARowWithNoneStaysUnlinked()
    {
        var rows = QuestNpcLayout.Parse(Table(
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
    // the mode at +0x0, the NpcID at +0x2, the map id at +0x4, the weekday skip pair's first flag at +0x14, flags from +0x1c, the NPC, script and message names at +0xec, +0x10c and +0x12c, 15 8-byte talk slots at +0x14c.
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
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0), (ushort)row.Mode);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(2), (ushort)row.NpcId);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0x14), (ushort)row.WeekdaySkip);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0x16), (ushort)row.WeekdaySkipOff);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), (ushort)row.Map);
                for (var f = 0; f < row.Flags.Length; f++)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0x1c + (2 * f)), (ushort)row.Flags[f]);
                }
                if (row.Gates is { } gates)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(0xc), gates);
                }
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
