using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The shipped field links read the same after the move from one chapter file to a file per field (#1869):
/// every map's gaps, map ids and doors, as the mod reads them, hash to the value the chapter file gave.</summary>
[Trait("Category", "Unit")]
public sealed class ShippedFieldLinksTests
{
    // MapData.bin has 606 rows on game build 548ddc95; a few more cover a table that grows.
    private const int MapIds = 1000;

    [Fact]
    public void TheShippedLinksAreTheChapterFilesLinks()
    {
        var text = new StringBuilder();
        var fields = new HashSet<FieldLinks>();
        for (var map = 0; map < MapIds; map++)
        {
            if (FieldLinks.ForMap(map) is not { } links)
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
    // f_0003_003 is in data/fields/maps/ but not in released-fields.txt, so its route planning stays on the cells.
    public void AFieldOutsideTheReleasedChaptersHasNoLinks() => Assert.Null(FieldLinks.For(3, 3));
}
