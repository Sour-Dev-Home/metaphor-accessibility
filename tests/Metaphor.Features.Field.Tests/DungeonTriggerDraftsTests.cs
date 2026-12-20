namespace Metaphor.Features.Field.Tests;

/// <summary>Two dungeon floors whose game marker stands away from the walk-in or door that sets the next dungeon flag
/// (#2369, #2370; game build 548ddc95, <c>out/sf/story-events.json</c> and <c>data/fields/maps/</c>). The shipped
/// <c>data/objectives/waypoints.json</c> drafts the trigger and shuts the floor's markers for the row until the flag
/// after those stages:
/// <list type="bullet">
/// <item>Map 187 (<c>f_0155_005</c>, row 41): <c>e_2</c> sets <c>0x3c36</c>, <c>0x3c37</c>; <c>e_3</c> at (2445.4,
/// 745, 22119.3) sets <c>0x3c38</c>, but the game's #43 stands 1,061 units short of it.</item>
/// <item>Map 207 (<c>f_0157_005</c>, row 63): <c>e_2</c> at (-10139.2, 15.2, -11504.9) sets <c>0x3c4e</c>, while the
/// reachable copy of #65 stands in the east of the hall; <c>door_0014</c> at (5100, 0, -17425) sets <c>0x3c4f</c>,
/// while #66 stands on a part no route joins.</item>
/// <item>Map 220 (<c>f_0156_010</c>, row 49): the game's #59 stands on the bridge, whose <c>door2</c> and <c>door3</c>
/// lead nowhere and only set <c>0x2e25</c>; the vent <c>e_1</c> at (1966.2, 208.7, 1424.7), which needs <c>0x2e25</c>,
/// sets <c>0x3c48</c> (#2375).</item>
/// </list></summary>
[Trait("Category", "Unit")]
public sealed class DungeonTriggerDraftsTests
{
    private const int Waterway = 187;
    private const int Temple = 207;
    private const int Warship = 220;

    private readonly HashSet<int> set = [];

    private static string Json() => File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data",
        "objectives", ObjectiveData.WaypointsFile));

    private ObjectiveGuide Shipped(int row)
    {
        var json = Json();
        set.Add(MainMissionFlags.First + row);
        List<MainMissionRow> rows =
            [.. Enumerable.Range(0, row + 1).Select(each => new MainMissionRow(MainMissionFlags.First + each, $"A{each}"))];
        return new(
            flag => set.Contains(flag), () => rows,
            map => map switch { Waterway => (155, 5), Temple => (157, 5), Warship => (156, 10), _ => null },
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }

    private static (float X, float Z)? Target(ObjectiveGuide guide, int map, FieldPose at) =>
        guide.Find(map, at).Target is { } target ? (target.Unit.X, target.Unit.Z) : null;

    private static bool MarkersOpen(string field, int row, HashSet<int> flags) =>
        ObjectiveData.ParseMarkerGates(Json()).Where(gate => gate.Field == field && gate.Row == row)
            .All(gate => gate.Gate.IsOpen(flag => flags.Contains(flag)));

    [Fact]
    public void OnMap187AfterE2OLeadsToE3NotTheMarkerShortOfIt()
    {
        set.UnionWith([0x3c32, 0x3c33, 0x3c34, 0x3c35, 0x3c36, 0x3c37]);
        var guide = Shipped(41);

        // From e_2, and from where the game's #43 stands.
        Assert.Equal((2445.4f, 22119.3f), Target(guide, Waterway, new(6357.8f, 742, 17917.7f, 0)));
        Assert.Equal((2445.4f, 22119.3f), Target(guide, Waterway, new(3506.5f, 745, 22136, 0)));
    }

    [Fact]
    public void OnMap187AfterTheSwitchesOLeadsToE2()
    {
        set.UnionWith([0x3c32, 0x3c33, 0x3c34, 0x3c35]);

        Assert.Equal((6357.8f, 17917.7f), Target(Shipped(41), Waterway, new(6272.4f, 742, 19175.3f, 0)));
    }

    [Fact]
    public void Map187sMarkersForRow41AreShutUntilE3SetsItsFlag()
    {
        Assert.False(MarkersOpen("f_0155_005", 41, new HashSet<int> { 0x3c35, 0x3c36, 0x3c37 }));
        Assert.True(MarkersOpen("f_0155_005", 41, new HashSet<int> { 0x3c35, 0x3c36, 0x3c37, 0x3c38 }));
    }

    [Fact]
    public void OnMap207AfterMap206OLeadsToE2NotTheEastCopyOf65()
    {
        set.UnionWith([0x3c4c, 0x3c4d]);

        // From map 206's way in (arrival 0).
        Assert.Equal((-10139.2f, -11504.9f), Target(Shipped(63), Temple, new(3080.5f, 0, -426.3f, 0)));
    }

    [Fact]
    public void OnMap207AfterE2OLeadsToDoor14()
    {
        set.UnionWith([0x3c4c, 0x3c4d, 0x3c4e]);

        Assert.Equal((5100f, -17425f), Target(Shipped(63), Temple, new(-10139.2f, 15.2f, -11504.9f, 0)));
    }

    [Fact]
    public void Map207sMarkersForRow63AreShutUntilDoor14SetsItsFlag()
    {
        Assert.False(MarkersOpen("f_0157_005", 63, new HashSet<int> { 0x3c4c, 0x3c4d }));
        Assert.False(MarkersOpen("f_0157_005", 63, new HashSet<int> { 0x3c4c, 0x3c4d, 0x3c4e }));
        Assert.True(MarkersOpen("f_0157_005", 63, new HashSet<int> { 0x3c4c, 0x3c4d, 0x3c4e, 0x3c4f }));
    }

    [Fact]
    public void OnceDoor14SetsItsFlagNoDraftLeadsOnMap207()
    {
        set.UnionWith([0x3c4c, 0x3c4d, 0x3c4e, 0x3c4f]);

        Assert.Null(Target(Shipped(63), Temple, new(5100, 0, -17000, 0)));
    }

    [Fact]
    public void OnMap220OLeadsToTheBridgeDoorsWindowThenTheVent()
    {
        set.UnionWith([0x3c47]);

        // From map 219's way in (arrival 0), then from door3.
        Assert.Equal((2208.7f, 973.9f), Target(Shipped(49), Warship, new(-99.5f, 0, 14.4f, 0)));
        Assert.Equal((1966.2f, 1424.7f), Target(Shipped(49), Warship, new(2208.7f, -229.6f, 973.9f, 0)));
    }

    [Fact]
    public void Map220sMarkersForRow49AreShutUntilTheVentSetsItsFlag()
    {
        Assert.False(MarkersOpen("f_0156_010", 49, new HashSet<int> { 0x3c47 }));
        Assert.True(MarkersOpen("f_0156_010", 49, new HashSet<int> { 0x3c47, 0x3c48 }));
    }
}
