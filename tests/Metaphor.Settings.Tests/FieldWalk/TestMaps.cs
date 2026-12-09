namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Tiny hand-built maps with known answers (#1871), for the virtual walk's tests. Made-up maps, ids, field
/// numbers and names; none is the game's. The camera looks along +Z on each, so W walks +Z and A walks +X (the
/// player's left, as <see cref="Features.Field.FieldPose.Heading"/> measures it).</summary>
public static class TestMaps
{
    /// <summary>The objective rows' flags: in the field objectives' range
    /// (<see cref="Features.Field.MainMissionFlags.First"/> on), made up.</summary>
    public const int ReachTheLookout = 0x1170;

    /// <summary>The row after <see cref="ReachTheLookout"/>.</summary>
    public const int SpeakToTheWarden = 0x1171;

    /// <summary>A corridor 200 wide and 2,000 long, up +Z from the start at z 100; walls on both sides and at each end.
    /// At its far end an exit, named East Road in the names table, leads to the road (map 2).</summary>
    public static FieldFixture Corridor { get; } = new(
        new InMemoryWorldModel(
            new WorldMap(
                1, "Long Corridor", 9001, 1,
                [new Ground(-100, 0, 100, 2000, 0)],
                [new PlacedThing("door-0", ThingKind.Exit, 0, 0, 1990, "East Road", new Arrival(2, 0, 0, 100), Radius: 40)]),
            new WorldMap(2, "East Road", 9001, 2, [new Ground(-500, 0, 500, 500, 0)], [])),
        InMemoryFlagGraph.Empty,
        new Arrival(1, 0, 0, 100));

    /// <summary>A square 1,000 across, its door at z 400 leading into the inn (map 4), whose name the game's map table
    /// gives; an examine point, named Notice Board in the names table, at (300, 0, 0).</summary>
    public static FieldFixture Square { get; } = new(
        new InMemoryWorldModel(
            new WorldMap(
                3, "Market Square", 9002, 1,
                [new Ground(-500, -500, 500, 500, 0)],
                [
                    new PlacedThing("door-0", ThingKind.Door, 0, 0, 400, Leads: new Arrival(4, 0, 0, 50)),
                    new PlacedThing("object-0", ThingKind.Examine, 300, 0, 0, "Notice Board"),
                ]),
            new WorldMap(4, "Wayfarer Inn", 9002, 2, [new Ground(-300, 0, 300, 600, 0)], [])),
        InMemoryFlagGraph.Empty,
        new Arrival(3, 0, 0, 0));

    /// <summary>A tower's two floors joined by stairs: the ground floor (y 0) to z 500, stairs rising to y 200 by z 800,
    /// and the upper floor (y 200) to z 1,200. The objective, "Reach the lookout", is the upper floor's far end at
    /// (0, 200, 1100), whose trigger sets the next row's flag; the mod's waypoint marks it.</summary>
    public static FieldFixture Tower { get; } = new(
        new InMemoryWorldModel(
            new WorldMap(
                5, "Old Tower", 9003, 1,
                [
                    new Ground(-200, 0, 200, 500, 0),
                    new Ground(-50, 500, 50, 800, 0, YAtMaxZ: 200),
                    new Ground(-200, 800, 200, 1200, 200),
                ],
                [new PlacedThing("trigger-0", ThingKind.Trigger, 0, 200, 1100, Radius: 80)])),
        new InMemoryFlagGraph(
            [ReachTheLookout],
            new FlagEvent(5, "trigger-0", TriggerKind.WalkIn, [new FlagChange(SpeakToTheWarden, true)])),
        new Arrival(5, 0, 0, 100),
        [new ObjectiveRow(ReachTheLookout, "Reach the lookout"), new ObjectiveRow(SpeakToTheWarden, "Speak to the warden")],
        [(5, 0, 0, 1100)]);
}
