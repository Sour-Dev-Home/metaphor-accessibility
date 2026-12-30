using System.Numerics;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The side paths (#2170): openings, forks and dead ends said while walking, read from made-up walk cells. Each
/// grid is drawn as seen from above, one character a 50-unit cell, '.' walkable and '#' not; the walker walks up the
/// page, and the page's left is the walker's left (the grid is mirrored into the game's frame, where facing +z, +x is on
/// the left: <see cref="CameraFrame"/>). The corridors are the walkable strip the agent radius leaves, three cells wide.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SidePathsTests
{
    private const float Cell = 50;
    private const int Middle = 7;

    private static readonly string[] Branches =
    [
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######.........",
        "######.........",
        "######.........",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        ".........######",
        ".........######",
        ".........######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
    ];

    private static readonly string[] TJunction =
    [
        "###############",
        "###############",
        "###############",
        "...............",
        "...............",
        "...............",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
    ];

    // Longer than SidePaths.SmallFloor, so it is no small room.
    private static readonly string[] DeadEnd =
    [
        "###############",
        "###############",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
    ];

    private static readonly string[] Bend =
    [
        "###############",
        "###############",
        "###############",
        ".........######",
        ".........######",
        ".........######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
    ];

    private readonly NavField field = new();
    private readonly SaidList announcer = new();
    private readonly PlayedCues cues = new();
    private readonly List<string> logged = [];
    private SidePathSound sound = SidePathSound.Words;
    private bool speaking;
    private bool on = true;
    private Task<NavEdges?> edges = Task.FromResult<NavEdges?>(null);
    private int rows;
    private int columns;

    private SidePaths Paths(AreaExits? exits = null) => new(
        field, announcer, cues, () => 1000, () => on, _ => edges, () => speaking, () => sound, logged.Add)
    {
        Exits = exits,
    };

    [Fact]
    public void ACorridorWithABranchOnEachSideSaysEachOpeningOnItsSide()
    {
        Load(Branches);
        var paths = Paths();

        WalkUp(paths, from: 29, to: 7);

        Assert.Equal([SidePaths.LeftText, SidePaths.RightText], Said());
    }

    [Fact]
    public void ATJunctionSaysThePathForksOnce()
    {
        Load(TJunction);
        var paths = Paths();

        WalkUp(paths, from: 20, to: 6);

        Assert.Equal([SidePaths.ForkText], Said());
    }

    [Fact]
    public void ACorridorEndingAheadSaysDeadEndOnce()
    {
        Load(DeadEnd);
        var paths = Paths();

        WalkUp(paths, from: 36, to: 3);

        Assert.Equal([SidePaths.DeadEndText], Said());
    }

    // #2527: said 43 units from a shop's door on 2026-12-30.
    [Theory]
    [InlineData(FieldKind.Door, 100, 0, false)]
    [InlineData(FieldKind.Door, 400, 0, true)]
    [InlineData(FieldKind.Door, 100, 500, true)]
    [InlineData(FieldKind.Person, 100, 0, true)]
    public void AFloorEndingAtADoorIsNoDeadEnd(FieldKind kind, float past, float up, bool said)
    {
        Load(DeadEnd);
        var end = Ground(2, Middle);
        field.Units = [new(kind, end.X, up, end.Y + 25 + past)];
        var paths = Paths();

        WalkUp(paths, from: 36, to: 3);

        Assert.Equal(said ? [SidePaths.DeadEndText] : [], Said());
    }

    [Theory]
    [InlineData(200, 0, 0, null, false)]
    [InlineData(400, 0, 0, null, true)]
    // The far end of a wide one, its middle well off.
    [InlineData(200, 1500, 0, null, false)]
    // On another level.
    [InlineData(200, 0, 500, null, true)]
    // Shut by its story flag.
    [InlineData(200, 0, 0, 7, true)]
    public void AFloorEndingAtAnOpenExitIsNoDeadEnd(float past, float aside, float up, int? requires, bool said)
    {
        Load(DeadEnd);
        var end = Ground(2, Middle);
        FieldExit exit = new(
            "way", end.X + aside, up, end.Y + 25 + past, new(2, 0), requires, Box: new(2 * aside, 0, 0));
        var paths = Paths(new AreaExits(_ => [exit], _ => null, _ => false));

        WalkUp(paths, from: 36, to: 3);

        Assert.Equal(said ? [SidePaths.DeadEndText] : [], Said());
    }

    // #2527: a shop's floor, a strip between the counter and the wall.
    [Fact]
    public void ASmallRoomsWallIsNoDeadEnd()
    {
        Load([.. DeadEnd.Take(26), "###############"]);
        var paths = Paths();

        WalkUp(paths, from: 24, to: 3);

        Assert.Empty(Said());
    }

    [Fact]
    public void ABendIsNeitherAnOpeningNorADeadEnd()
    {
        Load(Bend);
        var paths = Paths();

        WalkUp(paths, from: 16, to: 7);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnOpenRoomStaysQuietRightUpToItsWalls()
    {
        Load([.. Enumerable.Repeat("###############", 1), .. Enumerable.Repeat("...............", 24),
            .. Enumerable.Repeat("###############", 1)]);
        var paths = Paths();

        WalkUp(paths, from: 24, to: 1);
        Walk(paths, row: 12, column: 2);
        Walk(paths, row: 12, column: 12);

        Assert.Empty(Said());
    }

    [Fact]
    public void ASpotSaidIsNotSaidAgainUntilThePlayerHasLeftIt()
    {
        // The branches' corridor, run on 14 rows further down so its far end is out of reach.
        Load([.. Branches, .. Enumerable.Repeat(Branches[^1], 14)]);
        var paths = Paths();

        WalkUp(paths, from: 41, to: 19);
        // Back a few steps, then on past the opening again: still near it.
        WalkDown(paths, from: 19, to: 23);
        WalkUp(paths, from: 23, to: 19);
        Assert.Equal([SidePaths.LeftText], Said());

        // Down more than LeaveUnits from the spot and back: left, so it is said again.
        WalkDown(paths, from: 19, to: 33);
        WalkUp(paths, from: 33, to: 19);
        Assert.Equal([SidePaths.LeftText, SidePaths.LeftText], Said());
    }

    [Fact]
    public void NothingIsSaidWhileSpeechPlaysAndTheOpeningIsSaidOnceItStops()
    {
        Load(Branches);
        var paths = Paths();
        speaking = true;

        WalkUp(paths, from: 29, to: 21);
        Assert.Empty(Said());

        speaking = false;
        WalkUp(paths, from: 21, to: 19);
        Assert.Equal([SidePaths.LeftText], Said());
    }

    [Fact]
    public void NothingIsSaidOutOfFreeRoamOrWhenOff()
    {
        Load(Branches);
        var paths = Paths();
        field.Roaming = false;
        WalkUp(paths, from: 29, to: 7);
        field.Roaming = true;
        on = false;
        WalkUp(paths, from: 29, to: 7);

        Assert.Empty(Said());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APropTheCellsDoNotHoldIsNotADeadEnd(bool inTheCells)
    {
        // A box across the corridor at rows 3 to 5, as the mine's props
        // (docs/findings/mine-props-not-in-walk-cells-static.md): only cells the walk map leaves out make a dead end,
        // so the same box missing from the cells is walked toward in silence.
        var grid = Enumerable.Repeat(Branches[^1], 40).ToArray();
        if (inTheCells)
        {
            grid[3] = grid[4] = grid[5] = "###############";
        }
        Load(grid);
        var paths = Paths();

        WalkUp(paths, from: 13, to: 9);

        Assert.Equal(inTheCells ? [SidePaths.DeadEndText] : [], Said());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.45)]
    public void ASlantedBendOrASkewedWalkIsNotADeadEnd(double skew)
    {
        // A corridor that steps one cell right every two rows (a slanted bend) above a straight run; walked straight
        // up, or with the way walked turned 0.45 rad (about 26 degrees) off it, the line leaves the floor early.
        string[] grid =
        [
            "#########...###", "#########...###", "########...####", "########...####", "#######...#####",
            "#######...#####", "######...######", "######...######", "######...######", "######...######",
            "######...######", "######...######", "######...######", "######...######", "######...######",
        ];
        Load(grid);
        var paths = Paths();
        var start = Ground(14, Middle);
        var walked = new Vector2((float)Math.Sin(skew), (float)Math.Cos(skew));
        for (var step = 0; step <= 5; step++)
        {
            var at = start + (walked * step * 100);
            field.Pose = new(at.X, 0, at.Y, 0, CameraHeading: 0);
            paths.Keys([]);
        }

        Assert.DoesNotContain(SidePaths.DeadEndText, Said());
    }

    [Fact]
    public void AsACueAnOpeningPlaysFromItsSideAndADeadEndInTheMiddle()
    {
        sound = SidePathSound.Cue;
        Load(Branches);
        var paths = Paths();

        WalkUp(paths, from: 29, to: 7);

        Assert.Empty(Said());
        Assert.Equal([Cue.SidePath, Cue.SidePath], cues.Played.Select(p => p.Cue));
        Assert.True(cues.Played[0].Pan < 0);
        Assert.True(cues.Played[1].Pan > 0);

        cues.Played.Clear();
        Load(DeadEnd);
        var again = Paths();
        WalkUp(again, from: 20, to: 3);
        Assert.Equal([(Cue.DeadEnd, 0.0)], cues.Played);
    }

    [Fact]
    public void TheCueFollowsTheCameraNotTheWalk()
    {
        sound = SidePathSound.Cue;
        Load(Branches);
        var paths = Paths();

        // The camera looks back down the corridor while the player walks up it: the left opening is on the screen's
        // right.
        WalkUp(paths, from: 29, to: 19, camera: Math.PI);

        Assert.Single(cues.Played);
        Assert.True(cues.Played[0].Pan > 0);
    }

    [Fact]
    public void AFindIsWrittenToTheLog()
    {
        Load(TJunction);
        var paths = Paths();

        WalkUp(paths, from: 20, to: 6);

        Assert.Contains(logged, line => line.StartsWith("sidePaths: map=1 Fork", StringComparison.Ordinal));
    }

    private List<string> Said() => [.. announcer.Said.Select(a => a.Text)];

    private void WalkUp(SidePaths paths, int from, int to, double camera = 0)
    {
        for (var row = from; row >= to; row -= 2)
        {
            Walk(paths, row, Middle, camera);
        }
    }

    private void WalkDown(SidePaths paths, int from, int to)
    {
        for (var row = from; row <= to; row += 2)
        {
            Walk(paths, row, Middle);
        }
    }

    private void Walk(SidePaths paths, int row, int column, double camera = 0)
    {
        field.Pose = At(row, column, camera);
        // Each keyboard read looks ahead, and hands every key on.
        Assert.Equal([42], paths.Keys([42]));
    }

    private FieldPose At(int row, int column, double camera = 0)
    {
        var ground = Ground(row, column);
        return new(ground.X, 0, ground.Y, 0, CameraHeading: camera);
    }

    // A cell's centre (x, z): rows counted down the page, columns mirrored so the page's left is +x.
    private Vector2 Ground(int row, int column) =>
        new(((columns - 1 - column) * Cell) + (Cell / 2), ((rows - 1 - row) * Cell) + (Cell / 2));

    private bool Walkable(Vector2 point) =>
        edges.Result!.Floor!(new Vector3(point.X, 0, point.Y), SidePaths.FloorHeight);

    private void Load(string[] grid)
    {
        rows = grid.Length;
        columns = grid[0].Length;
        var size = Math.Max(rows, columns);
        var layer = NavBytes.Layer.Open(0, 0, size, Cell);
        for (var x = 0; x < size; x++)
        {
            for (var z = 0; z < size; z++)
            {
                var row = rows - 1 - z;
                var column = columns - 1 - x;
                if (row < 0 || column < 0 || grid[row][column] != '.')
                {
                    layer = layer.Blocked(x, z);
                }
            }
        }
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([layer.Entry()], Cell, tileCells: size))!);
        edges = Task.FromResult<NavEdges?>(NavEdges.Of(graph));
    }

    private sealed class PlayedCues : ICuePlayer
    {
        public List<(Cue Cue, double Pan)> Played { get; } = [];

        public void Play(Cue cue) => Played.Add((cue, 0));

        public void Play(Cue cue, double pan) => Played.Add((cue, pan));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
