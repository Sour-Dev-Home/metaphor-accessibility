using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes between areas over the decoded crossable gaps (#652). A made-up mesh laid out like the f_0150_002
/// fort at its own coordinates (docs/findings/field-geometry-chapter1-static.md, section 3): the lower yard at floor
/// -487.2 and the upper floor at -370.2, 240 units apart across a band the cells leave out, all along its width. The
/// shipped data's gaps cross it only at x 255.6 and 855.6, the stairs. 20-unit cells, a climb of 50; no game data.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FortRouteTests
{
    private const int TileCells = 32;
    private const float CellSize = 20;
    private const float YardFloor = -487.2f;
    private const byte UpperRise = 117;
    private const byte RoomRise = 200;

    // Cell centres fall on the data's: x 255.6 is column 12, z -1413.6 row -71.
    private static readonly Vector3 Origin = new(5.6f, 0, -3.6f);

    // The session's player in the yard and the guidance's goal cell centre (finding, section 3).
    private static readonly Vector3 Yard = new(666.5f, -487.2f, -2611.5f);
    private static readonly Vector3 Goal = new(555.6f, 1.8f, 726.4f);

    // The runtime door near the goal (sonar door-182, finding section 3).
    private static readonly Vector3 Door = new(600f, 0f, 123.4f);

    [Fact]
    public void TheShippedDataHasTheFortsFifteenCrossableGaps()
    {
        var links = FieldLinks.For(150, 2);

        Assert.NotNull(links);
        Assert.Equal(15, links.Gaps.Count);
        Assert.Contains(new NavLink(new(255.6f, -370.2f, -1413.6f), new(255.6f, -487.2f, -1653.6f)), links.Gaps);
    }

    // Last night's "no path found": the yard's area and the goal's share no cell link. The route crosses at the stairs,
    // not wherever the gap is narrowest toward the goal (x 555, where the fort has a wall).
    [Fact]
    public void TheYardToTheGoalCrossesTheStairs()
    {
        var plan = Planner(Fort(), FieldLinks.For).Plan(138, Yard, Goal);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" gaps=", plan.Detail, StringComparison.Ordinal);
        Assert.Contains(plan.Corners, c => OnStairs(c.X) && Near(c.Z, -1653.6f) && Near(c.Y, YardFloor));
        Assert.Contains(plan.Corners, c => OnStairs(c.X) && Near(c.Z, -1413.6f) && Near(c.Y, YardFloor + UpperRise));
        Assert.DoesNotContain(plan.Corners, c => c.Z > -1653.6f && c.Z < -1413.6f && !OnStairs(c.X));
        Assert.Equal(Goal, plan.Corners[^1]);
    }

    // A door whose nearest cell is a closed room behind it: the route ends at the door from the floor the stairs reach,
    // never at the room on its far side.
    [Fact]
    public void ADoorTargetEndsAtTheDoorOnTheSideTheStairsReach()
    {
        var plan = Planner(Fort(room: true), FieldLinks.For).Plan(138, Yard, Door);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(Door, plan.Corners[^1]);
        var before = plan.Corners[^2];
        Assert.True(before.Z < Door.Z && Near(before.Y, YardFloor + UpperRise), $"last corner before the door {before}");
    }

    // A field the data doesn't cover keeps the cells-only search and its bridge (#1580).
    [Fact]
    public void AFieldWithoutDecodedGapsFallsBackToTheBridge()
    {
        var plan = Planner(Fort(), FieldLinks.For, file: (150, 3)).Plan(138, Yard, Goal);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" bridge=", plan.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(" gaps=", plan.Detail, StringComparison.Ordinal);
    }

    // Decoded gaps that join nothing leave the bridge as the last resort (finding, "What guidance should use instead").
    [Fact]
    public void AFieldWhoseGapsJoinNothingStillTriesTheBridge()
    {
        var plan = Planner(Fort(), (_, _) => Far()).Plan(138, Yard, Goal);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" bridge=", plan.Detail, StringComparison.Ordinal);
    }

    // A player standing on the stairs' near side aims across them first, not at their own cell.
    [Fact]
    public void FromTheStairsFootTheFirstCornerIsAcrossThem()
    {
        var plan = Planner(Fort(), FieldLinks.For).Plan(138, new(855.6f, YardFloor, -1653.6f), Goal);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.True(Near(plan.Corners[0].Z, -1413.6f), $"first corner {plan.Corners[0]}");
    }

    private static FieldLinks? Far()
    {
        using var json = new MemoryStream(
            """{"fields":[{"field":"x","gaps":[{"start":[-9000,0,0],"end":[-9000,0,240],"crossable":true}]}]}"""u8
                .ToArray());
        return FieldLinks.Parse(json)["x"];
    }

    private static bool OnStairs(float x) => Near(x, 255.6f) || Near(x, 855.6f);

    private static bool Near(float a, float b) => MathF.Abs(a - b) < 0.5f;

    private static NavRoutePlanner Planner(
        WalkGraph graph, Func<int, int, FieldLinks?> links, (int A, int B)? file = null) =>
        new(map => map == 138 ? file ?? (150, 2) : null, (_, _) => Task.FromResult<WalkGraph?>(graph), links);

    // Columns 0 to 63 (x 5.6 to 1285.6), rows -160 to 63. Rows -82 to -72 are the band the cells leave out; below is
    // the yard, above the upper floor. With room, a closed room at another height sits behind a wall at rows 5 and 6,
    // columns 20 to 40, its nearest cell to the door nearer than the upper floor's.
    private static WalkGraph Fort(bool room = false)
    {
        var layers = new List<NavBytes.Layer>();
        for (var ty = -5; ty <= 1; ty++)
        {
            for (var tx = 0; tx <= 1; tx++)
            {
                var layer = NavBytes.Layer.Open(tx, ty, TileCells, CellSize);
                var heights = new byte[TileCells * TileCells];
                var blocked = new List<(int X, int Y)>();
                for (var y = 0; y < TileCells; y++)
                {
                    for (var x = 0; x < TileCells; x++)
                    {
                        var (column, row) = ((tx * TileCells) + x, (ty * TileCells) + y);
                        heights[x + (y * TileCells)] = row >= -71 ? UpperRise : (byte)0;
                        var inRoom = column is >= 20 and <= 40 && row is >= 7 and <= 20;
                        var roomWall = column is >= 19 and <= 41 && row is >= 5 and <= 21 && !inRoom;
                        if (room && inRoom)
                        {
                            heights[x + (y * TileCells)] = RoomRise;
                        }
                        if (row is >= -82 and <= -72 || (room && roomWall))
                        {
                            blocked.Add((x, y));
                        }
                    }
                }
                layer = layer with
                {
                    Heights = heights,
                    Min = Origin + new Vector3(tx * TileCells * CellSize, YardFloor, ty * TileCells * CellSize),
                };
                foreach (var (x, y) in blocked)
                {
                    layer = layer.Blocked(x, y);
                }
                layers.Add(layer);
            }
        }
        return new(NavMeshFile.Parse(NavBytes.File(
            layers.Select(l => l.Entry()), cellSize: CellSize, tileCells: TileCells, climb: 50, origin: Origin))!);
    }
}
