namespace Metaphor.Features.Field.Tests;

/// <summary>The warship's deck doors (#2345): on map 215 the game marks dungeon row 57 (top flag <c>0x3c45</c>) past
/// <c>door3</c> into map 216, and on map 217 row 58 (<c>0x3c46</c>) past its <c>door3</c> into map 218; either room's
/// entry sets <c>0x3c47</c>. The other deck has no marker for that row, so the shipped
/// <c>data/objectives/waypoints.json</c> drafts that deck's own <c>door3</c> (game build 548ddc95,
/// docs/findings/chapter7-story-steps-static.md, "The deck doors").</summary>
[Trait("Category", "Unit")]
public sealed class WarshipDraftsTests
{
    private const int Port = 215;
    private const int Starboard = 217;

    // Field objective row 49 is current: its flag is the highest set of the made-up rows.
    private static readonly List<MainMissionRow> Rows =
        [.. Enumerable.Range(0, 50).Select(row => new MainMissionRow(MainMissionFlags.First + row, $"A{row}"))];

    private readonly HashSet<int> set = [MainMissionFlags.First + 49, 0x3c44];

    private ObjectiveGuide Shipped()
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        return new(
            flag => set.Contains(flag), () => Rows,
            map => map switch { Port => (156, 5), Starboard => (156, 7), _ => null },
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }

    // From the deck's west end, where map 214's door lands.
    private static (float X, float Z)? Target(ObjectiveGuide guide, int map) =>
        guide.Find(map, new(-229, 0, 0, 0)).Target is { } target ? (target.Unit.X, target.Unit.Z) : null;

    [Fact]
    public void WithRow58OnThePortDeckOLeadsToItsDoorIntoMap216()
    {
        set.UnionWith([0x3c45, 0x3c46]);

        Assert.Equal((11177f, -3002f), Target(Shipped(), Port));
    }

    [Fact]
    public void WithRow57OnTheStarboardDeckOLeadsToItsDoorIntoMap218()
    {
        set.Add(0x3c45);

        Assert.Equal((11177f, 3002f), Target(Shipped(), Starboard));
    }

    // Before the deck's own flag, the game's marker for the row leads (#57 on map 215), not the other deck's door.
    [Fact]
    public void BeforeItsRowsFlagNeitherDoorLeads()
    {
        Assert.Null(Target(Shipped(), Starboard));
        set.Add(0x3c45);
        Assert.Null(Target(Shipped(), Port));
    }

    [Fact]
    public void OnceARoomsEntrySets0x3c47NeitherDoorLeads()
    {
        set.UnionWith([0x3c45, 0x3c46, 0x3c47]);

        Assert.Null(Target(Shipped(), Port));
        Assert.Null(Target(Shipped(), Starboard));
    }
}
