using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The sweep's map table over made-up maps (#2349). Every map has the same ground: a floor of 20-unit cells
/// whose rows 8 to 12 are wall, so a south part (z below 160) and a north part (z from 260) no link joins. Each map
/// arrives first in the south and has one way on in the north, at z 350; what else the map holds decides whether it is
/// reached.</summary>
[Trait("Category", "Unit")]
public sealed class SweepMapReachTests
{
    private const string South = "[160, 0, 50]";
    private const string North = "[160, 0, 300]";
    private const string WayOn = """{"name": "way_on", "at": [160, 0, 350], "to": {"map": 1, "position": 0, "at": [160, 0, 50]}}""";

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void AWayOnIsReachedFromAReachedEntryAMoveALandingAGapOrALoadButNotOtherwise(int kind)
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-sweep-maps-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "index.json"), "{\"maps\": [" + string.Join(", ", Enumerable.Range(1, 8).Select(map =>
                $$"""{"map": {{map}}, "field": "f_000{{map}}_001", "status": "parsed", "reasons": []}""")) + "]}");
            // Map 1: two doors from its south part, into map 2's north part and into map 7.
            Field(folder, 1, """
                "doors": [{"name": "into_two", "at": [160, 0, 100], "to": {"map": 2, "position": 1, "at": [160, 0, 300]}},
                          {"name": "into_seven", "at": [100, 0, 100], "to": {"map": 7, "position": 0, "at": [160, 0, 50]}}]
                """);
            Field(folder, 2, "\"doors\": [" + WayOn + "]");
            // Map 3: a volume by the south arrival moves the player to arrival 1, in the north.
            Field(folder, 3, """
                "volumes": [{"name": "mover", "at": [160, 0, 60], "size": [100, 100, 100], "moves": 1, "to": null}],
                "doors": [
                """ + WayOn + "]");
            // Map 4: a crossable gap joins the parts.
            Field(folder, 4, """
                "gaps": [{"from": 0, "to": 1, "start": [160, 0, 150], "end": [160, 0, 270], "crossable": true}],
                "doors": [
                """ + WayOn + "]");
            // Map 5: an action spot lands the player in the north; a jump on entry (kind 6, #2387) as well as one up.
            Field(folder, 5, $$"""
                "crossings": [{"name": "up", "at": [160, 0, 100], "size": [100, 100, 100], "turn": 0, "land": [160, 0, 300],
                  "kind": {{kind}}, "flag": null}],
                "doors": [
                """ + WayOn + "]");
            // Map 6: nothing joins the parts.
            Field(folder, 6, "\"doors\": [" + WayOn + "]");
            // Map 7: its entry script loads map 8's arrival 1, in the north.
            Field(folder, 7, "\"doors\": []");
            Field(folder, 8, "\"doors\": [" + WayOn + "]");
            var bytes = Nav();
            var world = FieldFilesWorld.Load(folder, (_, _) => new WalkGraph(NavMeshFile.Parse(bytes)!));
            StoryTriggerRecord load = new("f_0007_001", "entry", "post_fadein_init", [0x2e04], [], [], Loads: [new MapCall(8, 1)]);
            var walks = new RealWalks(RealMapsTests.DataFolder(), world, archive: null, [load]);

            var maps = Sweep.Maps(walks);

            Assert.Equal(
                [(1, 2, 2), (2, 1, 1), (3, 1, 1), (4, 1, 1), (5, 1, 1), (6, 1, 0), (7, 0, 0), (8, 1, 1)],
                maps.Select(map => (map.Map, map.Ways, map.Reached)));
            Assert.Equal([("way_on", WayCauses.UnusedArrival)], maps.Single(map => map.Map == 6).Causes);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AKeptFloodAnswersAsTheSearchDoes()
    {
        var bytes = Nav();
        var map = new WorldMap(1, "test", 0, 0, [], [], Surface: new NavSurface(() => new WalkGraph(NavMeshFile.Parse(bytes)!), null));
        var flood = new FloodReach();
        (float X, float Z)[] targets = [(160, 100), (300, 20), (160, 350), (100, 390), (160, 210)];

        foreach (var (x, z) in targets)
        {
            Assert.Equal(RealWalks.Reaches(map, 160, 0, 50, x, 0, z), flood.Reaches(map, 160, 0, 50, x, 0, z));
            Assert.Equal(RealWalks.Reaches(map, 160, 0, 300, x, 0, z), flood.Reaches(map, 160, 0, 300, x, 0, z));
        }
        Assert.True(flood.Reaches(map, 160, 0, 50, 160, 0, 100));
        Assert.False(flood.Reaches(map, 160, 0, 50, 160, 0, 350));
    }

    private static void Field(string folder, int map, string things) =>
        File.WriteAllText(Path.Combine(folder, $"f_000{map}_001.json"), $$"""
            {"format": 2, "fields": [{"field": "f_000{{map}}_001", "maps": [{{map}}], {{things}},
              "arrivals": [{"index": 0, "at": {{South}}}, {"index": 1, "at": {{North}}}]}]}
            """);

    private static byte[] Nav()
    {
        var layer = NavBytes.Layer.Open(0, 0, 16, 20);
        for (var y = 8; y <= 12; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                layer = layer.Blocked(x, y);
            }
        }
        return NavBytes.File([layer.Entry()], cellSize: 20, tileCells: 16, climb: 50);
    }
}
