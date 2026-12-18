using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>Auto-walk along the guidance route (#2143), walked in a made-up field: a walk graph of 20-unit cells whose
/// blocked cells are the solid things widened by <see cref="Clearance"/> (the game's cells are where the agent's centre
/// may stand, docs/findings/field-navmesh-files-tile-cache-static.md), a beacon that follows a planned route as the
/// game's does (<see cref="RouteFollower"/>), and a player who walks where the stick points and stops at anything solid,
/// sliding along it as far as the push allows. No game data.</summary>
[Trait("Category", "Unit")]
public sealed class AutoWalkRouteTests
{
    private const int LB = 0x0400;
    private const int Y = 0x1000;
    private const int KeyH = 0x48;
    private const float CellSize = 20;
    private const int Cells = 40;

    // How far the walk graph keeps from a solid thing, as the game's agent radius does.
    private const float Clearance = 40;

    // The player's half-width against solid things.
    private const float Body = 20;

    // Units walked a 50 ms tick: 400 a second.
    private const float Stride = 20;
    private const long Tick = 50;

    [Fact]
    public void ItTurnsAtTheCornerOfTheRouteRatherThanCuttingIntoTheWall()
    {
        // A wall from the bottom edge to z 560 between the start and the target: the route goes over its end.
        var walk = new Walk([new(390, 0, 410, 560)], [], new(200, 0, 200), new(600, 0, 200));

        walk.Run(TimeSpan.FromSeconds(30));

        Assert.True(walk.Arrived, walk.Story());
        Assert.Equal(0, walk.Bumps);
    }

    [Fact]
    public void ItGoesAroundAnObstacleTheWalkDataKnows()
    {
        var walk = new Walk([new(340, 260, 460, 540)], [], new(200, 0, 400), new(600, 0, 400));

        walk.Run(TimeSpan.FromSeconds(30));

        Assert.True(walk.Arrived, walk.Story());
        Assert.Equal(0, walk.Bumps);
    }

    [Fact]
    public void StuckOnABoxTheWalkDataMissesItBacksOffStepsAsideAndPlansAroundIt()
    {
        // The box isn't in the walk graph, so the route runs straight through it.
        var walk = new Walk([], [new(380, 380, 420, 420)], new(200, 0, 400), new(600, 0, 400));

        walk.Run(TimeSpan.FromSeconds(30));

        Assert.True(walk.Arrived, walk.Story());
        Assert.Contains(walk.Notes, line => line.StartsWith("auto-walk stuck at", StringComparison.Ordinal) &&
            line.Contains("backing off, side-stepping left, try 1 of 3", StringComparison.Ordinal));
        Assert.Contains(walk.Notes, line => line.StartsWith("auto-walk planning around", StringComparison.Ordinal));
        Assert.NotEmpty(walk.Avoided);
        Assert.DoesNotContain(AutoWalk.StuckText, walk.Said);
    }

    [Fact]
    public void WithNoWayRoundItStopsAfterItsTriesAndSaysSo()
    {
        // A wall across the whole field that the walk graph misses.
        var walk = new Walk([], [new(380, 0, 420, 800)], new(200, 0, 400), new(600, 0, 400));

        walk.Run(TimeSpan.FromSeconds(60));

        Assert.False(walk.Arrived);
        Assert.False(walk.Auto.Walking);
        Assert.Equal(["Auto-walk on", AutoWalk.StuckText], walk.Said);
        Assert.Equal(RouteSteer.MaxRecoveries,
            walk.Notes.Count(line => line.Contains("backing off", StringComparison.Ordinal)));
        Assert.Equal("auto-walk off: stuck", walk.Notes[^1]);
    }

    [Fact]
    public void WithNoRouteItHeadsWhereTheBeepPointsAsBefore()
    {
        var walk = new Walk([], [], new(200, 0, 400), new(600, 0, 400), routed: false);

        var sticks = walk.Sticks();

        // The target is along +x, on the left of a camera looking along +z: full left.
        Assert.Equal(PadSticks.Rest with { LeftX = 1, LeftY = 128 }, sticks);
        Assert.Equal(["Auto-walk on"], walk.Said);
    }

    [Fact]
    public void WhereTheBeepAimsAwayFromTheRouteItFollowsTheBeep()
    {
        // Over an action crossing the beep points at the landing, not the route's corner (#2054).
        var walk = new Walk([], [], new(200, 0, 400), new(600, 0, 400)) { BeepOverride = Math.PI };

        Assert.Equal(PadSticks.Rest with { LeftX = 128, LeftY = 255 }, walk.Sticks());
    }

    private readonly record struct Box(float MinX, float MinZ, float MaxX, float MaxZ)
    {
        public bool Holds(Vector2 at, float margin) =>
            at.X > MinX - margin && at.X < MaxX + margin && at.Y > MinZ - margin && at.Y < MaxZ + margin;
    }

    // The made-up field, its beacon and the walking player.
    private sealed class Walk : IFieldReads
    {
        private readonly List<Box> solid;
        private readonly WalkGraph graph;
        private readonly Vector3 target;
        private readonly RouteFollower follower = new();
        private readonly bool routed;
        private readonly RecordingAnnouncer announcer = new();
        private Vector3? avoiding;
        private Vector2 at;
        private long now;

        public Walk(Box[] known, Box[] unknown, Vector3 start, Vector3 target, bool routed = true)
        {
            solid = [.. known, .. unknown];
            this.target = target;
            this.routed = routed;
            at = new(start.X, start.Z);
            var layer = NavBytes.Layer.Open(0, 0, Cells, CellSize);
            for (var x = 0; x < Cells; x++)
            {
                for (var z = 0; z < Cells; z++)
                {
                    var centre = new Vector2((x + 0.5f) * CellSize, (z + 0.5f) * CellSize);
                    if (known.Any(box => box.Holds(centre, Clearance)))
                    {
                        layer = layer.Blocked(x, z);
                    }
                }
            }
            graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([layer.Entry()], CellSize, tileCells: Cells))!);
            Plan();
            Auto = new AutoWalk(
                this, Beep, announcer, () => true, () => new WalkBindings(KeyH, LB, Y), () => now,
                guiding: () => true, avoid: Avoid, note: Notes.Add, route: () => routed ? follower.Ahead : []);
            Auto.Pad(0, 0, made: true);
            Auto.Keys([KeyH]);
            Auto.Keys([]);
        }

        public AutoWalk Auto { get; }

        public List<string> Notes { get; } = [];

        public List<Vector3> Avoided { get; } = [];

        public int Bumps { get; private set; }

        public bool Arrived => Vector2.Distance(at, new(target.X, target.Z)) <= 40;

        public double? BeepOverride { get; init; }

        public string[] Said => [.. announcer.Said.Select(said => said.Text)];

        private readonly List<string> trail = [];

        public string Story() => string.Join("; ", trail.TakeLast(20).Concat(Notes));

        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => 1;

        public FieldPose? ReadPose() => new FieldPose(at.X, 0, at.Y, 0, CameraHeading: 0);

        public PadSticks Sticks(bool move = false)
        {
            var sticks = Auto.Sticks(0, 0, PadSticks.Rest);
            if (move)
            {
                Move(sticks);
            }
            return sticks;
        }

        public void Run(TimeSpan limit)
        {
            for (; now < limit.TotalMilliseconds && Auto.Walking && !Arrived; now += Tick)
            {
                Sticks(move: true);
                if (now % 500 == 0)
                {
                    trail.Add($"{now}:({at.X:0},{at.Y:0})");
                }
            }
        }

        // The beacon: follows its route as the game's does, planning again when its follower asks.
        private double? Beep()
        {
            if (BeepOverride is { } fixedBeep)
            {
                return fixedBeep;
            }
            var player = new Vector3(at.X, 0, at.Y);
            var step = follower.Step(player, now);
            if (step.Replan is not null)
            {
                Plan();
                step = follower.Step(player, now);
            }
            var aim = step.Aim ?? target;
            return CameraFrame.Bearing(ReadPose()!.Value, aim.X, aim.Z);
        }

        private void Avoid(Vector3 spot)
        {
            Avoided.Add(spot);
            avoiding = spot;
            Plan();
        }

        private void Plan()
        {
            var map = avoiding is { } spot ? graph.Avoiding(spot, NavRoutePlanner.AvoidRadius) : graph;
            var from = map.NearestCell(new(at.X, 0, at.Y), 100, 8);
            var to = map.NearestCell(target, 100, 8);
            var path = routed && from is { } a && to is { } b ? PathFinder.Path(map, a, b) : null;
            IReadOnlyList<Vector3> corners = path is null ? [] : [.. PathFinder.Corners(map, path).Select(map.Centre), target];
            follower.Accept(
                new RoutePlan(path is null ? RouteOutcome.NoPath : RouteOutcome.Found, corners, "test"),
                new(at.X, 0, at.Y), now);
        }

        // Walks a stride where the left stick points, the camera looking along +z; against something solid, slides
        // along it on whichever axis is free.
        private void Move(PadSticks sticks)
        {
            var x = (sticks.LeftX - 128) / 127.0;
            var y = -(sticks.LeftY - 128) / 127.0;
            if (Math.Abs(x) < 0.01 && Math.Abs(y) < 0.01)
            {
                return;
            }
            var heading = Math.Atan2(-x, y);
            var step = new Vector2((float)Math.Sin(heading), (float)Math.Cos(heading)) * Stride;
            foreach (var next in new[] { at + step, at + new Vector2(step.X, 0), at + new Vector2(0, step.Y) })
            {
                if (!solid.Any(box => box.Holds(next, Body)))
                {
                    if (next != at + step)
                    {
                        Bumps++;
                    }
                    at = next;
                    return;
                }
            }
            Bumps++;
        }
    }
}
