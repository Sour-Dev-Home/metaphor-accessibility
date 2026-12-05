using Metaphor.TrailMap;

namespace Metaphor.Core.Tests.TrailMap;

/// <summary>The trail map tool (#1586): a Debug trail's lines become the map-link graph and each map's points and
/// events. Made-up maps, fields and positions only.</summary>
[Trait("Category", "Unit")]
public sealed class TrailMapTests
{
    private static readonly string[] Session =
    [
        """{"ms":1000,"why":"start","map":null,"field":null,"row":null,"flag":null,"dungeonFlags":null,"x":null,"y":null,"z":null}""",
        """{"ms":1100,"why":"move","map":3,"field":"A1","row":1,"flag":"0x1166","dungeonFlags":"","x":10,"y":0,"z":20}""",
        """{"ms":1200,"why":"move","map":3,"field":"A1","row":1,"flag":"0x1166","dungeonFlags":"","x":40,"y":0,"z":60}""",
        """{"ms":1300,"why":"pickup","what":"Medicine","age":0,"data":{"from":"field"},"map":3,"field":"A1","row":1,"flag":"0x1166","dungeonFlags":"","x":40,"y":0,"z":60}""",
        """{"ms":1400,"why":"map","data":{"from":"3","exit":"40,0,60"},"map":5,"field":"B2","row":1,"flag":"0x1166","dungeonFlags":"","x":-5,"y":1,"z":7}""",
        """{"ms":1500,"why":"battle","what":"ambush","age":0,"data":{"wipe":"910"},"map":5,"field":"B2","row":1,"flag":"0x1166","dungeonFlags":"","x":-5,"y":1,"z":7}""",
        """{"ms":1600,"why":"map","data":{"from":"5","exit":"-5,1,7"},"map":3,"field":"A1","row":1,"flag":"0x1166","dungeonFlags":"","x":40,"y":0,"z":61}""",
        """{"ms":1700,"why":"map","data":{"from":"3","exit":"40,0,61"},"map":5,"field":"B2","row":1,"flag":"0x1166","dungeonFlags":"","x":-5,"y":1,"z":8}""",
        "{\"ms\":1800,\"why\":\"f7\",\"map\":5",
    ];

    [Fact]
    public void EachPairOfMapsCrossedIsOneLinkWithItsExitArrivalAndCount()
    {
        var links = TrailReport.Links(TrailLine.Parse(Session));

        Assert.Equal(
            [new MapLink(3, 5, "40, 0, 60", "-5, 1, 7", 2), new MapLink(5, 3, "-5, 1, 7", "40, 0, 61", 1)], links);
    }

    [Fact]
    public void ALineCutShortIsSkipped() => Assert.Equal(8, TrailLine.Parse(Session).Count);

    [Fact]
    public void OnlyAMapLineCrosses()
    {
        string[] lines =
        [
            """{"ms":1,"why":"move","map":3,"x":1,"y":0,"z":1}""",
            """{"ms":2,"why":"flags","map":5,"x":9,"y":0,"z":9}""",
            """{"ms":3,"why":"map","data":{"from":"3","exit":"1,0,2"},"map":5,"x":9,"y":0,"z":9}""",
        ];

        Assert.Equal([new MapLink(3, 5, "1, 0, 2", "9, 0, 9", 1)], TrailReport.Links(TrailLine.Parse(lines)));
    }

    [Fact]
    public void NoLinkIsDrawnAcrossTwoRuns()
    {
        string[] runs =
        [
            """{"ms":1,"why":"move","map":3,"x":1,"y":0,"z":1}""",
            """{"ms":2,"why":"start","map":null}""",
            """{"ms":3,"why":"map","map":5,"x":1,"y":0,"z":1}""",
        ];

        Assert.Empty(TrailReport.Links(TrailLine.Parse(runs)));
    }

    [Fact]
    public void EachMapListsItsPointsAndEveryEventButAMove()
    {
        var map = TrailReport.Write(TrailLine.Parse(Session));

        Assert.Contains("| Map 3 (A1) | Map 5 (B2) | 40, 0, 60 | -5, 1, 7 | 2 |", map, StringComparison.Ordinal);
        Assert.Contains("## Map 3 (A1)", map, StringComparison.Ordinal);
        Assert.Contains("4 points; x 10 to 40, z 20 to 61.", map, StringComparison.Ordinal);
        Assert.Contains("| 1.3 | pickup | Medicine | from=field | 1, 0x1166 | 40, 0, 60 |", map, StringComparison.Ordinal);
        Assert.Contains("| 1.5 | battle | ambush | wipe=910 | 1, 0x1166 | -5, 1, 7 |", map, StringComparison.Ordinal);
        Assert.DoesNotContain("| move |", map, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandWritesTheMapToTheGivenFile()
    {
        var folder = Directory.CreateTempSubdirectory("trail-map-").FullName;
        try
        {
            var trail = Path.Combine(folder, "trail.txt");
            File.WriteAllLines(trail, Session);
            var target = Path.Combine(folder, "map.md");
            var output = new StringWriter();

            var code = TrailCommand.Run([trail, "--out", target], output, new StringWriter());

            Assert.Equal(0, code);
            Assert.StartsWith("# Trail map", File.ReadAllText(target), StringComparison.Ordinal);
            Assert.Equal("wrote map.md", output.ToString().Trim());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AMissingFileIsAUsageErrorNamingOnlyTheFile()
    {
        var error = new StringWriter();

        var code = TrailCommand.Run([Path.Combine("nowhere", "trail.txt")], new StringWriter(), error);

        Assert.Equal(2, code);
        Assert.Equal("no file named trail.txt there", error.ToString().Trim());
    }
}
