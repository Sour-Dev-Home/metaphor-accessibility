using System.Globalization;
using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes over the game's own action spots where the floor breaks (#2054,
/// docs/findings/field-action-spots-join-areas-static.md). A made-up mesh of 20-unit cells: three square areas of 16
/// cells in a row, 640 units (32 cells) of nothing between them, as map 143's two breaks are; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class ActionCrossingRouteTests
{
    private const int Flag = 0x2b54;
    private static readonly Vector3 InFirst = new(50, 0, 50);
    private static readonly Vector3 InFirstToo = new(250, 0, 250);
    private static readonly Vector3 InLast = new(2100, 0, 270);

    // Each spot and landing lies a little past the cells, as map 143's first does.
    private static readonly Vector3 FirstSpot = new(400, 0, 170);
    private static readonly Vector3 FirstLanding = new(890, 0, 170);
    private static readonly Vector3 SecondSpot = new(1350, 0, 170);
    private static readonly Vector3 SecondLanding = new(1860, 0, 170);

    private static readonly string Both = Row(FirstSpot, FirstLanding) + "," + Row(SecondSpot, SecondLanding);

    [Fact]
    public void TheRouteGoesToEachSpotAndOnFromItsLanding()
    {
        var plan = Planner(Both).Plan(1, InFirst, InLast);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(2, plan.Crossings.Count);
        Assert.Equal([FirstSpot, FirstLanding], plan.Corners.Skip(plan.Crossings[0].Corner).Take(2));
        Assert.Equal([SecondSpot, SecondLanding], plan.Corners.Skip(plan.Crossings[1].Corner).Take(2));
        Assert.All(plan.Crossings, crossing => Assert.Equal(150, crossing.Reach));
        Assert.Equal(InLast, plan.Corners[^1]);
        Assert.Contains("crossings=(400,170)->(890,170);(1350,170)->(1860,170)", plan.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutThemThereIsNoPath() =>
        Assert.Equal(RouteOutcome.NoPath, new NavRoutePlanner(
            map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh())).Plan(1, InFirst, InLast).Outcome);

    // A route that works today is planned exactly as before, spots or not.
    [Fact]
    public void APlainRouteIsUnchanged()
    {
        var before = new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh())).Plan(1, InFirst, InFirstToo);
        var after = Planner(Both).Plan(1, InFirst, InFirstToo);

        Assert.Equal(before.Corners, after.Corners);
        Assert.Equal(before.Detail, after.Detail);
        Assert.Empty(after.Crossings);
    }

    [Fact]
    public void ACrossingGoesOneWay() =>
        Assert.Equal(RouteOutcome.NoPath, Planner(Both).Plan(1, InLast, InFirst).Outcome);

    [Theory]
    [InlineData(true, RouteOutcome.Found)]
    [InlineData(false, RouteOutcome.NoPath)]
    public void OneThatWaitsForAFlagIsUsedOnlyOnceItIsSet(bool set, RouteOutcome outcome)
    {
        var rows = Row(FirstSpot, FirstLanding, flag: "\"0x2b54\"") + "," + Row(SecondSpot, SecondLanding);

        Assert.Equal(outcome, Planner(rows, flag => flag is not { } id || (set && id == Flag)).Plan(1, InFirst, InLast).Outcome);
    }

    // #2224: a drop (kind 2) waiting for a flag, as map 168's down_001 to down_004 wait for 0x2b54 and 0x2b55.
    [Theory]
    [InlineData(true, RouteOutcome.Found)]
    [InlineData(false, RouteOutcome.NoPath)]
    public void ADropThatWaitsForAFlagIsTakenOnlyOnceItIsSet(bool set, RouteOutcome outcome)
    {
        var rows = Row(FirstSpot, FirstLanding, kind: 2, flag: "\"0x2b54\"") + "," + Row(SecondSpot, SecondLanding, kind: 2);

        var plan = Planner(rows, flag => flag is not { } id || (set && id == Flag)).Plan(1, InFirst, InLast);

        Assert.Equal(outcome, plan.Outcome);
        Assert.All(plan.Crossings, crossing => Assert.Equal(CrossingKind.JumpDown, crossing.Kind));
    }

    // A drop has no way back, unless a jump up lands where it starts.
    [Fact]
    public void ADropComesBackOnlyOverAJumpUp()
    {
        var drops = Row(FirstSpot, FirstLanding, kind: 2) + "," + Row(SecondSpot, SecondLanding, kind: 2);
        var back = drops + "," + Row(SecondLanding, SecondSpot, kind: 1) + "," + Row(FirstLanding, FirstSpot, kind: 1);

        Assert.Equal(RouteOutcome.NoPath, Planner(drops).Plan(1, InLast, InFirst).Outcome);
        Assert.Equal(
            [CrossingKind.JumpUp, CrossingKind.JumpUp],
            Planner(back).Plan(1, InLast, InFirst).Crossings.Select(crossing => crossing.Kind));
    }

    // Map 168's flagged drops ship with the released field, each with its flag (docs/findings/dungeon-mechanisms-static.md).
    [Fact]
    public void Map168sDropsWaitForTheirFlags() => Assert.Equal(
        [(CrossingKind.JumpDown, (int?)0x2b54), (CrossingKind.JumpDown, 0x2b54), (CrossingKind.JumpDown, 0x2b55), (CrossingKind.JumpDown, 0x2b55)],
        FieldLinks.For(153, 13)!.Crossings.Where(crossing => crossing.Flag is not null).Select(crossing => (crossing.Kind, crossing.Flag)));

    // The fewest presses, even when the way is longer.
    [Fact]
    public void TheFewestCrossingsWin()
    {
        var far = new Vector3(20, 0, 400);
        var rows = Both + "," + Row(far, new(2200, 0, 400));

        Assert.Equal(far, Planner(rows).Plan(1, InFirstToo, InLast) is { Crossings: [var only] } plan
            ? plan.Corners[only.Corner] : default);
    }

    [Fact]
    public void AGapAndACrossingJoinIntoOneRoute()
    {
        const string Gap = """{"start":[310,0,170],"end":[970,0,170],"crossable":true}""";

        var plan = Planner(Row(SecondSpot, SecondLanding), gaps: Gap).Plan(1, InFirst, InLast);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(SecondSpot, plan.Corners[Assert.Single(plan.Crossings).Corner]);
    }

    private const string Hole =
        """{"start":[310,0,170],"end":[970,0,170],"crossable":false,"hole":{"from":[600,0,170],"to":[650,0,170]}}""";

    // Map 169's stair head (#1580): walked over, so the plan has no crossing to tell of, on a field with no spots at all.
    [Fact]
    public void AHoleInTheFloorIsWalkedOverWithNoCrossing()
    {
        var goal = new Vector3(1100, 0, 170);

        var plan = Planner("", gaps: Hole).Plan(1, InFirst, goal);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Empty(plan.Crossings);
        Assert.Contains(new Vector3(970, 0, 170), plan.Corners);
        Assert.Contains(" over=(970,170)", plan.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("crossings", plan.Detail, StringComparison.Ordinal);
    }

    // Over the hole itself the player is further from the cells than a route otherwise starts.
    [Theory]
    [InlineData(600)]
    [InlineData(680)]
    public void APlayerOverTheHoleStillGetsARoute(float x)
    {
        Assert.Equal(RouteOutcome.Found, Planner("", gaps: Hole).Plan(1, new(x, 0, 170), new(1100, 0, 170)).Outcome);
        Assert.Equal(RouteOutcome.OffMesh, Planner("", gaps: Hole).Plan(1, new(x, 200, 170), new(1100, 0, 170)).Outcome);
    }

    // Stuck on the hole (#1755's way round): avoiding a spot in the near area still leads over it.
    [Fact]
    public void GoingAroundASpotStillLeadsOverTheHole()
    {
        var plan = Planner("", gaps: Hole).Plan(1, InFirst, new(1100, 0, 170), new Vector3(150, 0, 170));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Empty(plan.Crossings);
    }

    [Fact]
    public void APlainRouteIsUnchangedByAHole()
    {
        var before = new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh())).Plan(1, InFirst, InFirstToo);
        var after = Planner("", gaps: Hole).Plan(1, InFirst, InFirstToo);

        Assert.Equal((before.Outcome, before.Detail), (after.Outcome, after.Detail));
        Assert.Equal(before.Corners, after.Corners);
    }

    // Only a planner given the crossings uses a hole: the links every route reads never count one as a crossable gap.
    [Fact]
    public void AHoleIsNoCrossableGap()
    {
        var links = Links("", Hole);

        Assert.Empty(links.Gaps);
        Assert.Single(links.Holes);
        Assert.Equal(RouteOutcome.NoPath, new NavRoutePlanner(
            map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()), (_, _) => links).Plan(1, InFirst, new(1100, 0, 170)).Outcome);
    }

    // A field given for its gaps alone, with neither a spot nor a hole, is planned as before.
    [Fact]
    public void AFieldWithNeitherSpotsNorHolesIsPlannedAsBefore()
    {
        const string Gap = """{"start":[310,0,170],"end":[970,0,170],"crossable":true}""";

        Assert.Equal(RouteOutcome.NoPath, Planner("", gaps: Gap).Plan(1, InFirst, new(1100, 0, 170)).Outcome);
    }

    // Map 169's stair ends (#1580), map 184's two by the rest area's door (#2230), and the village's and the temple
    // entrance's (maps 12 and 203, #2233), and the side dungeon floor f_0181_012's two (map 333, #2420).
    [Fact]
    public void OnlyTheseFieldsShipHoles()
    {
        var shipped = typeof(FieldLinks).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(FieldLinks.ResourcePrefix, StringComparison.Ordinal) ||
                name.StartsWith(FieldLinks.CrossingsPrefix, StringComparison.Ordinal))
            .Select(name => name.Split('.')[^2].Split('_')).Where(parts => parts is ["f", _, _])
            .Select(parts => (A: int.Parse(parts[1], CultureInfo.InvariantCulture), B: int.Parse(parts[2], CultureInfo.InvariantCulture)))
            .Where(field => FieldLinks.ForCrossings(field.A, field.B)!.Holes.Count > 0);

        Assert.Equal([(4, 1), (153, 14), (155, 2), (157, 1), (181, 12)], shipped);
    }

    // Standing in a spot, or just landed, the player is off the cells: further than a route otherwise starts from.
    [Theory]
    [InlineData(480, 2)]
    [InlineData(800, 1)]
    public void APlayerOffTheCellsAtASpotOrALandingStillGetsARoute(float x, int crossings)
    {
        Assert.Equal(crossings, Planner(Both).Plan(1, new(x, 0, 170), InLast).Crossings.Count);
        Assert.Equal(RouteOutcome.OffMesh, new NavRoutePlanner(
            map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh())).Plan(1, new(x, 0, 170), InLast).Outcome);
    }

    // Kind 7 isn't decoded, and a flag that can't be read is something unknown to wait for. A jump on entry (kind 6,
    // #2387) counts when it lands on a walkable area: map 223's o_j spots land on none.
    [Fact]
    public void OnlyJumpsWithAKnownConditionAreRead()
    {
        var links = Links(string.Join(',',
            Row(FirstSpot, FirstLanding, kind: 1), Row(FirstSpot, FirstLanding, kind: 6), Row(FirstSpot, FirstLanding, kind: 7),
            Row(FirstSpot, FirstLanding, kind: 6, landArea: "null"), Row(FirstSpot, FirstLanding, kind: 6, flag: "\"0x2b54\"", landArea: "4"),
            Row(FirstSpot, FirstLanding, flag: "\"soon\""), Row(FirstSpot, FirstLanding, flag: "\"0x2b54\"")));

        Assert.Equal([CrossingKind.JumpUp, CrossingKind.AutoJump, CrossingKind.DashJump], links.Crossings.Select(crossing => crossing.Kind));
        Assert.Equal((3, (int?)null, (int?)Flag), (links.Crossings.Count, links.Crossings[0].Flag, links.Crossings[^1].Flag));
        // The game tests no flag for a jump on entry.
        Assert.Null(links.Crossings[1].Flag);
    }

    // #2387: a route goes over jumps on entry as over any crossing, and says which kind each is.
    [Fact]
    public void TheRouteGoesOverJumpsOnEntry()
    {
        var plan = Planner(Row(FirstSpot, FirstLanding, kind: 6, landArea: "1") + "," + Row(SecondSpot, SecondLanding, kind: 6, landArea: "2"))
            .Plan(1, InFirst, InLast);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal([CrossingKind.AutoJump, CrossingKind.AutoJump], plan.Crossings.Select(crossing => crossing.Kind));
    }

    // Map 223's climb (#2387): its twelve j spots, each landing on a walkable area; the fourteen o_j spots land on none.
    [Fact]
    public void Map223sJumpsOnEntryComeWithItsLinks()
    {
        var crossings = FieldLinks.ForCrossings(156, 13)!.Crossings;

        Assert.Equal(12, crossings.Count);
        Assert.All(crossings, crossing => Assert.Equal(CrossingKind.AutoJump, crossing.Kind));
    }

    // Map 143's field ships its crossings alone: its gaps and doors still reach nothing else.
    [Fact]
    public void TheMineFloorWithBreaksShipsItsCrossingsAlone()
    {
        Assert.Null(FieldLinks.For(151, 5));
        Assert.Equal(8, FieldLinks.ForCrossings(151, 5)!.Crossings.Count);
    }

    // The cathedral dungeon's floors with breaks are released fields since chapter 2 (#2186): their crossings come with
    // their links.
    [Theory]
    [InlineData(153, 3, 4)]
    [InlineData(153, 4, 2)]
    [InlineData(153, 10, 2)]
    [InlineData(153, 12, 26)]
    [InlineData(153, 13, 8)]
    [InlineData(153, 14, 0)]
    public void TheCathedralDungeonsFloorsWithBreaksComeWithTheirLinks(int a, int b, int count)
    {
        Assert.Same(FieldLinks.For(a, b), FieldLinks.ForCrossings(a, b));
        Assert.Equal(count, FieldLinks.For(a, b)!.Crossings.Count);
    }

    [Fact]
    public void AReleasedFieldsCrossingsComeWithItsLinks()
    {
        Assert.Equal(8, FieldLinks.ForCrossings(151, 6)!.Crossings.Count);
        Assert.Same(FieldLinks.For(151, 6), FieldLinks.ForCrossings(151, 6));
        Assert.Null(FieldLinks.ForCrossings(13, 3));
        // Map 183's drop by the way down into the waterway waits for 0x2cfd (chapter 4, #2230); map 9's down_001 by the
        // southern ferry pier waits for 0x19d6 (chapter 6, #2232). The warship's ladders are shut by 0x2e04 and 0x2e05
        // (#2224). Map 187's ladder down into the cistern waits for 0x2d5a (#2369).
        Assert.Equal((7, 0x19d6, 0x2e05), (FieldLinks.CrossingFlags.Count, FieldLinks.CrossingFlags[0], FieldLinks.CrossingFlags[^1]));
    }

    // Chapter 4's floors with breaks are released fields (#2230): the sandworm's burrow (map 181) and the alley down to
    // the waterway (map 183).
    [Theory]
    [InlineData(154, 5, 7)]
    [InlineData(155, 1, 1)]
    public void ChapterFoursFloorsWithBreaksComeWithTheirLinks(int a, int b, int count)
    {
        Assert.Same(FieldLinks.For(a, b), FieldLinks.ForCrossings(a, b));
        Assert.Equal(count, FieldLinks.For(a, b)!.Crossings.Count);
    }

    // Map 159's marker is on one cell of its own: the way leads to the floor beside it, and says that is its end.
    [Fact]
    public void ATargetOnAnIslandIsLedToFromTheFloorBesideIt()
    {
        var target = new Vector3(2550, 0, 170);

        var plan = Planner(Both, mesh: Mesh(Island())).Plan(1, InFirst, target);

        Assert.Equal((RouteOutcome.Found, 2), (plan.Outcome, plan.Crossings.Count));
        Assert.Equal(2230, plan.Edge!.Value.X);
        Assert.Equal(target, plan.Corners[^1]);
    }

    // With the island beside the player's own area no crossing is needed: the plan is what it was without any.
    [Fact]
    public void ATargetOnAnIslandBesideThePlayersOwnAreaIsPlannedAsBefore()
    {
        var target = new Vector3(2550, 0, 170);
        var mesh = Mesh(Island());

        var plan = Planner(Both, mesh: mesh).Plan(1, InLast, target);

        Assert.Equal(new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(mesh)).Plan(1, InLast, target).Corners, plan.Corners);
        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
    }

    // Auto-walk stuck in a corridor (#1755): going around the spot cuts it, but the way is walkable, so no crossing.
    [Fact]
    public void GoingAroundASpotThatCutsAWalkableWayUsesNoCrossing()
    {
        var corridor = NavBytes.Layer.Open(0, 0, 16, 20);
        for (var y = 2; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                corridor = corridor.Blocked(x, y);
            }
        }
        var mesh = new WalkGraph(NavMeshFile.Parse(NavBytes.File([corridor.Entry()], cellSize: 20, tileCells: 16, climb: 50))!);
        var planner = Planner(Row(new(30, 0, 20), new(290, 0, 20)), mesh: mesh);

        Assert.Empty(planner.Plan(1, new(10, 0, 10), new(310, 0, 10), new Vector3(160, 0, 20)).Crossings);
    }

    private static NavBytes.Layer Island()
    {
        var island = NavBytes.Layer.Open(7, 0, 16, 20);
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                island = (x, y) == (15, 8) ? island : island.Blocked(x, y);
            }
        }
        return island;
    }

    private static NavRoutePlanner Planner(string rows, Func<int?, bool>? usable = null, string gaps = "", WalkGraph? mesh = null) =>
        new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(mesh ?? Mesh()), crossings: (_, _) => Links(rows, gaps), usable: usable);

    private static FieldLinks Links(string rows, string gaps = "") => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
        $$"""{"fields":[{"field":"x","gaps":[{{gaps}}],"crossings":[{{rows}}]}]}""")))["x"];

    private static string Row(Vector3 at, Vector3 land, int kind = 3, string flag = "null", string? landArea = null) =>
        $$"""{"at":[{{at.X}},{{at.Y}},{{at.Z}}],"size":[300,300,300],"land":[{{land.X}},{{land.Y}},{{land.Z}}],"kind":{{kind}},"flag":{{flag}}""" +
        (landArea is null ? "}" : $$""","landArea":{{landArea}}}""");

    private static WalkGraph Mesh(params NavBytes.Layer[] more) => new(NavMeshFile.Parse(NavBytes.File(
        [.. more.Select(layer => layer.Entry()), .. Enumerable.Range(0, 3).Select(area => NavBytes.Layer.Open(3 * area, 0, 16, 20).Entry())], cellSize: 20, tileCells: 16, climb: 50))!);
}
