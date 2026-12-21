using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;
using Metaphor.GuidanceDemo;
using Xunit.Abstractions;

namespace Metaphor.Features.Field.Tests;

/// <summary>The "try it blind" demo's hero levels (#2408), traced from maps 187, 215 and 223 by
/// <see cref="DemoLevelsRun"/>: the API plans from the start to every target, and a visitor walking that route at the
/// page's pace, one 50 ms tick at a time, hears the beacon say they've arrived. Map 223's route keeps out of its
/// jump-off spots.</summary>
[Trait("Category", "Unit")]
public sealed class HeroLevelTests(ITestOutputHelper output)
{
    /// <summary>The page's walking pace, game units a second (<c>WalkPerSecond</c> in the page's <c>demo.js</c>).</summary>
    private const double WalkPerSecond = 200;

    private const int TickMs = 50;

    private static readonly string Folder =
        Path.Combine(ObjectiveDataTests.RepositoryRoot(), "tools", "Metaphor.GuidanceDemo", "levels");

    public static TheoryData<string, string> Targets()
    {
        var data = new TheoryData<string, string>();
        foreach (var spec in DemoLevelsRun.Levels)
        {
            foreach (var target in spec.Targets)
            {
                data.Add(spec.File, target.Id);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Targets))]
    public void TheApiPlansFromTheStartAndAWalkAlongItArrives(string file, string id)
    {
        var json = File.ReadAllText(Path.Combine(Folder, file));
        var level = DemoLevel.Parse(json);
        var api = new GuidanceApi();
        api.Load(json);
        var start = new Vector3(level.Start.X, level.Start.Y, level.Start.Z);

        using var planned = JsonDocument.Parse(api.Plan(start.X, start.Y, start.Z, id));
        var root = planned.RootElement;
        Assert.Equal("Found", root.GetProperty("outcome").GetString());
        var corners = root.GetProperty("corners").EnumerateArray().Select(Point).ToList();
        var hops = root.GetProperty("crossings").EnumerateArray().Select(c => c.GetProperty("corner").GetInt32()).ToHashSet();

        var floors = Floors(json, level);
        // Every step is on a walkable cell of the floor the visitor is on, as the page lets them walk.
        var walk = Walk(start, corners, hops, floors);
        Assert.All(walk, pose => Assert.True(floors.Walkable(pose), $"off the floor at {pose}"));
        // Map 223's jump-off spots: the route keeps out of each one's real box (the level's box less what it was
        // widened by), on its floor; the walk keeps out of the widened one as the page does.
        var spots = level.Links.JumpOffs
            .Select(b => b with { Half = b.Half - new Vector2(DemoLevelExport.WidenCells * floors.Size) }).ToList();
        Assert.DoesNotContain(walk, pose =>
            spots.Exists(b => b.Covers(pose.X, pose.Z, 0) && MathF.Abs(pose.Y - b.Base) <= b.Vertical));

        var name = level.Thing(id)!.Unit.Name;
        var heard = new List<string>();
        heard.AddRange(Texts(api.Guide(id, 0)));
        var heading = level.Start.Heading;
        var arrived = -1;
        for (var i = 0; i < walk.Count + 40 && arrived < 0; i++)
        {
            var pose = walk[Math.Min(i, walk.Count - 1)];
            if (i > 0 && i < walk.Count && Vector2.Distance(new(pose.X, pose.Z), new(walk[i - 1].X, walk[i - 1].Z)) > 1)
            {
                heading = Math.Atan2(pose.X - walk[i - 1].X, pose.Z - walk[i - 1].Z);
            }
            var lines = Texts(api.Tick(i * TickMs, pose.X, pose.Y, pose.Z, heading));
            heard.AddRange(lines);
            arrived = lines.Contains($"Reached {name}") ? i : -1;
        }

        output.WriteLine($"{file} {id}: {walk.Count * TickMs / 1000.0:0} s, {corners.Count} corners, " +
            $"{hops.Count} crossings; heard: {string.Join(" | ", heard)}");
        Assert.True(arrived >= 0, $"never arrived; heard: {string.Join(" | ", heard)}");
        // A 1 to 3 minute walk at the page's pace, at least for the walk along the route.
        Assert.InRange(arrived * TickMs / 1000.0, 20, 180);
    }

    [Fact]
    public void WithoutItsClimbTheCisternsRouteDownTakesFalseStairsNotTheLadder()
    {
        var json = File.ReadAllText(Path.Combine(Folder, "cistern.json"));
        var climb = JsonDocument.Parse(json).RootElement.GetProperty("climb").GetSingle();
        var plain = json.Replace($"\"climb\": {climb:0.0}", "\"climb\": 40", StringComparison.Ordinal);
        var api = new GuidanceApi();

        api.Load(json);
        using var raised = JsonDocument.Parse(api.Plan(6348, -647, -805, "chest"));
        api.Load(plain);
        using var low = JsonDocument.Parse(api.Plan(6348, -647, -805, "chest"));

        Assert.NotEqual(json, plain);
        Assert.Equal("Ladder", Assert.Single(raised.RootElement.GetProperty("crossings").EnumerateArray()).GetProperty("kind").GetString());
        Assert.Empty(low.RootElement.GetProperty("crossings").EnumerateArray());
    }

