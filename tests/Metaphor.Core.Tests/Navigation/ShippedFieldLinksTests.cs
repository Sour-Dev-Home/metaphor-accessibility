using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The shipped field links read the same after the move from one chapter file to a file per field (#1869):
/// every chapter 1 map's gaps, map ids and doors, as the mod reads them, hash to the value the chapter file gave. Chapter
/// 2 (#2186) adds the cathedral dungeon's floors on its path, among maps 156 to 176 (<c>f_0153_001</c> to
/// <c>_021</c>). Chapter 3 (#2229) adds the town of its second half, its tavern and the runner's two maps. Chapter 4
/// (#2230) adds the road to the waterway, the sandworm's floors on its path and the waterway's first two. Chapter 5
/// (#2231) adds the waterway's floors past them. Chapter 6 (#2232) adds Brilhaven's three streets, its inn and the
/// warship's first two maps. Chapter 7 (#2233) adds the warship's floors past them, Brilhaven's tavern, the village the
/// runner reaches and the next dungeon's entrance. Chapter 8 (#2234) adds that dungeon's floors on its path, the
/// village's two inns, the mountain town's four maps and its tavern, and the theatre's three floors. Chapter 9 (#2235) adds
/// the forest's six maps, from its trail to the hall at its end. Chapter 10 (#2236) adds the capital's dungeon floors
/// reached from its entrance, all but its two resting rooms. Chapter 11 (#2237) adds the last dungeon's ten floors.</summary>
[Trait("Category", "Unit")]
public sealed class ShippedFieldLinksTests
{
    // MapData.bin has 606 rows on game build 548ddc95; a few more cover a table that grows.
    private const int MapIds = 1000;

    // The cathedral dungeon's maps, f_0153_001 to f_0153_021 in MapData.bin on game build 548ddc95
    // (data/fields/maps/index.json), and the ones chapter 2's path takes (docs/findings/chapter2-story-steps-static.md).
    private const int FirstDungeonMap = 156, LastDungeonMap = 176;

    private static readonly int[] PathFloors = [156, 157, 158, 159, 164, 165, 167, 168, 169, 171, 172, 176];

    // Chapter 3's fields on its path (docs/findings/chapter3-story-steps-static.md): f_0002_001, _002 and _004, the
    // tavern f_0012_002 and its guest room f_0012_001, and the runner's f_0030_001 and f_0031_001.
    private static readonly int[] ChapterThreeMaps = [5, 6, 29, 114, 118, 152, 452];

    // Chapter 4's fields on its path (docs/findings/chapter4-story-steps-static.md): the road f_0002_003, the sandworm's
    // f_0154_001, _005, _006, _010 and _011, and the waterway's f_0155_001 and _002.
    private static readonly int[] ChapterFourMaps = [7, 177, 181, 182, 183, 184, 192, 193];

    private static readonly int[] SandwormSideMaps = [178, 191, 195];

    // Chapter 5's fields on its path (docs/findings/chapter5-story-steps-static.md): the waterway's f_0155_003, _005,
    // _006 and _007. Map 186 (f_0155_004) and 190 (_008) load from no read script and no exit, so they stay out.
    private static readonly int[] ChapterFiveMaps = [185, 187, 188, 189];

    private static readonly int[] WaterwaySideMaps = [186, 190];

    // Chapter 6's fields on its path (docs/findings/chapter6-story-steps-static.md): Brilhaven's f_0003_001 to _003, the
    // Spider's Den f_0013_001, and the warship's harbour f_0156_001 and first hallway f_0156_015.
    private static readonly int[] ChapterSixMaps = [8, 9, 10, 34, 211, 225];

    // Chapter 7's fields on its path (docs/findings/chapter7-story-steps-static.md): the warship's f_0156_002 to _013 and
    // _022, the tavern f_0013_002, the village f_0004_001 and the temple's entrance f_0157_001.
    private static readonly int[] ChapterSevenMaps = [12, 35, 203, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 222, 223, 232];

    // Chapter 8's fields on its path (docs/findings/chapter8-story-steps-static.md): the temple's f_0157_002 to _008, _010
    // and _011, the village's inns f_0014_001 and _002, the mountain town's f_0005_001 to _004, its tavern f_0015_001 and
    // _002, and the theatre's f_0158_001 to _003. Map 196 (f_0157_009) has no arrival and loads from no read script.
    private static readonly int[] ChapterEightMaps = [14, 15, 16, 17, 43, 44, 49, 50, 194, 197, 198, 199, 200, 204, 205, 206,
        207, 208, 209, 210];

    // Chapter 9's fields on its path (docs/findings/chapter9-story-steps-static.md): the forest's f_0006_001 to _006.
    private static readonly int[] ChapterNineMaps = [18, 19, 226, 227, 228, 229];

    // Chapter 10's fields (docs/findings/chapter10-story-steps-static.md): f_0161_001 to _008 and _010; the resting
    // rooms _009 and _011 have no arrival in the world model and stay out.
    private static readonly int[] ChapterTenMaps = [565, 566, 567, 568, 569, 570, 571, 572, 574];

    // Chapter 11's fields (docs/findings/chapter11-story-steps-static.md): f_0162_001 to _010, the last dungeon.
    private static readonly int[] ChapterElevenMaps = [577, 578, 579, 580, 581, 582, 583, 584, 585, 586];

    // The optional side dungeons' maps (#2420, docs/findings/optional-side-dungeons-static.md): f_0170 to f_0186 but
    // f_0176, each map whose world-model file has an arrival, a door or an object; the empty variants stay out.
    private static readonly int[] SideDungeonMaps = [245, 246, 248, 254, 255, 269, 270, 272, 273, 284, 285, 286, 293, 294,
        295, 302, 303, 304, 308, 309, 310, 311, 312, 313, 314, 315, 316, 317, 318, 319, 329, 330, 331, 332, 333, 334, 344,
        345, 346, 359, 360, 361, 362, 363, 371, 372, 373];

    // The maps a ferry ride and a map link reach (#2440, docs/findings/side-quests-static.md): f_0003_004 and
    // f_0013_010.
    private static readonly int[] FerryMaps = [11, 42];

    [Fact]
    public void TheShippedLinksAreTheChapterFilesLinks()
    {
        var text = new StringBuilder();
        var fields = new HashSet<FieldLinks>();
        for (var map = 0; map < MapIds; map++)
        {
            if (map is >= FirstDungeonMap and <= LastDungeonMap || ChapterThreeMaps.Contains(map) ||
                ChapterFourMaps.Contains(map) || ChapterFiveMaps.Contains(map) || ChapterSixMaps.Contains(map) ||
                ChapterSevenMaps.Contains(map) || ChapterEightMaps.Contains(map) || ChapterNineMaps.Contains(map) ||
                ChapterTenMaps.Contains(map) || ChapterElevenMaps.Contains(map) || SideDungeonMaps.Contains(map) ||
                FerryMaps.Contains(map) || FieldLinks.ForMap(map) is not { } links)
            {
                continue;
            }
            fields.Add(links);
            text.Append(CultureInfo.InvariantCulture, $"{map}:{string.Join(',', links.Maps)}|");
            foreach (var gap in links.Gaps)
            {
                text.Append(CultureInfo.InvariantCulture, $"{gap.Start.X},{gap.Start.Y},{gap.Start.Z}>{gap.End.X},{gap.End.Y},{gap.End.Z};");
            }
            text.Append('|');
            foreach (var door in links.Doors)
            {
                text.Append(CultureInfo.InvariantCulture, $"{door.At.X},{door.At.Y},{door.At.Z},{door.Label},{door.ToMap},{door.Name};");
            }
            text.Append('\n');
        }

        Assert.Equal(26, fields.Count);
        // The hash chapter1-geometry.json gave at main ab0fa3ad (#1873), before the move.
        Assert.Equal("FD6E05D08673058BDE289872209F02C08BD10F2442FC7966FB719EEB5F9A7BA9",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))));
    }

    [Fact]
    public void TheFerrysMapsShip() => Assert.All(FerryMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));

    [Fact]
    public void ChapterTwosDungeonFloorsShipWithTheirDoors()
    {
        var shipped = Enumerable.Range(FirstDungeonMap, LastDungeonMap - FirstDungeonMap + 1)
            .Where(map => FieldLinks.ForMap(map) is not null);

        // The side floors no read script loads stay out: map 174's people stand where it has no ground.
        Assert.Equal(PathFloors, shipped);
        // Map 158 (f_0153_003)'s door_0018 leads on to map 164 (f_0153_009), so the door can be named by it (#2186).
        Assert.Contains(FieldLinks.ForMap(158)!.Doors, door => door.Name == "door_0018" && door.ToMap == 164);
    }

    [Fact]
    public void ChapterThreesFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterThreeMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The square's door into the tavern, and the tavern's into the guest room, can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(5)!.Doors, door => door.Name == "CLIFF01_INN01" && door.ToMap == 29);
        Assert.Contains(FieldLinks.ForMap(29)!.Doors, door => door.Name == "INN01_INN02" && door.ToMap == 452);
    }

    [Fact]
    public void ChapterFoursFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterFourMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The sandworm's floors off the path stay out: 178 and 191 load from no read script, 195 only plays scenes.
        Assert.All(SandwormSideMaps, map => Assert.Null(FieldLinks.ForMap(map)));
        // The waterway's door to its rest area can be named by where it leads.
        Assert.Contains(FieldLinks.ForMap(184)!.Doors, door => door.Name == "door_0001" && door.ToMap == 495);
    }

    [Fact]
    public void ChapterFivesFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterFiveMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        Assert.All(WaterwaySideMaps, map => Assert.Null(FieldLinks.ForMap(map)));
        // The passage's door into the cells, and the reservoir's to its rest area, can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(188)!.Doors, door => door.Name == "door_0001" && door.ToMap == 189);
        Assert.Contains(FieldLinks.ForMap(187)!.Doors, door => door.Name == "door_0002" && door.ToMap == 497);
    }

    [Fact]
    public void ChapterSixsFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterSixMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The square's door to the Spider's Den and the harbour's way into the warship can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(10)!.Doors, door => door.Name == "OCEAN03_INN02" && door.ToMap == 34);
        Assert.Contains(FieldLinks.ForMap(211)!.Doors, door => door.Name == "door1" && door.ToMap == 225);
    }

    [Fact]
    public void ChapterSevensFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterSevenMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The way to the boss's room and the tavern's door back to the square can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(219)!.Doors, door => door.Name == "door7" && door.ToMap == 220);
        Assert.Contains(FieldLinks.ForMap(35)!.Doors, door => door.Name == "INN02_OCEAN03" && door.ToMap == 10);
    }

    [Fact]
    public void ChapterEightsFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterEightMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The temple's way down to the relic hall and the mountain town's inn door can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(206)!.Doors, door => door.Name == "door_0003" && door.ToMap == 207);
        Assert.Contains(FieldLinks.ForMap(16)!.Doors, door => door.Name == "MOUNT03_INN01" && door.ToMap == 49);
    }

    [Fact]
    public void ChapterNinesFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterNineMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The cave's door down to the settlement and the settlement's door on to the hall can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(227)!.Doors, door => door.Name == "FOREST05_Goto_worship" && door.ToMap == 228);
        Assert.Contains(FieldLinks.ForMap(228)!.Doors, door => door.Name == "FOREST05_Goto_end" && door.ToMap == 229);
    }

    [Fact]
    public void ChapterTensFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterTenMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // The hub's doors to its two wings and on to the last floor can be named by where they lead.
        Assert.Contains(FieldLinks.ForMap(569)!.Doors, door => door.Name == "door_0003" && door.ToMap == 570);
        Assert.Contains(FieldLinks.ForMap(569)!.Doors, door => door.Name == "door_0004" && door.ToMap == 571);
        Assert.Contains(FieldLinks.ForMap(569)!.Doors, door => door.Name == "door_0002" && door.ToMap == 574);
    }

    [Fact]
    public void ChapterElevensFieldsShipWithTheirDoors()
    {
        Assert.All(ChapterElevenMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // Its ways on are walk-in volumes (w_1, w_2), not doors, so the world model places no door on these floors.
        Assert.All(ChapterElevenMaps, map => Assert.Empty(FieldLinks.ForMap(map)!.Doors));
    }

    [Fact]
    public void TheSideDungeonsShipWithTheirWaysIn()
    {
        Assert.All(SideDungeonMaps, map => Assert.NotNull(FieldLinks.ForMap(map)));
        // An entrance's way into its floor where the world model places it: map 359's door_0002 to 360 and map 329's
        // door_0001 to 330.
        Assert.Contains(FieldLinks.ForMap(359)!.Doors, door => door.Name == "door_0002" && door.ToMap == 360);
        Assert.Contains(FieldLinks.ForMap(329)!.Doors, door => door.Name == "door_0001" && door.ToMap == 330);
    }

    [Theory]
    // The 8 entrances with no scene of their own (#2421): their door stands in the group's base scene, f_<a>_001.
    [InlineData(293, "door_0001", 294)]
    [InlineData(302, "door_0001", 303)]
    [InlineData(317, "door_0001", 318)]
    [InlineData(362, "door_0002", 363)]
    [InlineData(371, "door_0001", 372)]
    [InlineData(332, "door_0001", 333)]
    [InlineData(308, "door_0001", 309)]
    [InlineData(311, "door_0001", 312)]
    public void AnEntranceWithNoSceneOfItsOwnShipsItsDoorIn(int map, string name, int floor) =>
        Assert.Contains(FieldLinks.ForMap(map)!.Doors, door => door.Name == name && door.ToMap == floor);

    [Fact]
    public void EachSideDungeonFloorShipsItsBossDoor()
    {
        // #2422: the 12 floors whose door_0002 is the quest's boss door, which loads no map.
        int[] floors = [294, 303, 318, 360, 363, 372, 285, 333, 312, 315, 330, 345];

        Assert.All(floors, map => Assert.Contains(FieldLinks.ForMap(map)!.Doors,
            door => door.Name == SideDungeonBossDoor && door.ToMap is null));
    }

    // SideDungeonGuide.BossDoor, which Core can't see.
    private const string SideDungeonBossDoor = "door_0002";

    [Fact]
    // f_0013_003 is in data/fields/maps/ but not in released-fields.txt, so its route planning stays on the cells.
    public void AFieldOutsideTheReleasedChaptersHasNoLinks() => Assert.Null(FieldLinks.For(13, 3));
}
