using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The shipped field links read the same after the move from one chapter file to a file per field (#1869):
/// every chapter 1 map's gaps, map ids and doors, as the mod reads them, hash to the value the chapter file gave. Chapter
/// 2 (#2186) adds the cathedral dungeon's floors on its path, among maps 156 to 176 (<c>f_0153_001</c> to
/// <c>_021</c>). Chapter 3 (#2229) adds the town of its second half, its tavern and the runner's two maps.</summary>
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

    [Fact]
    public void TheShippedLinksAreTheChapterFilesLinks()
    {
        var text = new StringBuilder();
        var fields = new HashSet<FieldLinks>();
        for (var map = 0; map < MapIds; map++)
        {
            if (map is >= FirstDungeonMap and <= LastDungeonMap || ChapterThreeMaps.Contains(map) ||
                FieldLinks.ForMap(map) is not { } links)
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
    // f_0003_003 is in data/fields/maps/ but not in released-fields.txt, so its route planning stays on the cells.
    public void AFieldOutsideTheReleasedChaptersHasNoLinks() => Assert.Null(FieldLinks.For(3, 3));
}