    [Fact]
    public void EveryLevelIsWrittenAndPinnedToTheBuild()
    {
        foreach (var spec in DemoLevelsRun.Levels)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, spec.File)));
            var root = json.RootElement;
            Assert.Equal(GeometryJson.Build, root.GetProperty("build").GetString());
            Assert.Equal(DemoLevelsRun.Source, root.GetProperty("source").GetString());
            Assert.Equal(spec.Map, root.GetProperty("map").GetInt32());
            Assert.Equal(spec.Targets.Select(t => t.Id),
                root.GetProperty("things").EnumerateArray().Select(t => t.GetProperty("id").GetString()));
        }
    }

    // The visitor's position every tick: along the route at the page's pace, sliding along a wall the way cuts past and
    // kept out of jump-off spots as the page does, and at a crossing's spot straight to its landing, as the page moves
    // them at a ladder. A jump that starts by itself does so as the page starts it, within its reach: it must be the
    // route's own next one.
    private static List<Vector3> Walk(Vector3 start, List<Vector3> corners, HashSet<int> hops, PageFloors floors)
    {
        var step = (float)(WalkPerSecond * TickMs / 1000);
        var walk = new List<Vector3> { start };
        var at = start;
        for (var i = 0; i < corners.Count; i++)
        {
            var to = corners[i];
            if (i > 0 && hops.Contains(i - 1))
            {
                at = to;
                walk.Add(at);
                continue;
            }
            to = to with { Y = at.Y };
            var jumped = false;
            for (var ticks = 0; Vector3.Distance(at, to) > step && !jumped; ticks++)
            {
                Assert.True(ticks < 10_000, $"stuck at {at} on the way to {to}");
                at = floors.Step(at, Vector3.Normalize(to - at) * step);
                walk.Add(at);
                if (floors.AutoJumpAt(at) is { } spot)
                {
                    // The route's next crossing (a spot may be listed twice: the leg's end and the crossing's corner).
                    var corner = hops.Where(h => h >= i - 1).DefaultIfEmpty(-1).Min();
                    Assert.True(corner >= 0 && Vector3.Distance(corners[corner], spot.At) < 1,
                        $"an unplanned jump at {at}, spot {spot.At}");
                    (i, jumped) = (corner, true);
                }
            }
            if (!jumped && floors.Walkable(to))
            {
                at = to;
                walk.Add(at);
            }
        }
        return walk;
    }

    private static PageFloors Floors(string json, DemoLevel level)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new(Point(root.GetProperty("origin")), root.GetProperty("cellSize").GetSingle(),
            [.. root.GetProperty("floors").EnumerateArray().Select(f => (f.GetProperty("height").GetSingle(),
                f.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToList()))],
            [.. level.Links.JumpOffs], [.. level.Links.Crossings.Where(c => c.Kind == CrossingKind.AutoJump)]);
    }

    // A level's floors as the page walks them, with its jump-off spots (demo.js offTheEdge) and auto-jumps (autoJump).
    private sealed record PageFloors(
        Vector3 Origin, float Size, List<(float Height, List<string> Rows)> Floors, List<GroundBox> Edges,
        List<ActionCrossing> Jumps)
    {
        // The auto-jump whose reach the visitor at this point is within, on their floor, or null.
        public ActionCrossing? AutoJumpAt(Vector3 at) =>
            Jumps.Where(j => j.At.Y == at.Y && Vector2.Distance(new(j.At.X, j.At.Z), new(at.X, at.Z)) <= j.Reach)
                .Cast<ActionCrossing?>().FirstOrDefault();

        // One step as the page takes it (demo.js move): straight on, or else along whichever of the two axes is open.
        public Vector3 Step(Vector3 at, Vector3 by)
        {
            foreach (var to in new[] { at + by, at + (by with { Z = 0 }), at + (by with { X = 0 }) })
            {
                if (Walkable(to) && !Edges.Exists(b => b.Base == to.Y && b.Covers(to.X, to.Z, 0)))
                {
                    return to;
                }
            }
            return at;
        }

        // The page's own test (demo.js walkable): the cell under the point on the floor at its exact height.
        public bool Walkable(Vector3 at)
        {
            var (column, row) = ((int)MathF.Floor((at.X - Origin.X) / Size), (int)MathF.Floor((at.Z - Origin.Z) / Size));
            return Floors.Exists(f => f.Height == at.Y && row >= 0 && row < f.Rows.Count && column >= 0 &&
                column < f.Rows[row].Length && f.Rows[row][column] == '.');
        }
    }

    private static List<string> Texts(string answer)
    {
        using var json = JsonDocument.Parse(answer);
        return [.. json.RootElement.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("text").GetString()!)];
    }

    private static Vector3 Point(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
}
