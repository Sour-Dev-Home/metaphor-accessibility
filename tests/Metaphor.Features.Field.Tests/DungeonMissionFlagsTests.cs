namespace Metaphor.Features.Field.Tests;

/// <summary>The current dungeon mission row and the Debug record of the rows' flags and the kind-5 icon points
/// (#1097): made-up flag states only.</summary>
[Trait("Category", "Unit")]
public sealed class DungeonMissionFlagsTests
{
    [Fact]
    public void TheCurrentRowIsTheHighestSetFlagsRow()
    {
        HashSet<int> set = [0x3c0c, 0x3c0d, 0x3c99];

        Assert.Equal(1, DungeonMissionFlags.CurrentRow(flag => set.Contains(flag)));
        Assert.Null(DungeonMissionFlags.CurrentRow(_ => false));
        Assert.Null(DungeonMissionFlags.CurrentRow(flag => flag == 0x3c98 ? null : set.Contains(flag)));
    }

    [Fact]
    public void TopListsTheHighestSetFlagsFirstUpToFour()
    {
        HashSet<int> set = [0x3c0c, 0x3c0d, 0x3c0e, 0x3c10, 0x3c98, 0x3c99];

        Assert.Equal("0x3c98,0x3c10,0x3c0e,0x3c0d", DungeonMissionFlags.Top(flag => set.Contains(flag)));
    }

    [Fact]
    public void TopSaysNoneWhenNoFlagIsSetAndMarksUnreadFlags()
    {
        Assert.Equal("none", DungeonMissionFlags.Top(_ => false));
        Assert.Equal("none unread=141", DungeonMissionFlags.Top(_ => null));
    }

    [Fact]
    public void PointsMapsEachKind5IndexToItsRowFlagAndState()
    {
        HashSet<int> set = [0x3c0d];
        MapIconPoint[] points = [new(1784, 1264, 5, 1), new(1, 2, 4, 1), new(3, 4, 5, 2), new(5, 6, 5, 141)];

        Assert.Equal("i=1->0x3c0d:1 i=2->0x3c0e:0 i=141->?",
            DungeonMissionFlags.Points(points, flag => set.Contains(flag)));
    }

    [Fact]
    public void PointsSaysNoneWithoutKind5PointsAndMarksAnUnreadFlag()
    {
        Assert.Equal("none", DungeonMissionFlags.Points([new(1, 2, 4, 1)], _ => true));
        Assert.Equal("none", DungeonMissionFlags.Points(null, _ => true));
        Assert.Equal("i=0->0x3c0c:?", DungeonMissionFlags.Points([new(1, 2, 5, 0)], _ => null));
    }
}
