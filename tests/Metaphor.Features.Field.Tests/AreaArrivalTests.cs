using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The area description on arrival (#1037, testing): with the setting on, an area's description is said once,
/// the first time free roam settles on it, and the areas heard are kept in the config folder, as the doors gone through
/// are. Made-up maps and descriptions.</summary>
[Trait("Category", "Unit")]
public sealed class AreaArrivalTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly MapField field = new();
    private readonly VisitedAreas visited = new(null, _ => { });
    private readonly Dictionary<int, string> descriptions = new() { [7] = "A quiet square.", [8] = "A long hall." };
    private long now;
    private bool on = true;

    [Fact]
    public void TheFirstVisitSaysTheDescriptionOnceFreeRoamSettles()
    {
        var arrival = Arrival();
        field.Roaming = false;
        arrival.Poll();
        field.Roaming = true;
        arrival.Poll();
        now += AreaArrival.SettleMilliseconds - 1;
        arrival.Poll();
        Assert.Empty(Said());

        now += 1;
        arrival.Poll();
        arrival.Poll();

        Assert.Equal(["A quiet square."], Said());
        Assert.True(visited.Visited(7));
    }

    [Fact]
    public void AnAreaVisitedBeforeIsNotDescribedAgain()
    {
        var arrival = Arrival();
        arrival.Poll();
        Arrive(arrival, 8);
        Arrive(arrival, 7);

        Assert.Equal(["A quiet square.", "A long hall."], Said());
    }

    [Fact]
    public void OffNothingIsSaidOrKeptSoTurningItOnLaterStillDescribesTheArea()
    {
        var arrival = Arrival();
        on = false;
        arrival.Poll();
        Assert.Empty(Said());
        Assert.False(visited.Visited(7));

        on = true;
        arrival.Poll();

        Assert.Equal(["A quiet square."], Said());
    }

    [Fact]
    public void AnAreaWithNoDescriptionSaysNothingAndIsNotKeptSoALaterOneIsSaid()
    {
        var arrival = Arrival();
        field.Map = 9;
        arrival.Poll();
        Assert.Empty(Said());
        Assert.False(visited.Visited(9));

        descriptions[9] = "A new room.";
        Arrive(arrival, 7);
        Arrive(arrival, 9);

        Assert.Equal(["A quiet square.", "A new room."], Said());
    }

    [Fact]
    public void TheArrivalQueuesBehindWhatIsBeingSaid()
    {
        Arrival().Poll();

        Assert.False(Assert.Single(announcer.Said).Interrupt);
    }

    [Fact]
    public void EachReadOfTheKeysPollsAndHandsTheKeysOn()
    {
        var arrival = Arrival();

        Assert.Equal([0x41], arrival.Keys([0x41]));
        Assert.Equal(0x1000, arrival.Pad(0, 0x1000, made: true));
        Assert.Equal(["A quiet square."], Said());
    }

    [Fact]
    public void AMarkedAreaIsSavedAndASecondMarkIsNot()
    {
        var saved = new List<string>();
        var store = new VisitedAreas(null, saved.Add);

        Assert.True(store.Mark(7));
        Assert.False(store.Mark(7));

        Assert.Single(saved);
        Assert.Contains("7", saved[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAreasVisitedSurviveARestart()
    {
        var folder = Directory.CreateTempSubdirectory("visited-areas-").FullName;
        try
        {
            var first = VisitedAreas.Load(folder, _ => { });
            first.Mark(7);
            first.Mark(-3);
            await first.WhenSaved();

            var problems = new List<string>();
            var again = VisitedAreas.Load(folder, problems.Add);

            Assert.True(again.Visited(7));
            Assert.True(again.Visited(-3));
            Assert.False(again.Visited(8));
            Assert.Empty(problems);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"maps": ["a"]}""")]
    [InlineData("""{"areas": []}""")]
    public async Task AnUnreadableFileStartsEmptyAndIsKeptAsBad(string content)
    {
        var folder = Directory.CreateTempSubdirectory("visited-areas-").FullName;
        try
        {
            var path = Path.Combine(folder, VisitedAreas.FileName);
            await File.WriteAllTextAsync(path, content);
            var problems = new List<string>();

            var store = VisitedAreas.Load(folder, problems.Add);
            store.Mark(7);
            await store.WhenSaved();

            Assert.True(store.LeftUnread);
            Assert.Equal(content, await File.ReadAllTextAsync(path + ".bad"));
            Assert.Contains(problems, problem => problem.StartsWith("visited areas:", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // A load between maps: free roam ends, the map changes, and free roam holds for the settle time.
    private void Arrive(AreaArrival arrival, int map)
    {
        field.Roaming = false;
        arrival.Poll();
        field.Map = map;
        field.Roaming = true;
        arrival.Poll();
        now += AreaArrival.SettleMilliseconds;
        arrival.Poll();
    }

    private AreaArrival Arrival() => new(
        field, visited, () => on, map => descriptions.GetValueOrDefault(map), announcer, () => now);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class MapField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 7;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => null;
    }
}
