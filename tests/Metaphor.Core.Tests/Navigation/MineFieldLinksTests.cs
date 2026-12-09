using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The shipped data covers every field the chapter 1 objective route check lists for rows 1 to 7 (#1821,
/// docs/findings/objective-route-check-chapter-1-static.md). Without f_0151_001's, its one arrival point, in the second
/// of its walkable areas, had no route to the row 7 waypoint in its first; a gap 28 units across joins them
/// (docs/findings/camp-gate-route-gap-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class MineFieldLinksTests
{
    [Theory]
    [InlineData(150, 6)]
    [InlineData(151, 1)]
    [InlineData(151, 3)]
    [InlineData(151, 4)]
    [InlineData(151, 6)]
    [InlineData(151, 7)]
    [InlineData(151, 8)]
    [InlineData(3020, 1)]
    public void TheRouteChecksFieldsAreShipped(int a, int b) => Assert.NotNull(FieldLinks.For(a, b));

    [Fact]
    public void F0151001sTwoAreasAreJoined() =>
        Assert.Contains(new NavLink(new Vector3(-6599.6f, 1.0f, 1369.8f), new Vector3(-6619.6f, 1.0f, 1389.8f)),
            FieldLinks.For(151, 1)!.Gaps);
}
