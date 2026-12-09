using Metaphor.TrailMap;

namespace Metaphor.Core.Tests.TrailMap;

/// <summary>The trail map tool's <c>verify</c> report (#1619 item 7): the session probes' <c>area</c> snapshots against
/// <c>data/fields/*.json</c>, and the polled BGM cues against the cue table. Made-up maps, ids, spots and cues.</summary>
[Trait("Category", "Unit")]
public sealed class FieldVerifyTests
{
    private const string Geometry = """
        {"build": "test", "fields": [
          {"field": "f_test_001", "maps": [7], "areas": [{"id": 0}],
           "doors": [{"id": 1, "name": "door_0001"}, {"id": 4, "name": "door_0004"}, {"id": 9, "name": "door_0009"}],
           "chests": [{"at": [100.0, 0.0, 100.0]}, {"at": [5000.0, 0.0, 5000.0]}]},
          {"field": "f_test_002", "maps": [8], "doors": []}
        ]}
        """;

    private static FieldData Data()
    {
        var data = new FieldData();
        data.Add(Geometry);
        return data;
    }

    private static string Area(int map, string data) =>
        $$$"""{"ms":1000,"why":"area","what":"{{{map}}}","map":{{{map}}},"x":0,"y":0,"z":0,"data":{{{{data}}}}}""";

    private static string Bgm(string cue, string playerCue) =>
        $$$"""{"ms":2000,"why":"bgm","what":"{{{cue}}}","map":7,"x":0,"y":0,"z":0,"data":{"playerCue":"{{{playerCue}}}"}}""";

    [Fact]
    public void DoorsMatchByIdAndChestsBySpot()
    {
        var area = TrailLine.Parse([Area(7,
            "\"units\":\"5\",\"door\":\"door-1@0,0,0;door-4@9,9,9;door-12@1,1,1\"," +
            "\"chest\":\"chest-3@150,0,120;chest-5@900,0,900\",\"chestMore\":\"2\"")])[0];

        var checks = FieldVerify.Check(area, 7, Data());

        Assert.Equal(new KindCheck("door", 3, 3, 2, 1, 1, 0), checks.Single(check => check.Kind == "door"));
        Assert.Equal(new KindCheck("chest", 4, 2, 1, 1, 1, 2), checks.Single(check => check.Kind == "chest"));
    }

    [Fact]
    public void AKindTheDataDoesNotListIsSaidAsNoList()
    {
        var area = TrailLine.Parse([Area(7, "\"units\":\"1\",\"person\":\"npc-2-17@0,0,0\"")])[0];

        var person = FieldVerify.Check(area, 7, Data()).Single(check => check.Kind == "person");

        Assert.Equal(-1, person.Data);
    }

    [Fact]
    public void TheReportTakesEachMapsLastSnapshotAndSaysWhichHaveNoData()
    {
        var report = FieldVerify.Write(TrailLine.Parse([
            Area(7, "\"units\":\"0\""),
            Area(7, "\"units\":\"1\",\"door\":\"door-9@0,0,0\""),
            Area(30, "\"units\":\"0\""),
        ]), Data(), null);

        Assert.Contains("2 maps snapped, 1 with data.", report, StringComparison.Ordinal);
        Assert.Contains("## Map 7 (f_test_001)", report, StringComparison.Ordinal);
        Assert.Contains("| door | 1 | 3 | 1 | 2 | 0 |", report, StringComparison.Ordinal);
        Assert.Contains("| chest | 0 | 2 | 0 | 2 | 0 |", report, StringComparison.Ordinal);
        Assert.Contains("## Map 30\n\nNo data for this map.", report.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void EachCueHeardIsCheckedAgainstTheTableAndItsPlayerCue()
    {
        var cueIds = FieldData.CueIds(["cue_id,cue_name", "1012,field_01", "1040,town"]);

        var report = FieldVerify.Write(
            TrailLine.Parse([Bgm("1012", "1012"), Bgm("1012", "0"), Bgm("77", "77")]), Data(), cueIds);

        Assert.Contains("1 of 2 cues heard are ids in the cue table.", report, StringComparison.Ordinal);
        Assert.Contains("| 1012 | 2 | yes | 1 of 2 |", report, StringComparison.Ordinal);
        Assert.Contains("| 77 | 1 | no | 1 of 1 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingFieldsFolderOrCueTableIsAnError()
    {
        var folder = Directory.CreateTempSubdirectory("verify-");
        try
        {
            var trail = Path.Combine(folder.FullName, "trail.txt");
            File.WriteAllLines(trail, [Area(8, "\"units\":\"0\"")]);
            using var output = new StringWriter();
            using var error = new StringWriter();

            Assert.Equal(2, TrailCommand.Run(
                ["verify", trail, "--fields", Path.Combine(folder.FullName, "none")], output, error));
            Assert.Equal(2, TrailCommand.Run(
                ["verify", trail, "--fields", folder.FullName, "--cues", Path.Combine(folder.FullName, "none.csv")],
                output, error));
            Assert.Equal(0, TrailCommand.Run(["verify", trail, "--fields", folder.FullName], output, error));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheCommandWritesTheReportFromAFieldsFolder()
    {
        var folder = Directory.CreateTempSubdirectory("verify-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "geometry.json"), Geometry);
            var trail = Path.Combine(folder.FullName, "trail.txt");
            File.WriteAllLines(trail, [Area(8, "\"units\":\"0\"")]);
            using var output = new StringWriter();
            using var error = new StringWriter();

            var code = TrailCommand.Run(["verify", trail, "--fields", folder.FullName], output, error);

            Assert.Equal(0, code);
            Assert.Contains("## Map 8 (f_test_002)", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    // The world model keeps a file per field in data/fields/maps/ (#1869), beside an index with no fields list.
    public void TheFieldsFolderIncludesItsSubfolders()
    {
        var folder = Directory.CreateTempSubdirectory("verify-");
        try
        {
            var maps = folder.CreateSubdirectory("maps");
            File.WriteAllText(Path.Combine(maps.FullName, "f_test_002.json"), Geometry);
            File.WriteAllText(Path.Combine(maps.FullName, "index.json"), """{"format": 1, "maps": []}""");

            Assert.Equal(["f_test_002"], FieldData.Load(folder.FullName).FieldsOf(8));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
