namespace Metaphor.Features.Field.Tests;

/// <summary>The doors gone through (#2169): kept per map id in the config folder, so they survive a restart, as numbers
/// only; and marked as the player leaves a map by a door and comes in by another. Made-up maps and positions.</summary>
[Trait("Category", "Unit")]
public sealed class VisitedExitsTests
{
    [Fact]
    public void ADoorMarkedIsVisitedOnItsMapOnly()
    {
        var saved = new List<string>();
        var visited = new VisitedExits(null, saved.Add);

        Assert.True(visited.Mark(7, 100, 200));
        Assert.False(visited.Mark(7, 110, 190));

        Assert.True(visited.Visited(7, 120, 220));
        Assert.False(visited.Visited(7, 400, 200));
        Assert.False(visited.Visited(8, 100, 200));
        Assert.Single(saved);
    }

    [Fact]
    public async Task TheDoorsVisitedSurviveARestart()
    {
        var folder = Directory.CreateTempSubdirectory("visited-exits-").FullName;
        try
        {
            var first = VisitedExits.Load(folder, _ => { });
            first.Mark(7, 100.5f, -200);
            first.Mark(9, 0, 0);
            await first.WhenSaved();

            var problems = new List<string>();
            var again = VisitedExits.Load(folder, problems.Add);

            Assert.True(again.Visited(7, 100.5f, -200));
            Assert.True(again.Visited(9, 0, 0));
            Assert.False(again.Visited(7, 0, 0));
            Assert.Empty(problems);
            var text = await File.ReadAllTextAsync(Path.Combine(folder, VisitedExits.FileName));
            Assert.DoesNotContain(folder, text, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"maps": {"7": [{"x": "a", "z": 0}]}}""")]
    [InlineData("""{"doors": []}""")]
    public async Task AnUnreadableFileStartsEmptyAndIsKeptAsBad(string content)
    {
        var folder = Directory.CreateTempSubdirectory("visited-exits-").FullName;
        try
        {
            var path = Path.Combine(folder, VisitedExits.FileName);
            await File.WriteAllTextAsync(path, content);
            var problems = new List<string>();

            var visited = VisitedExits.Load(folder, problems.Add);
            visited.Mark(7, 0, 0);
            await visited.WhenSaved();

            Assert.True(visited.LeftUnread);
            Assert.Equal(content, await File.ReadAllTextAsync(path + ".bad"));
            Assert.Contains(problems, problem => problem.StartsWith("visited exits:", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void LeavingByADoorAndComingInByAnotherMarksBoth()
    {
        var game = new MapField { Map = 1, View = MapView(1, Door(1000, 0), Door(5000, 0)) };
        var (visited, visits, clock) = Track(game);
        game.Pose = new(0, 0, 0, 0);
        Settle(visits, clock);
        game.Pose = new(900, 0, 0, 0);
        visits.Poll();

        game.Roaming = false;
        game.Map = 2;
        game.View = MapView(2, Door(-300, 0), Door(-9000, 0));
        game.Pose = new(0, 0, 0, 0);
        visits.Poll();
        game.Roaming = true;
        Settle(visits, clock);

        Assert.True(visited.Visited(1, 1000, 0));
        Assert.False(visited.Visited(1, 5000, 0));
        Assert.True(visited.Visited(2, -300, 0));
        Assert.False(visited.Visited(2, -9000, 0));
    }

    [Fact]
    public void AMapChangeAwayFromAnyDoorMarksNothing()
    {
        var game = new MapField { Map = 1, View = MapView(1, Door(1000, 0)) };
        var (visited, visits, clock) = Track(game);
        game.Pose = new(0, 0, 0, 0);
        Settle(visits, clock);

        game.Map = 2;
        game.View = MapView(2, Door(100, 0));
        Settle(visits, clock);

        Assert.False(visited.Visited(1, 1000, 0));
        Assert.False(visited.Visited(2, 100, 0));
    }

    [Fact]
    public void ANewMapsDoorsWaitForFreeRoamToSettleEvenWhenItNeverEnded()
    {
        var game = new MapField { Map = 1, View = MapView(1, Door(1000, 0)), Pose = new(900, 0, 0, 0) };
        var (visited, visits, clock) = Track(game);
        Settle(visits, clock);
        var before = game.Reads;

        game.Map = 2;
        game.View = MapView(2, Door(0, 0));
        game.Pose = new(100, 0, 0, 0);
        visits.Poll();
        clock.Now += ExitVisits.SettleMilliseconds - 1;
        visits.Poll();
        Assert.Equal(before, game.Reads);

        clock.Now += 1;
        visits.Poll();
        Assert.Equal(before + 1, game.Reads);
        Assert.True(visited.Visited(2, 0, 0));
    }

    [Fact]
    public void WithTheSettingOffNothingIsReadOrMarked()
    {
        var game = new MapField { Map = 1, View = MapView(1, Door(100, 0)), Pose = new(0, 0, 0, 0) };
        var on = false;
        var visited = new VisitedExits(null, _ => { });
        long now = 0;
        var visits = new ExitVisits(game, visited, () => on, () => now);

        visits.Poll();
        now += ExitVisits.SettleMilliseconds;
        visits.Poll();
        game.Map = 2;
        visits.Poll();

        Assert.Equal(0, game.Reads);
        Assert.False(visited.Visited(1, 100, 0));
    }

    private static (VisitedExits Visited, ExitVisits Visits, Clock Clock) Track(MapField game)
    {
        var visited = new VisitedExits(null, _ => { });
        var clock = new Clock();
        return (visited, new ExitVisits(game, visited, () => true, () => clock.Now), clock);
    }

    // Free roam held past the settle time, polled before and after.
    private static void Settle(ExitVisits visits, Clock clock)
    {
        visits.Poll();
        clock.Now += ExitVisits.SettleMilliseconds;
        visits.Poll();
    }

    private static FieldView MapView(int map, params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: map);

    private static FieldUnit Door(float x, float z) => new(FieldKind.Door, x, 0, z);

    private sealed class Clock
    {
        public long Now { get; set; }
    }

    private sealed class MapField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; }

        public FieldView? View { get; set; }

        public FieldPose? Pose { get; set; }

        public int Reads { get; private set; }

        public bool InFreeRoam() => Roaming;

        public FieldView? Read()
        {
            Reads++;
            return View;
        }

        public int? MapId() => Map;

        public FieldPose? ReadPose() => Pose;
    }
}
