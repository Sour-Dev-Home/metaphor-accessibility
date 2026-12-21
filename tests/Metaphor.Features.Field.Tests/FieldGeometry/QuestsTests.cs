using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Battle;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Quests and bounties (#2194, docs/findings/quests-and-bounties-static.md): the quest and bounty tables, what a
/// quest asks, the fields' script sites, the joins and the committed file. Made-up tables, scripts and world model
/// entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class QuestsTests
{
    private const string Fini = "COMMON/field/source/script/init/fini_0184_002.cnut";
    private const string Door = "COMMON/field/source/script/door/door_0184_002.cnut";
    private const string TravelMap = "COMMON/field/source/script/init/fini_0030_001.cnut";

    private const string World = """
        {"field": "f_0184_002", "doors": [{"name": "door_0003", "at": [1, 2, 3]}],
         "objects": [{"kind": "npc", "name": "npc_0184_002_A_01", "at": [4, 5, 6]}, {"kind": "npc", "name": "npc_other", "at": [0, 0, 0]}]}
        """;

    // A QUEST row: the giver at +0x0 and +0x2, the type at +0x6, the deadline at +0xc and +0xe, the destination at
    // +0x14, the number at +0x1a, the count at +0x1e, money at +0x20, targets at +0x30 with counts at +0x34, the needed
    // item at +0x38 with its count at +0x3c, rewards at +0x40 with byte counts at +0x44, the virtue at +0x48 and +0x4c.
    private sealed record Row(int Number)
    {
        public int? At { get; init; }

        public int Npc { get; init; } = 0xffff;
        public int Follower { get; init; } = 0xffff;
        public int Type { get; init; } = 3;
        public (int Month, int Day) Deadline { get; init; } = (0xffff, 0xffff);
        public int Map { get; init; } = 0xffff;
        public int Counted { get; init; }
        public uint Money { get; init; }
        public (int Id, int Count)[] Targets { get; init; } = [];
        public (int Id, int Count)? Needs { get; init; }
        public (int Id, int Count)[] Rewards { get; init; } = [];
        public (int Type, int Points)? Virtue { get; init; }
    }

    private static byte[] QuestBytes(params Row[] rows)
    {
        // Each row at its own number (or At), the rows between left zero, so they carry no quest.
        var count = rows.Max(r => r.At ?? r.Number) + 1;
        var bytes = new byte[0x10 + (count * 0xe0)];
        Encoding.ASCII.GetBytes("QUEST").CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), count);
        foreach (var r in rows)
        {
            var start = 0x10 + ((r.At ?? r.Number) * 0xe0);
            bytes.AsSpan(start, 0x60).Fill(0xff);
            void U16(int at, int value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(start + at), (ushort)value);
            U16(0x0, r.Npc);
            U16(0x2, r.Follower);
            U16(0x6, r.Type);
            U16(0xc, r.Deadline.Month);
            U16(0xe, r.Deadline.Day);
            U16(0x14, r.Map);
            U16(0x1a, r.Number);
            U16(0x1e, r.Counted);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(start + 0x20), r.Money);
            for (var t = 0; t < r.Targets.Length; t++)
            {
                U16(0x30 + (2 * t), r.Targets[t].Id);
                U16(0x34 + (2 * t), r.Targets[t].Count);
            }
            if (r.Needs is { } n)
            {
                U16(0x38, n.Id);
                U16(0x3c, n.Count);
            }
            for (var t = 0; t < r.Rewards.Length; t++)
            {
                U16(0x40 + (2 * t), r.Rewards[t].Id);
                U16(0x44 + (2 * t), 0xff00 | r.Rewards[t].Count);
            }
            if (r.Virtue is { } v)
            {
                U16(0x48, v.Type);
                U16(0x4c, v.Points);
            }
        }
        return bytes;
    }

    // BOUNTYC, the count at +0x8, 0x40-byte rows from +0x10: the quest and the listing flag.
    private static byte[] CounterBytes(params (int Quest, int Flag)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * 0x40)];
        Encoding.ASCII.GetBytes("BOUNTYC").CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), rows.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10 + (i * 0x40)), (ushort)rows[i].Quest);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x12 + (i * 0x40)), (ushort)rows[i].Flag);
        }
        return bytes;
    }

    [Fact]
    public void TheQuestTableGivesEachDefinedQuestsFieldsAndSkipsTheRest()
    {
        var bytes = QuestBytes(new Row(0), new Row(1)
        {
            Npc = 344,
            Type = 4,
            Deadline = (7, 30),
            Map = 314,
            Money = 60000,
            Targets = [(0x149, 1)],
            Needs = (0x5029, 2),
            Rewards = [(0x419a, 3), (0x10, 1)],
            Virtue = (2, 10),
            Counted = 5,
        }, new Row(98) { At = 2, Map = 0 }, new Row(3) { Follower = 9, Map = 0 });

        var quests = QuestTable.Parse(bytes)!;

        // Row 2 carries another quest's number and row 0 is the placeholder: neither is a quest.
        Assert.Equal([1, 3], quests.Select(q => q.Id));
        var q = quests[0];
        Assert.Equal((344, (int?)null, 4, 7, 30, 314, 60000L), (q.Npc, q.Follower, q.Type, q.Month, q.Day, q.Map, q.Money));
        Assert.Equal([new QuestItem(0x149, 1)], q.Targets);
        Assert.Equal(new QuestItem(0x5029, 2), q.Needs);
        Assert.Equal([new QuestItem(0x419a, 3), new QuestItem(0x10, 1)], q.Rewards);
        Assert.Equal((2, 10, 5), (q.Virtue, q.VirtuePoints, q.Counted));
        Assert.Equal((null, 9, null, null), (quests[1].Npc, quests[1].Follower, quests[1].Map, quests[1].Needs));
        Assert.Null(QuestTable.Parse(bytes.AsSpan(0, 0x20)));
        Assert.Null(QuestTable.Parse([.. "QUESX"u8, .. bytes.AsSpan(5)]));
    }

    [Fact]
    public void TheBountyCounterGivesItsFilledRowsWithTheirFlags()
    {
        var rows = BountyCounterTable.Parse(CounterBytes((0xffff, 0xffff), (10, 0x1185), (12, 0xffff)))!;

        Assert.Equal([new BountyRow(1, 10, 0x1185), new BountyRow(2, 12, null)], rows);
        Assert.Null(BountyCounterTable.Parse("BOUNTYX\0\0\0\0\0\0\0\0\0"u8));
    }

    // 0x3c9a80: the type picks what a quest asks, with the count at +0x1e, the needed item and the targets.
    [Theory]
    [InlineData(0, 0, false, true, "defeat")]
    [InlineData(0, 0, false, false, "none")]
    [InlineData(1, 0, false, false, "item")]
    [InlineData(2, 3, true, false, "count")]
    [InlineData(2, 0, true, false, "item")]
    [InlineData(2, 0, false, true, "none")]
    [InlineData(4, 0, false, true, "defeat")]
    [InlineData(4, 0, false, false, "none")]
    [InlineData(3, 0, true, true, "item")]
    [InlineData(6, 0, true, false, "item")]
    [InlineData(6, 0, false, true, "defeat")]
    [InlineData(5, 0, true, true, "other")]
    public void TheObjectiveFollowsTheTypeCountNeededItemAndTargets(int type, int counted, bool item, bool target, string objective)
    {
        var record = new QuestRecord(1, null, null, type, null, null, null, null, 0, target ? [new QuestItem(0x149, 1)] : [],
            item ? new QuestItem(0x5001, 1) : null, [], null, null, counted);

        Assert.Equal(objective, Quests.Objective(record));
    }

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        [Fini] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("post_fadein_init", ("Quest_GetStatus", [14L]), ("BitOn", [0x32acL])),
            // A shared helper, the same name and quest calls in three scripts, names no place.
            DungeonMechanismsTests.Fn("quest_clear", ("Quest_GetStatus", [3L]))),
        [Door] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("door_0003", ("Quest_GetStatus", [14L]), ("Quest_SetState_ReadyToDebrief", [null])),
            DungeonMechanismsTests.Fn("quest_clear", ("Quest_GetStatus", [3L])),
            DungeonMechanismsTests.Fn("post_fadein_init", ("Quest_GetStatus", [15L]))),
        [TravelMap] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("Grand_GoTo_D3_Inner", ("Quest_GetStatus", [14L]), ("GetBagItem", [0x5036L])),
            DungeonMechanismsTests.Fn("quest_clear", ("Quest_GetStatus", [3L])),
            DungeonMechanismsTests.Fn("post_fadein_init", ("Quest_GetStatus", [16L]))),
        // A person's script is no field's.
        ["COMMON/field/source/script/npc/npc_QUEST_014_001.cnut"] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("talk01", ("Quest_GetStatus", [14L]))),
    };

    private static JsonElement? WorldOf(string field) =>
        field == "f_0184_002" ? JsonDocument.Parse(World).RootElement.Clone() : null;

    [Fact]
    public void SitesAreTheFieldScriptsCallsWithTheirPlacesAndNoSharedHelper()
    {
        var scripts = Scripts();

        var sites = QuestSites.Find(scripts.Keys, p => scripts.GetValueOrDefault(p), WorldOf);

        Assert.Equal(
            ["14 f_0030_001 init/fini_0030_001 Grand_GoTo_D3_Inner Quest_GetStatus -",
             "14 f_0184_002 door/door_0184_002 door_0003 Quest_GetStatus 1 2 3",
             "14 f_0184_002 init/fini_0184_002 post_fadein_init Quest_GetStatus -",
             "15 f_0184_002 door/door_0184_002 post_fadein_init Quest_GetStatus -",
             "16 f_0030_001 init/fini_0030_001 post_fadein_init Quest_GetStatus -"],
            sites.Select(s => $"{s.Quest} {s.Field} {s.Script} {s.Function} {s.Call} {(s.At is { } at ? FormattableString.Invariant($"{at.X} {at.Y} {at.Z}") : "-")}"));
    }

    private static QuestJoins Joins(Func<int, int?>? chapterOf = null) => new(
        map => map switch { 314 => "f_0184_001", 2 => "f_0184_002", 9 => "f_0099_001", _ => null },
        WorldOf, enemy => enemy == 0x149 ? [511] : [], chapterOf ?? (flag => flag switch { 0x11c7 => 8, 0x1174 => 2, _ => null }),
        [(new QuestTravel("grand", 8, "Grand_GoTo_D3"), 314, "f_0184_001"), (new QuestTravel("grand", 9, "Grand_Stop_x"), 314, "f_0184_001")]);

    [Fact]
    public void ABountyIsJoinedToItsCounterChapterTravelDestinationAndSites()
    {
        var scripts = Scripts();
        var sites = QuestSites.Find(scripts.Keys, p => scripts.GetValueOrDefault(p), WorldOf);
        var record = QuestTable.Parse(QuestBytes(new Row(0), new Row(14) { Npc = 344, Type = 4, Map = 314, Targets = [(0x149, 1)] }))!;

        var quest = Assert.Single(Quests.Build(record, [new BountyRow(6, 14, 0x11c7)], [], sites, Joins()));

        Assert.Equal(("bounty", "defeat", 8, "counter"), (quest.Kind, quest.Objective, quest.Chapter, quest.ChapterFrom));
        Assert.Equal(("f_0184_001", "proven"), (quest.Destination, quest.Proof));
        // Only the destination's GoTo script is a travel entry, not a stop on the same map.
        Assert.Equal([new QuestTravel("grand", 8, "Grand_GoTo_D3")], quest.Travel);
        var enemy = Assert.Single(quest.Enemies);
        Assert.Equal((0x149, 1), (enemy.Id, enemy.Count));
        Assert.Equal([511], enemy.Encounters);
        Assert.Equal("f_0184_001", Quests.TravelTo(quest.Sites.Single(s => s.Field == "f_0030_001"), Joins()));
        Assert.Null(Quests.TravelTo(quest.Sites.Single(s => s.Function == "door_0003"), Joins()));
    }

    [Fact]
    public void AGiverIsThePersonWithTheQuestsNpcIdAndOpensTheChapterByItsFlags()
    {
        QuestNpc[] people =
        [
            new(20, 2, "npc_0184_002_A_01", "npc_QUEST_020_001", ["talk01"], 28, 0x1d0b, 0x1d9d, [(0x1174, 0x117e)]),
            new(20, 9, "npc_away", "npc_QUEST_020_002", ["talk01"], 29, 0x11c7, null, []),
        ];
        QuestNpc[] unmatched =
        [
            new(22, 2, "npc_0184_002_A_01", "npc_QUEST_022_001", ["talk01"], 40, null, null, []),
            new(22, 9, "npc_away", "npc_QUEST_022_002", ["talk01"], 41, null, null, []),
            new(23, 2, "npc_0184_002_A_01", "npc_QUEST_023_001", ["talk01"], 50, null, null, []),
            new(23, 2, "npc_other", "npc_QUEST_023_002", ["talk01"], 51, null, null, []),
        ];
        var records = QuestTable.Parse(QuestBytes(new Row(0), new Row(20) { Npc = 28, Map = 0xffff },
            new Row(21) { Follower = 2 }, new Row(22) { Npc = 39 }, new Row(23) { Npc = 50 }))!;

        var quests = Quests.Build(records, [], [.. people, .. unmatched], [], Joins());

        var giver = quests[0].People.Single(p => p.Giver);
        Assert.Equal(("f_0184_002", "npc_0184_002_A_01"), (giver.Field, giver.Name));
        Assert.Equal([new Vector3(4, 5, 6)], giver.At);
        // The appear flag 0x1d0b starts no chapter, so the first hiding pair's flag gives it.
        Assert.Equal((0x1d0b, 0x1d9d, 2, "hidden"), (quests[0].Appears, quests[0].Leaves, quests[0].Chapter, quests[0].ChapterFrom));
        // A person away from the giver proves the target; with no site, person or destination it stays guessed.
        Assert.Equal(("proven", null), (quests[0].Proof, quests[0].Destination));
        Assert.Equal(("guessed", null, null), (quests[1].Proof, quests[1].Chapter, quests[1].ChapterFrom));
        // With no row for the giver's NpcID, no person tells the target from the giver's place.
        Assert.Equal("guessed", quests[2].Proof);
        // A person beside the giver, on the giver's field, is no place apart.
        Assert.Equal("guessed", quests[3].Proof);
        // A first pair with no "on" flag gives the chapter by its "off" flag.
        QuestNpc[] offOnly = [people[0] with { Appears = null, Hidden = [(null, 0x1186)] }];
        Assert.Equal((7, "hidden"), Quests.Build(records, [], offOnly, [], Joins(flag => flag == 0x1186 ? 7 : null)) is var built
            ? (built[0].Chapter, built[0].ChapterFrom) : default);
        var appears = Quests.Build(records, [], people, [], Joins(flag => flag == 0x1d0b ? 5 : null));
        Assert.Equal((5, "appears"), (appears[0].Chapter, appears[0].ChapterFrom));
    }

    [Fact]
    public void TheJsonCarriesTheBuildAndALinePerQuestWithItsTargetAndRewards()
    {
        var scripts = Scripts();
        var sites = QuestSites.Find(scripts.Keys, p => scripts.GetValueOrDefault(p), WorldOf);
        var records = QuestTable.Parse(QuestBytes(new Row(0), new Row(14)
        {
            Npc = 344,
            Type = 4,
            Map = 314,
            Money = 60000,
            Targets = [(0x149, 1)],
            Rewards = [(0x419a, 2)],
            Virtue = (0, 10),
            Deadline = (8, 12),
        }))!;

        var json = Quests.Write(Quests.Build(records, [new BountyRow(6, 14, 0x11c7)], [], sites, Joins()), Joins());

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
        Assert.Equal(Quests.Format, root.GetProperty("format").GetInt32());
        var quest = Assert.Single(root.GetProperty("quests").EnumerateArray());
        Assert.Equal("0x11c7", quest.GetProperty("opens").GetProperty("listedBy").GetString());
        Assert.Equal(12, quest.GetProperty("deadline").GetProperty("day").GetInt32());
        var target = quest.GetProperty("target");
        Assert.Equal("f_0184_001", target.GetProperty("field").GetString());
        Assert.Equal("f_0184_001", target.GetProperty("sites").EnumerateArray().Single(s => s.GetProperty("field").GetString() == "f_0030_001")
            .GetProperty("to").GetString());
        Assert.Equal(511, target.GetProperty("enemies")[0].GetProperty("encounters")[0].GetInt32());
        Assert.Equal("0x419a", quest.GetProperty("rewards").GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Equal(10, quest.GetProperty("rewards").GetProperty("virtue").GetProperty("points").GetInt32());
        Assert.EndsWith("]\n}\n", json, StringComparison.Ordinal);
    }

    [Fact]
    public void TheJsonWritesTheGiversHidingPairsAndWhetherTheTableCanSpawnThem()
    {
        QuestNpc[] people =
        [
            new(20, 2, "npc_a", "npc_QUEST_020_001", ["talk01"], 28, 0x1d0b, 0x1d9d, [(0x1174, 0x117e), (null, 0x1186)],
                ["asa"], "10000", "1000"),
            new(20, 2, "npc_b", "npc_QUEST_020_002", ["talk01"], 28, null, null, [], [], "00000", "0000", Spawns: false),
        ];
        var records = QuestTable.Parse(QuestBytes(new Row(0), new Row(20) { Npc = 28 }))!;

        var json = Quests.Write(Quests.Build(records, [], people, [], Joins()), Joins());

        using var doc = JsonDocument.Parse(json);
        // 0x55ce20 tests the appear and leave flags (0x55d300) and the hiding pairs, so neither is unverified (#2249).
        var unverified = doc.RootElement.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("appears", unverified);
        Assert.DoesNotContain("leaves", unverified);
        var quest = Assert.Single(doc.RootElement.GetProperty("quests").EnumerateArray());
        var hidden = quest.GetProperty("opens").GetProperty("hidden");
        Assert.Equal("[[\"0x1174\", \"0x117e\"], [null, \"0x1186\"]]", hidden.GetRawText());
        var givers = quest.GetProperty("giver").GetProperty("people").EnumerateArray().ToList();
        Assert.Equal([true, false], givers.Select(g => g.GetProperty("spawns").GetBoolean()));
    }

    [Fact]
    public void EachRowsStartingFlagGivesTheChapterHoldingTheRow()
    {
        var chapters = QuestsRun.Chapters(
            """{"chapters": [{"chapter": 1, "rows": [1, 2]}, {"chapter": 2, "rows": [3, 3]}]}""",
            """{"rows": [{"row": 1, "starts": "0x1166"}, {"row": 3, "starts": "0x1174"}, {"row": 9, "starts": "0x1200"}]}""");

        Assert.Equal(new Dictionary<int, int> { [0x1166] = 1, [0x1174] = 2 }, chapters);
    }

    [Fact]
    public void TheRunWritesTheFileAndTheCheckFindsItCurrentThenStale()
    {
        var root = Directory.CreateTempSubdirectory("quests-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "objectives"));
            Directory.CreateDirectory(Path.Combine(root, "data", "travel"));
            File.WriteAllText(Path.Combine(root, QuestsRun.ChaptersPath), """{"chapters": [{"chapter": 8, "rows": [62, 62]}]}""");
            File.WriteAllText(Path.Combine(root, QuestsRun.RowsPath), """{"rows": [{"row": 62, "starts": "0x11c7"}]}""");
            Directory.CreateDirectory(Path.Combine(root, "data", "people"));
            Directory.CreateDirectory(Path.Combine(root, "data", "fields"));
            // A clerk whose talk opens the bounty board (#2435).
            File.WriteAllText(Path.Combine(root, QuestsRun.PlacementsPath), """
                {"people": [{"field": "f_0184_001", "name": "clerk", "talkScript": "npc_BARRACK", "function": "talk01", "at": [1, 0, 2]}]}
                """);
            File.WriteAllText(Path.Combine(root, WorldCheckRun.ReleasedList), "f_0184_001\n");
            File.WriteAllText(Path.Combine(root, QuestsRun.TravelFolder, "grand.json"),
                """{"destinations": [{"id": 8, "map": 314, "field": "f_0184_001", "script": "Grand_GoTo_D3"}, {"id": 9, "map": -1}]}""");
            var files = new Dictionary<string, byte[]>
            {
                [QuestTable.Path] = QuestBytes(new Row(0), new Row(14) { Npc = 344, Type = 4, Map = 314 }),
                [BountyCounterTable.Path] = CounterBytes((14, 0x11c7)),
                [QuestNpcLayout.Path] = [.. "QNPCL"u8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
                [Metaphor.Core.Navigation.NavMapFiles.ArchivePath] = Maps(314, 184, 1),
                [EncounterTable.Path] = new byte[0x1c],
                [EnemyPlacementTable.Path] = [.. "ENMTBL"u8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
                [ChestTable.Path] = [.. "TBXTBL"u8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            };
            var scripts = Scripts();
            scripts["COMMON/field/source/script/npc/npc_BARRACK.cnut"] = DungeonMechanismsTests.Script(
                DungeonMechanismsTests.Fn("talk01", (QuestTurnIns.BoardCall, [])));
            byte[]? ReadFile(string p) => files.GetValueOrDefault(p) ?? scripts.GetValueOrDefault(p);
            var output = new StringWriter();
            var error = new StringWriter();

            Assert.Equal(0, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("1 quests, 1 bounties, 1 targets proven, 1 with a chapter", output.ToString(), StringComparison.Ordinal);
            // #2434, #2435: the floor ends, turn-ins and clerks follow the quests.
            using (var written = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, QuestsRun.DataPath))))
            {
                Assert.Equal(0, written.RootElement.GetProperty("floorEnds").GetArrayLength());
                Assert.Equal(System.Text.Json.JsonValueKind.Array, written.RootElement.GetProperty("turnIns").ValueKind);
                Assert.Equal("clerk", written.RootElement.GetProperty("clerks")[0].GetProperty("name").GetString());
            }
            Assert.Equal(0, QuestsRun.Run(["--check"], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("is current", output.ToString(), StringComparison.Ordinal);

            scripts.Remove(Door);
            scripts.Remove(Fini);
            scripts.Remove(TravelMap);
            Assert.Equal(1, QuestsRun.Run(["--check"], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("is stale", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(2, QuestsRun.Run(["--bogus"], ReadFile, scripts.Keys, root, output, error));
            // The placements, for the rides' boardings (#2440), are needed too.
            File.Delete(Path.Combine(root, QuestsRun.PlacementsPath));
            Assert.Equal(1, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            File.WriteAllText(Path.Combine(root, QuestsRun.PlacementsPath), """{"people": []}""");
            var chests = files[ChestTable.Path];
            files.Remove(ChestTable.Path);
            Assert.Equal(1, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            files[ChestTable.Path] = chests;
            var placements = files[EnemyPlacementTable.Path];
            files.Remove(EnemyPlacementTable.Path);
            Assert.Equal(1, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            files[EnemyPlacementTable.Path] = placements;
            files.Remove(QuestTable.Path);
            Assert.Equal(1, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            File.Delete(Path.Combine(root, QuestsRun.ChaptersPath));
            Assert.Equal(1, QuestsRun.Run([], ReadFile, scripts.Keys, root, output, error));
            Assert.Contains("are needed", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // MAPD, the row count at +0x8, 0x2c-byte rows from +0x10 with the field file numbers at +0x8 and +0xa.
    private static byte[] Maps(int map, int a, int b)
    {
        var bytes = new byte[0x10 + (0x2c * (map + 1))];
        bytes.AsSpan(0x10).Fill(0xff);
        Encoding.ASCII.GetBytes("MAPD").CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), map + 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10 + (0x2c * map) + 8), (ushort)a);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10 + (0x2c * map) + 0xa), (ushort)b);
        return bytes;
    }

    [Fact]
    public void TheCommandDispatchesQuestsAndNeedsAnArchive()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--quests", "base.cpk"], _ => null, TextWriter.Null, error));
        Assert.Equal(QuestsRun.Usage, error.ToString().Trim());
    }

    // The committed file is pinned to the world model's build; every bounty has a counter row and a chapter, every
    // quest's target is proven or guessed, and no game text is in it (names only where the world model has them).
    [Fact]
    public void TheCommittedFileIsOnTheWorldModelsBuildAndEveryBountyHasItsCounter()
    {
        var repo = Repository();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, QuestsRun.DataPath)));

        Assert.Equal(GeometryJson.Build, doc.RootElement.GetProperty("build").GetString());
        Assert.Equal(Quests.Format, doc.RootElement.GetProperty("format").GetInt32());
        var quests = doc.RootElement.GetProperty("quests").EnumerateArray().ToList();
        Assert.NotEmpty(quests);
        Assert.Equal(quests.Count, quests.Select(q => q.GetProperty("id").GetInt32()).Distinct().Count());
        Assert.All(quests.Where(q => q.GetProperty("kind").GetString() == "bounty"), q =>
        {
            Assert.Equal(JsonValueKind.Number, q.GetProperty("opens").GetProperty("counter").ValueKind);
            Assert.Equal(JsonValueKind.Number, q.GetProperty("chapter").ValueKind);
        });
        Assert.All(quests, q => Assert.True(q.GetProperty("target").GetProperty("proof").GetString() is "proven" or "guessed"));
    }

    private static string Repository()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Metaphor.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
