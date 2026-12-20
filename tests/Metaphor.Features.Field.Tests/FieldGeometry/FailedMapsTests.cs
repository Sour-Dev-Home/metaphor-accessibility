using System.Buffers.Binary;
using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The maps with no field file and what loads them (#2202, docs/findings/world-model-failed-maps-static.md).
/// Made-up ids and bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class FailedMapsTests
{
    private const string Index = """
        {"maps": [
          {"map": 0, "field": null, "status": "failed", "reasons": ["MapData.bin names no field"]},
          {"map": 1, "field": "f_0001_001", "status": "parsed", "reasons": []},
          {"map": 2, "field": "f_0017_001", "status": "scene-stage", "reasons": ["no .NAV or layout files, only a scene .layout"]},
          {"map": 3, "field": "f_1041_001", "status": "failed", "reasons": ["no files"]},
          {"map": 4, "field": "f_0050_004", "status": "scene-stage", "reasons": ["no .NAV or layout files, only a scene .layout"]},
          {"map": 5, "field": "f_0050_005", "status": "partial", "reasons": ["no .NAV"]}
        ]}
        """;

    private static MapCaller Caller(string kind, params int[] chapters) => new(kind, "x", null, chapters);

    [Fact]
    public void OnlyMapsWithNoFieldFileAreListedEachWithItsCallers()
    {
        var maps = FailedMaps.Build(Index,
        [
            (null, "f_0017_001", new MapCaller(FailedMaps.EventStage, "e02_005_001", null, [2])),
            (3, null, new MapCaller(FailedMaps.Travel, "data/travel/martyra.json", "camp by Martyra_Stop_yaei1", [])),
            (4, null, new MapCaller(FailedMaps.Quest, "quest 17", null, [4])),
            (1, null, new MapCaller(FailedMaps.ScriptLoad, "a.cnut", "c002 calls Func_CallField_MapID", [])),
        ]);

        Assert.Equal([0, 2, 3, 4], maps.Select(m => m.Map));
        Assert.Equal([FailedMaps.NeverLoaded, FailedMaps.CutsceneStage, FailedMaps.Walkable, FailedMaps.Unknown],
            maps.Select(m => m.Use));
        Assert.Equal("scene-stage", maps[1].Status);
        Assert.Equal([2], maps[1].Chapters);
        Assert.Equal("no files", maps[2].Reason);
    }

    [Fact]
    public void AScriptLoadOrATravelPointMakesAMapWalkableWhateverElseNamesIt()
    {
        Assert.Equal(FailedMaps.Walkable, FailedMaps.UseOf([Caller(FailedMaps.EventStage), Caller(FailedMaps.ScriptLoad)]));
        Assert.Equal(FailedMaps.Walkable, FailedMaps.UseOf([Caller(FailedMaps.Person), Caller(FailedMaps.Travel)]));
        Assert.Equal(FailedMaps.CutsceneStage, FailedMaps.UseOf([Caller(FailedMaps.EventStage), Caller(FailedMaps.EventStage)]));
        Assert.Equal(FailedMaps.Unknown, FailedMaps.UseOf([Caller(FailedMaps.EventStage), Caller(FailedMaps.Person)]));
        Assert.Equal(FailedMaps.NeverLoaded, FailedMaps.UseOf([]));
    }

    [Fact]
    public void OnlyAConstantMapLoadIsACaller()
    {
        var callers = FailedMaps.Loads([("s.cnut", new MapLoad("c002", "Func_CallField_MapID", 3, 0)),
            ("s.cnut", new MapLoad("travel", "ARRIVE_VILLAGE", null, null))]).ToList();

        var (map, _, caller) = Assert.Single(callers);
        Assert.Equal(3, map);
        Assert.Equal("c002 calls Func_CallField_MapID", caller.Detail);
    }

    [Fact]
    public void QuestsTravelAndPeopleNameTheirMapsAndFields()
    {
        var quests = FailedMaps.QuestNames("""
            {"quests": [{"id": 17, "kind": "quest", "chapter": 4, "giver": {"people": [{"map": 4, "field": "f_0050_004"}]},
              "target": {"map": 4, "field": "f_0050_004", "sites": [{"field": "f_1041_001"}]}}]}
            """).ToList();
        var travel = FailedMaps.TravelPoints("data/travel/martyra.json", """
            {"destinations": [{"id": 1, "map": 3, "name": "SPOT_14", "script": "Martyra_Stop_yaei1"}, {"id": 2, "map": null}]}
            """).ToList();
        var people = FailedMaps.People("""{"people": [{"field": "f_0017_001", "name": "npc_1", "chapters": [1, 2]}]}""").ToList();

        Assert.Equal([(4, null), (null, "f_0050_004"), (null, "f_1041_001")], quests.Select(q => (q.Map, q.Field)));
        Assert.All(quests, q => Assert.Equal([4], q.Caller.Chapters));
        Assert.Equal("SPOT_14 by Martyra_Stop_yaei1", Assert.Single(travel).Caller.Detail);
        Assert.Equal([1, 2], Assert.Single(people).Caller.Chapters);
    }

    // data/travel/fast-travel.json (#2195) holds points, not destinations: it names no travel map point.
    [Fact]
    public void ATravelFileWithNoDestinationsHasNoTravelPoints()
    {
        Assert.Empty(FailedMaps.TravelPoints("data/travel/fast-travel.json", """{"points": [{"id": 0, "map": 2}]}"""));
    }

    // An event timeline with two 0x30-byte objects at 0x40: a character (type 0x01000101) and the field f_0017_001
    // (type 3).
    private static byte[] Evt()
    {
        var evt = new byte[0x40 + (2 * 0x30)];
        "EVT\0"u8.CopyTo(evt);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x30), 2);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x34), 0x40);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x38), 0x30);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x44), 0x01000101);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x70 + 0x04), 3);
        BinaryPrimitives.WriteInt32LittleEndian(evt.AsSpan(0x70 + 0x10), 17);
        BinaryPrimitives.WriteInt16LittleEndian(evt.AsSpan(0x70 + 0x16), 1);
        return evt;
    }

    [Fact]
    public void AnEventTimelinesFieldObjectsAreItsStages()
    {
        var evt = Evt();

        Assert.Equal(["f_0017_001"], FailedMapsRun.StageFields(evt));
        Assert.Empty(FailedMapsRun.StageFields(evt.AsSpan(0, 0x50)));
        Assert.Empty(FailedMapsRun.StageFields(new byte[0x40]));
    }

    [Fact]
    public void TheFileCountsEachUseInAllAndByChapter()
    {
        var json = FailedMaps.Write(FailedMaps.Build(Index,
            [(null, "f_0017_001", new MapCaller(FailedMaps.EventStage, "e02_005_001", null, [2]))]));

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("uses").GetProperty(FailedMaps.CutsceneStage).GetInt32());
        Assert.Equal(3, root.GetProperty("uses").GetProperty(FailedMaps.NeverLoaded).GetInt32());
        var chapter = Assert.Single(root.GetProperty("chapters").EnumerateArray());
        Assert.Equal(2, chapter.GetProperty("chapter").GetInt32());
        Assert.Equal(3, root.GetProperty("noChapter").GetProperty(FailedMaps.NeverLoaded).GetInt32());
        Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
    }

    [Fact]
    public void TheGuidanceReportFlagsEveryWalkableMapWithItsLoaders()
    {
        var json = FailedMaps.Write(FailedMaps.Build(Index,
        [
            (3, null, new MapCaller(FailedMaps.Travel, "data/travel/martyra.json", "SPOT_14 by Martyra_Stop_yaei1", [])),
            (4, null, new MapCaller(FailedMaps.ScriptLoad, "init/fini_0050_004.cnut", "post_fadein_init calls Func_CallField_MapID", [])),
            (4, null, new MapCaller(FailedMaps.Quest, "quest 17", null, [4])),
        ]));

        var lines = GuidanceReport.Build(new(new Dictionary<string, string>(), """{"waypoints": []}""", """{"chapters": []}""",
            null, null, FailedMaps: json));

        Assert.Equal(
        [
            "walkable-no-file f_1041_001: failed, loaded as a field by data/travel/martyra.json SPOT_14 by Martyra_Stop_yaei1",
            "walkable-no-file f_0050_004: scene-stage, loaded as a field by init/fini_0050_004.cnut post_fadein_init calls Func_CallField_MapID",
        ], lines.Select(l => l.ToString()));
        Assert.Equal([null, 4], lines.Select(l => l.Chapter));
        Assert.Contains(GuidanceReport.WalkableNoFile, GuidanceReport.Checks);
        Assert.Empty(GuidanceReport.Build(new(new Dictionary<string, string>(), """{"waypoints": []}""", """{"chapters": []}""",
            null, null)));
    }

    [Fact]
    public void TheRunReadsScriptsEventsSceneChaptersAndTravelThenChecksTheFile()
    {
        var root = Directory.CreateTempSubdirectory("failed-maps-");
        try
        {
            void Put(string path, string text)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root.FullName, path))!);
                File.WriteAllText(Path.Combine(root.FullName, path), text);
            }
            Put("data/fields/maps/index.json", Index);
            Put(FailedMapsRun.SceneListPath, """{"scenes": [{"scene": "e02_005_001", "chapter": 2}]}""");
            // The same point twice is one caller; the travel index is no region.
            Put("data/travel/martyra.json", """
                {"destinations": [{"id": 1, "map": 3, "name": "SPOT_14", "script": "Stop_yaei1"},
                  {"id": 1, "map": 3, "name": "SPOT_14", "script": "Stop_yaei1"}]}
                """);
            Put("data/travel/index.json", """{"destinations": [{"id": 9, "map": 4, "name": "x", "script": "y"}]}""");
            var files = new Dictionary<string, byte[]>
            {
                ["COMMON/event/e02_005_001.EVT"] = Evt(),
                ["COMMON/field/a.cnut"] = SquirrelMapCallsTests.Script(new("main", [], [], SquirrelMapCallsTests.Exit("c002", 4, 0))),
                ["DE/ui/script/b.cnut"] = SquirrelMapCallsTests.Script(new("main", [], [], SquirrelMapCallsTests.Exit("c003", 0, 0))),
            };
            int Run(params string[] args) => FailedMapsRun.Run(args, files.GetValueOrDefault, files.Keys, root.FullName,
                TextWriter.Null, TextWriter.Null);

            Assert.Equal(0, Run());
            using (var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName, FailedMaps.DataPath))))
            {
                var maps = document.RootElement.GetProperty("maps").EnumerateArray().ToDictionary(m => m.GetProperty("map").GetInt32());
                Assert.Equal(FailedMaps.NeverLoaded, maps[0].GetProperty("use").GetString());
                Assert.Equal(2, maps[2].GetProperty("chapters")[0].GetInt32());
                Assert.Equal(1, maps[3].GetProperty("callers").GetArrayLength());
                Assert.Equal("COMMON/field/a.cnut", maps[4].GetProperty("callers")[0].GetProperty("source").GetString());
            }
            Assert.Equal(0, Run("--check"));
            File.AppendAllText(Path.Combine(root.FullName, FailedMaps.DataPath), " ");
            Assert.Equal(1, Run("--check"));
            Assert.Equal(2, Run("--later"));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
