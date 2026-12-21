using System.Text.Json;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The walk's trace (#2401): <c>--trace</c> writes a line a step with its map, position and event, and a file for
/// each map visited, from what the walk's session already kept. Hand-made test maps only.</summary>
[Trait("Category", "Unit")]
public sealed class WalkTraceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "walk-trace-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private List<JsonElement> Trace(string map, string fixture)
    {
        using var field = VirtualField.Start(TestMaps.All[map]);
        var session = new WalkSession(field, 20_000);
        var player = new FollowTheModPlayer();
        player.Play(session);
        new WalkTrace(folder).Write(WalkSummary.Of(fixture, player.Name, session), session);
        return [.. File.ReadAllLines(Path.Combine(folder, WalkTrace.Slug(fixture) + ".jsonl")).Select(line => JsonDocument.Parse(line).RootElement)];
    }

    [Fact]
    public void AFailedWalkIsAWalkLineThenItsStepsWithBumpsAndWhyItFailed()
    {
        var lines = Trace("bend-broken", "flag 0x1");

        Assert.Equal("walk", lines[0].GetProperty("event").GetString());
        Assert.False(lines[0].GetProperty("reached").GetBoolean());
        Assert.Contains("walls", lines[0].GetProperty("why").GetString(), StringComparison.Ordinal);
        Assert.Equal("flag 0x1", lines[0].GetProperty("text").GetString());
        Assert.Equal("start", lines[1].GetProperty("event").GetString());
        Assert.Equal("end", lines[^1].GetProperty("event").GetString());
        Assert.Equal(Enumerable.Range(0, lines.Count), lines.Select(line => line.GetProperty("n").GetInt32()));
        Assert.Contains(lines, line => line.GetProperty("event").GetString() == "bump");
        Assert.All(lines, line => Assert.True(line.TryGetProperty("map", out _) && line.TryGetProperty("x", out _) && line.TryGetProperty("z", out _)));
    }

    [Fact]
    public void MovesAreThinnedToAStepsDistanceOnTheSameMap()
    {
        var moves = Trace("bend", "row 1").Where(line => line.GetProperty("event").GetString() == "move").ToList();

        Assert.NotEmpty(moves);
        for (var i = 1; i < moves.Count; i++)
        {
            var (dx, dz) = (moves[i].GetProperty("x").GetSingle() - moves[i - 1].GetProperty("x").GetSingle(),
                moves[i].GetProperty("z").GetSingle() - moves[i - 1].GetProperty("z").GetSingle());
            Assert.True(MathF.Sqrt((dx * dx) + (dz * dz)) >= WalkTrace.MoveUnits - 1, $"moves {i - 1} and {i} are too close");
        }
    }

    [Fact]
    public void AReachedWalkEndsWithTheGoalReachedBeforeItsEnd()
    {
        var lines = Trace("square", "row 7");

        Assert.True(lines[0].GetProperty("reached").GetBoolean());
        Assert.Equal("reached", lines[^2].GetProperty("event").GetString());
        Assert.Equal("end", lines[^1].GetProperty("event").GetString());
    }

    [Fact]
    public void EachMapVisitedGetsAFileWithItsGroundAndThings()
    {
        Trace("square", "row 7");

        using var inn = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "map-3.json")));
        Assert.Equal("Market Square", inn.RootElement.GetProperty("name").GetString());
        Assert.Equal(1, inn.RootElement.GetProperty("rects").GetArrayLength());
        Assert.Equal(2, inn.RootElement.GetProperty("things").GetArrayLength());
        Assert.Equal("door", inn.RootElement.GetProperty("things")[0].GetProperty("kind").GetString());
    }

    [Fact]
    public void ABumpRunCloseInTimeIsOneStop()
    {
        var lines = Trace("bend-broken", "flag 0x2");

        var bumps = lines.Where(line => line.GetProperty("event").GetString() == "bump").ToList();
        for (var i = 1; i < bumps.Count; i++)
        {
            Assert.True(bumps[i].GetProperty("ms").GetInt64() - bumps[i - 1].GetProperty("ms").GetInt64() > WalkTrace.BumpMilliseconds
                || bumps[i].GetProperty("map").GetInt32() != bumps[i - 1].GetProperty("map").GetInt32()
                || lines.Any(line => line.GetProperty("n").GetInt32() > bumps[i - 1].GetProperty("n").GetInt32() &&
                    line.GetProperty("n").GetInt32() < bumps[i].GetProperty("n").GetInt32() && line.GetProperty("event").GetString() != "move"));
        }
    }

    [Fact]
    public void TheNameOfAWalkMakesItsFile() => Assert.Equal("flag-0x3c0c", WalkTrace.Slug("flag 0x3c0c"));

    [Fact]
    public void TheCommandLineSaysWhereTheTraceGoes() => Assert.Contains("--trace <dir>", SweepCommand.Usage, StringComparison.Ordinal);
}
