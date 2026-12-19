using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The edges beside a side path (#2217): an opening's words name a drop, or the game's own way down, beside
/// its branch, from made-up walk cells and made-up edges data. The grid is drawn as in <see cref="SidePathsTests"/>:
/// one character a 50-unit cell, the walker walking up the page along the middle column, the page's left the walker's
/// left (+x). The branch on the left runs from x 450 to x 750 between z 1000 and z 1150.</summary>
[Trait("Category", "Unit")]
public sealed class SidePathEdgesTests
{
    private const float Cell = 50;
    private const int Middle = 7;

    private static readonly string[] LeftBranch =
    [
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
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
        "######...######",
    ];

    // The left branch mirrored: a branch on the right, from x 450 to x 0.
    private static readonly string[] RightBranch =
    [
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

    // A second branch on the left, z 1450 to 1600, above the first.
    private static readonly string[] TwoBranches =
    [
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
    private readonly List<string> logged = [];
    private bool drops = true;
    private bool usable = true;
    private SidePathSound sound = SidePathSound.Words;
    private EdgePlaces places = EdgePlaces.None;
    private Task<NavEdges?> edges = Task.FromResult<NavEdges?>(null);
    private string[] grid = LeftBranch;

    // A fall ledge along the branch's far side, at z 1200, its way out +z: away from the branch.
    private static LedgeLine AlongTheBranch(LedgeBand band = LedgeBand.Fall, float outZ = 1) =>
        new([new(450, 0, 1200), new(550, 0, 1200), new(650, 0, 1200)], new(0, outZ), band);

    private static ActionCrossing JumpDownAt(int? flag = null) =>
        new(new(550, 0, 1200), new(550, -300, 1400), 100, flag, CrossingKind.JumpDown);

    private SidePaths Paths() => new(
        field, announcer, new SilentCues(), () => 1000, () => true, _ => edges, () => false,
        () => sound, logged.Add,
        new SidePathEdges(() => drops, _ => Task.FromResult<EdgePlaces?>(places), _ => usable));

    [Fact]
    public void ASidePathWithADropBesideItSaysTheDrop()
    {
        places = new([AlongTheBranch()], [], []);

        Walk();

        Assert.Equal(["Opening on the left, drop beside it"], Said());
        Assert.Contains(logged, line => line.Contains("ledge:0 \"drop\" beside", StringComparison.Ordinal));
    }

    [Fact]
    public void ASidePathWithNoDropBesideItSaysTheOpeningAlone()
    {
        // A ledge on the corridor's right, behind the opening's side, and one far up the corridor: neither beside it.
        places = new([new([new(200, 0, 300), new(200, 0, 600)], new(-1, 0)), new([new(375, 0, 1550)], new(0, 1))],
            [], []);

        Walk();

        Assert.Equal([SidePaths.LeftText], Said());
    }

    [Fact]
    public void AStoryDropBesideASidePathIsSaidAsTheWayDown()
    {
        places = new([AlongTheBranch()], [], [JumpDownAt()]);

        Walk();

        Assert.Equal(["Opening on the left, jump down beside it"], Said());
    }

    [Fact]
    public void AStoryDropWaitingForAFlagNotSetIsADropBesideIt()
    {
        places = new([AlongTheBranch()], [], [JumpDownAt(flag: 77)]);
        usable = false;

        Walk();

        Assert.Equal(["Opening on the left, drop beside it"], Said());
    }

    [Fact]
    public void WithTheDropCalloutsOffOrNoDataTheOpeningIsSaidAlone()
    {
        places = new([AlongTheBranch()], [], []);
        drops = false;
        Walk();

        drops = true;
        places = EdgePlaces.None;
        Walk();

        Assert.Equal([SidePaths.LeftText, SidePaths.LeftText], Said());
    }

    [Theory]
    [InlineData(LedgeBand.High, "high drop")]
    [InlineData(LedgeBand.Open, "edge")]
    public void TheBandNamesTheDrop(LedgeBand band, string words)
    {
        var edge = EdgeCalloutScan.BesidePath(
            new([AlongTheBranch(band)], [], []), new(375, 1025), 0, new(1, 0), _ => true);

        Assert.Equal(words, edge?.Text);
    }

    [Fact]
    public void ADropBesideASidePathOnTheRightIsSaid()
    {
        grid = RightBranch;
        places = new([new([new(300, 0, 1200), new(200, 0, 1200), new(100, 0, 1200)], new(0, 1))], [], []);

        Walk();

        Assert.Equal(["Opening on the right, drop beside it"], Said());
    }

    [Fact]
    public void InCuesNoDropBesideIsTold()
    {
        sound = SidePathSound.Cue;
        places = new([AlongTheBranch()], [], []);

        Walk();

        Assert.Empty(Said());
        Assert.DoesNotContain(logged, line => line.Contains("beside", StringComparison.Ordinal));
    }

    [Fact]
    public void ALedgeFacingThePathOrOffItsFloorIsNotBesideIt()
    {
        // The path on the ledge's outside (its way out toward the path); a ledge far below the walker's floor.
        EdgePlaces[] none =
        [
            new([AlongTheBranch(outZ: -1)], [], []),
            new([new([new(450, -400, 1200), new(550, -400, 1200)], new(0, 1))], [], []),
            // Facing back down the branch toward the corridor, with the path on its outside.
            new([new([new(525, 0, 1025)], new(-1, 0))], [], []),
            // On the corridor walked, straight ahead: the drop callouts' "Drop ahead", not beside the branch.
            new([new([new(375, 0, 1175)], new(0, 1))], [], []),
        ];

        Assert.All(none, data => Assert.Null(EdgeCalloutScan.BesidePath(data, new(375, 1025), 0, new(1, 0), _ => true)));
    }

    [Fact]
    public void TheSameDropBesideIsSaidOncePerApproach()
    {
        places = new([AlongTheBranch()], [], []);
        var paths = Paths();

        // Up past the opening, back down out of reach of its spot and the drop, and up again: a new approach.
        Walk(paths, 32, 8);
        for (var row = 10; row <= 26; row += 2)
        {
            Step(paths, row);
        }
        Walk(paths, 26, 8);

        Assert.Equal(["Opening on the left, drop beside it", "Opening on the left, drop beside it"], Said());
    }

    [Fact]
    public void ADropAlreadySaidBesideOneSidePathIsNotSaidAgainBesideTheNext()
    {
        // One ledge beside both branches; the player never leaves it between them.
        grid = TwoBranches;
        places = new([new([new(550, 0, 1200), new(550, 0, 1450)], Vector2.Zero)], [], []);
        var paths = Paths();

        Walk(paths, 39, 9);

        Assert.Equal(["Opening on the left, drop beside it", SidePaths.LeftText], Said());
    }

    private List<string> Said() => [.. announcer.Said.Select(a => a.Text)];

    private void Walk()
    {
        var paths = Paths();
        Walk(paths, 32, 8);
    }

    private void Walk(SidePaths paths, int from, int to)
    {
        if (edges.Result is null)
        {
            Load(grid);
        }
        for (var row = from; row >= to; row -= 2)
        {
            Step(paths, row);
        }
    }

    private void Step(SidePaths paths, int row)
    {
        // A cell's centre: columns mirrored so the page's left is +x, rows counted down the page.
        var rows = grid.Length;
        var columns = grid[0].Length;
        field.Pose = new(((columns - 1 - Middle) * Cell) + (Cell / 2), 0, ((rows - 1 - row) * Cell) + (Cell / 2), 0);
        paths.Keys([]);
    }

    private void Load(string[] cells)
    {
        var rows = cells.Length;
        var columns = cells[0].Length;
        var size = Math.Max(rows, columns);
        var layer = NavBytes.Layer.Open(0, 0, size, Cell);
        for (var x = 0; x < size; x++)
        {
            for (var z = 0; z < size; z++)
            {
                var row = rows - 1 - z;
                var column = columns - 1 - x;
                if (row < 0 || column < 0 || cells[row][column] != '.')
                {
                    layer = layer.Blocked(x, z);
                }
            }
        }
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([layer.Entry()], Cell, tileCells: size))!);
        edges = Task.FromResult<NavEdges?>(NavEdges.Of(graph));
    }

    private sealed class SilentCues : Core.Cues.ICuePlayer
    {
        public void Play(Core.Cues.Cue cue)
        {
        }

        public void Play(Core.Cues.Cue cue, double pan)
        {
        }

        public void Hold(Core.Cues.ToneChannel channel, Core.Cues.HeldTone tone)
        {
        }

        public void Silence(Core.Cues.ToneChannel channel)
        {
        }
    }
}
