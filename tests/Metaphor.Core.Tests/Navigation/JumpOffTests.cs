using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes kept out of the jump-off spots (#2394), over a made-up 8 × 8 tile of 10-unit cells from the origin,
/// floor 0, and over map 223's shipped data; no game files.</summary>
[Trait("Category", "Unit")]
public sealed class JumpOffTests
{
    private const int Size = 8;

    private static WalkGraph Graph(float floor = 0) =>
        new(NavMeshFile.Parse(NavBytes.File([NavBytes.Layer.Open(0, 0, Size, floor: floor).Entry()], tileCells: Size, climb: 2))!);

    private static NavCell Cell(int x, int y) => new(0, x, y);

    // A bar across column 4 at rows 3 and 4, standing on floor 0, 50 high each way.
    private static GroundBox Bar(float vertical = 50) => new(new(45, 40), new(5, 10), 0, 0, vertical);

    private static async Task<WalkGraph> Blocked(WalkGraph from) =>
        (await new JumpOffGraphs((_, _) => Task.FromResult<WalkGraph?>(from), (_, _) => [Bar()]).Load(1, 1)!)!;

    private static FieldLinks Links(string rows) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
        $$"""{"fields":[{"field":"x","crossings":[{{rows}}]}]}""")))["x"];

    private static string Row(string name, int kind, string landArea) =>
        $$"""{"name":"{{name}}","at":[100,40,-200],"size":[600,200,300],"turn":90,"land":[0,0,0],"kind":{{kind}},"flag":null{{landArea}}}""";

    [Fact]
    public void OnlyAJumpOnEntryThatLandsOnNoAreaIsAJumpOff()
    {
        var links = Links(string.Join(',',
            Row("j1", 6, ""","landArea":3"""), Row("o_j1", 6, ""), Row("o_j2", 6, ""","landArea":null"""),
            Row("d", 3, ""), Row("u", 1, "")));

        var boxes = links.JumpOffs;

        Assert.Equal(2, boxes.Count);
        // Ground extents are size's first two numbers, halved; its third is the height, the spot's height the middle.
        Assert.Equal(new GroundBox(new(100, -200), new(300, 100), 90, 40, 150), boxes[0]);
    }

    [Fact]
    public async Task AGraphKeepsOutOfAJumpOffButNotOfOneOnAnotherFloor()
    {
        var plain = Graph();
        var around = await Blocked(plain);

        var route = PathFinder.Path(around, Cell(0, 4), Cell(7, 4));

        Assert.NotNull(PathFinder.Path(plain, Cell(0, 4), Cell(7, 4)));
        Assert.True(plain.IsWalkable(Cell(4, 4)));
        Assert.False(around.IsWalkable(Cell(4, 4)));
        Assert.NotNull(route);
        Assert.All(Enumerable.Range(2, 4), row => Assert.DoesNotContain(Cell(4, row), route));
        // A floor beyond the volume's height, as a lower ledge under the box, stays open.
        var lower = await Blocked(Graph(floor: -500));
        Assert.True(lower.IsWalkable(Cell(4, 4)));
    }

    [Fact]
    public async Task TheMarginIsTheAgentsRadiusAndAGraphStillLoadingIsReturnedAsIs()
    {
        var pending = new TaskCompletionSource<WalkGraph?>().Task;
        var plain = Graph();
        var blocked = await Blocked(plain);

        Assert.Same(pending, new JumpOffGraphs((_, _) => pending, (_, _) => [Bar()]).Load(1, 1));
        Assert.Null(new JumpOffGraphs((_, _) => null, (_, _) => [Bar()]).Load(1, 1));
        // The test file's agent radius is 5: the column 5 from the bar is blocked, the one 15 off is not.
        Assert.Equal(5, plain.File.WalkableRadius);
        Assert.False(blocked.IsWalkable(Cell(3, 4)));
        Assert.True(blocked.IsWalkable(Cell(2, 4)));
    }

    // Map 223 (f_0156_013): fourteen o_j spots, in the data as the finding lists them; the twelve j spots stay crossings.
    [Fact]
    public void Map223sFourteenOJSpotsAreJumpOffsAndItsTwelveJSpotsAreNot()
    {
        var links = FieldLinks.ForCrossings(156, 13)!;

        Assert.Equal(14, links.JumpOffs.Count);
        Assert.Equal(12, links.Crossings.Count);
        // o_j1: at (-29732.7, 2213.2, -25392.6), size (3597, 200, 1000), turned 160.
        Assert.Contains(links.JumpOffs, box => box.Centre == new Vector2(-29732.7f, -25392.6f) && box.Yaw == 160 &&
            box.Half == new Vector2(1798.5f, 100) && box.Vertical == 500);
    }
}
