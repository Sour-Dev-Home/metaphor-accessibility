using System.Runtime.CompilerServices;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The virtual walk over real data (#1871): #1869's per-field files as the world model, #1870's row setters
/// and story triggers as the flag graph, the route player crossing maps, and golden walks of chapter 1 rows on the
/// game's own navmeshes, which run only where the game's archive is.</summary>
[Trait("Category", "Unit")]
public sealed class RealMapsTests
{
    private static readonly Lazy<RealWalks> Committed = new(() => RealWalks.Load(DataFolder(), game: null));

    [Fact]
    public void EveryParsedMapOfTheShippedWorldModelLoadsWithItsWays()
    {
        var world = Committed.Value.World;
        var parsed = world.Index.Where(entry => entry.Status == "parsed").ToList();

        Assert.InRange(parsed.Count, 300, int.MaxValue);
        Assert.All(parsed, entry => Assert.NotNull(world.Map(entry.Map)));
        // Doors and exit volumes lead to maps: 156 of the 353 have a way on (format 2, game build 548ddc95…).
        Assert.InRange(parsed.Count(entry => world.Map(entry.Map)!.Things.Any(thing => thing.Leads is not null)), parsed.Count / 3, parsed.Count);
    }

    [Fact]
    public void TheStoryDataSkipsTheLastRowWhichNothingEnds()
    {
        // #2226: row-setters.json runs to the table's last row, whose endedBy is null; no walk can end it.
        var path = Path.Combine(Path.GetTempPath(), $"row-setters-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {"format": 1, "rows": [
              {"row": 1, "starts": "0x100", "endedBy": "0x101", "later": null, "setters": []},
              {"row": 2, "starts": "0x101", "endedBy": null, "later": null, "setters": []}]}
            """);
        try
        {
            Assert.Equal([1], StoryData.Rows(path).Select(row => row.Row));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // #2098: the day loads map 139 at position 1, which its file doesn't have; its entry script then places the player at
    // (0, -21, 0), the spot of the one position there is (docs/findings/mine-walk-stage-by-stage-static.md).
    [Fact]
    public void TheMinesFirstMapStartsWhereItsEntryScriptPlacesThePlayer()
    {
        var arrival = Assert.Single(Committed.Value.World.Arrivals(139));

        Assert.Equal((0, 0), (arrival.X, arrival.Z));
        Assert.InRange(arrival.Y, -FakeFieldGame.Climb, FakeFieldGame.Climb);
    }

    [Fact]
    public void AFieldFileReadsDoorsVolumesPeopleAndArrivals()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []},
                      {"map": 8, "field": null, "status": "failed", "reasons": ["no field"]}]}
            """);
        File.WriteAllText(Path.Combine(folder.Path, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7],
              "doors": [{"name": "DOOR_A", "at": [10, 0, 20], "to": {"map": 9, "at": [1, 2, 3]}}],
              "volumes": [{"name": "collision_001", "function": "c001", "at": [100, 0, 0], "size": [200, 50, 100], "turn": 90,
                           "requires": "0x1168", "done": "0x116a", "to": null}],
              "objects": [{"kind": "npc", "name": "npc_guard", "at": [5, 0, 5]}, {"kind": "examine", "name": "sign", "at": [0, 0, 0]}],
              "arrivals": [{"index": 0, "at": [0, 0, -50], "area": 0}]}]}
            """);

        var world = FieldFilesWorld.Load(folder.Path, (_, _) => null);
        var map = world.Map(7)!;

        Assert.Equal((9, 1), (map.FileA, map.FileB));
        Assert.Null(world.Map(8));
        Assert.Equal("f_0009_001", world.FieldOf(7));
        var door = Assert.Single(map.Things, thing => thing.Kind == ThingKind.Door);
        Assert.Equal(("DOOR_A", 9, 3f), (door.Id, door.Leads!.Map, door.Leads.Z));
        var volume = Assert.Single(map.Things, thing => thing.Kind == ThingKind.Trigger);
        Assert.Equal(("collision_001", 0x1168, 0x116a), (volume.Id, volume.Requires, volume.Done));
        Assert.Equal("c001", world.FunctionOf(7, "collision_001"));
        // Turned a quarter: 200 across along z, 50 along x.
        Assert.True(volume.Holds(100, 90));
        Assert.False(volume.Holds(190, 0));
        // Another floor's: the volume is 100 high, so one floor's height counts.
        Assert.True(volume.OnFloor(FieldFilesWorld.OneFloor));
        Assert.False(volume.OnFloor(FieldFilesWorld.OneFloor + 1));
        Assert.False(door.OnFloor(FieldFilesWorld.OneFloor + 1));
        var guard = Assert.Single(map.Things, thing => thing.Kind == ThingKind.Person);
        Assert.Equal("npc_guard", guard.Id);
        Assert.False(guard.OnFloor(FieldFilesWorld.OneFloor + 1));
        Assert.Equal(new Arrival(7, 0, 0, -50), Assert.Single(world.Arrivals(7)));
    }

    // #2054: the jumps alone (kinds 1 to 3, and 6 by itself, #2387), each with its box, flag and landing on the same map.
    [Fact]
    public void AFieldFileReadsItsActionSpots()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(folder.Path, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7], "doors": [], "arrivals": [], "volumes": [], "crossings": [
              {"id": 0, "name": "in_1", "at": [10, 0, 20], "size": [300, 200, 100], "turn": 0, "land": [10, 5, 620], "kind": 3, "flag": "0x2b54"},
              {"id": 1, "name": "j1", "at": [0, 0, 0], "size": [300, 300, 300], "turn": 0, "land": [9, 9, 9], "kind": 6, "flag": "0x2b54"},
              {"id": 2, "name": "other", "at": [0, 0, 0], "size": [300, 300, 300], "turn": 0, "land": [9, 9, 9], "kind": 7, "flag": null}]}]}
            """);

        var things = FieldFilesWorld.Load(folder.Path, (_, _) => null).Map(7)!.Things;
        Assert.Equal(["in_1", "j1"], things.Select(thing => thing.Id));
        var spot = things[0];

        Assert.Equal((ThingKind.Crossing, "in_1", 0x2b54, new Arrival(7, 10, 5, 620), false), (spot.Kind, spot.Id, spot.Requires, spot.Lands, spot.Auto));
        // The game tests no flag for a jump on entry.
        Assert.Equal((ThingKind.Crossing, true, (int?)null), (things[1].Kind, things[1].Auto, things[1].Requires));
        Assert.True(spot.Holds(155, 110) && spot.OnFloor(50));
        Assert.False(spot.Holds(165, 20) || spot.Holds(10, 125) || spot.OnFloor(51));
    }

    // #2438: the side dungeons' stairs are walk-in volumes that move the player to an arrival in another area, each
    // with one back beside where it lands; the walk moves the player through them as through a jump on entry, once the
    // story flag the volume waits for is set. A move with no volume back beside its arrival (a death plane) stays a
    // trigger alone.
    [Fact]
    public void AStairWithOneBackMovesThePlayerToItsArrival()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(folder.Path, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7], "doors": [], "crossings": [],
              "arrivals": [{"index": 0, "at": [0, 0, 800], "area": 0}, {"index": 1, "at": [0, -900, 1500], "area": 1},
                {"index": 2, "at": [0, 0, 5000], "area": 0}],
              "volumes": [
                {"name": "down", "kind": 1, "at": [0, 0, 1000], "size": [1000, 100, 100], "turn": 0, "area": 0, "to": null, "moves": 1},
                {"name": "up", "kind": 1, "at": [0, -900, 1300], "size": [1000, 100, 100], "turn": 0, "area": 1, "to": null, "moves": 0,
                 "requires": "0x1234"},
                {"name": "death", "kind": 1, "at": [0, -900, 3000], "size": [1000, 100, 100], "turn": 0, "area": 1, "to": null, "moves": 2}]}]}
            """);

        var things = FieldFilesWorld.Load(folder.Path, (_, _) => null).Map(7)!.Things;
        var moves = things.Where(thing => thing.Kind == ThingKind.Crossing).ToList();

        Assert.Equal(["down", "up"], moves.Select(move => move.Id));
        Assert.Equal((true, new Arrival(7, 0, -900, 1500)), (moves[0].Auto, moves[0].Lands));
        Assert.True(moves[0].Holds(400, 1040) && moves[0].OnFloor(-200));
        // One that waits for a story flag keeps it.
        Assert.Equal((null, 0x1234), (moves[0].Requires, moves[1].Requires));
        // Each stays a trigger too.
        Assert.Equal(3, things.Count(thing => thing.Kind == ThingKind.Trigger));
    }

    [Fact]
    public void AVolumesGroundDepthIsItsSecondSizeNotItsHeight()
    {
        // #1871: X and Y of a .hit size vary, the third is 100 on most volumes (a height), and the 0x116a flag set
        // inside a 1300-by-1300 footprint (docs/findings/field-hit-volume-scale.md).
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(folder.Path, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7], "doors": [], "arrivals": [],
              "volumes": [{"name": "collision_002", "function": "c002", "at": [0, 0, 0], "size": [100, 850, 100],
                           "turn": 0, "to": null}]}]}
            """);

        var volume = Assert.Single(FieldFilesWorld.Load(folder.Path, (_, _) => null).Map(7)!.Things);

        Assert.True(volume.Holds(0, 400));
        Assert.False(volume.Holds(0, 430));
        Assert.False(volume.Holds(60, 0));
    }

    // The shipped volumes' turn: +X toward -Z (docs/findings/field-hit-volume-scale.md, "The turn's sign").
    [Fact]
    public void AVolumesTurnTakesItsFirstAxisTowardMinusZ()
    {
        var strip = new Box(100, 10, 45);

        Assert.True(strip.Contains(50, -50));
        Assert.False(strip.Contains(50, 50));
    }

    // docs/findings/mine-walk-stage-by-stage-static.md: the two ways on in the mine that a scene or menu holds.
    [Fact]
    public void TheShippedMineLeadsOnFromItsRestMenuAndItsBossDoor()
    {
        var world = FieldFilesWorld.Load(Path.Combine(DataFolder(), "fields", "maps"), (_, _) => null);

        var menu = Assert.Single(world.Map(499)!.Things, thing => thing.Kind == ThingKind.Menu);
        Assert.Equal(world.Arrivals(144)[5], menu.Leads);
        var door = Assert.Single(world.Map(144)!.Things, thing => thing.Lands is not null && thing.Kind == ThingKind.Door);
        Assert.Equal(("door_0001", world.Arrivals(144)[4]), (door.Id, door.Lands));
    }

    [Fact]
    public void ConfirmTakesAMenusWayOutOnlyWithNothingElseInReach()
    {
        const int Talked = 0x1171;
        WorldMap Rest(params PlacedThing[] others) => new(1, "Rest", 9001, 1, [new Ground(-500, -500, 500, 500, 0)],
            [new("rest menu", ThingKind.Menu, 0, 0, 0, Leads: new Arrival(2, 10, 0, 10)), .. others]);
        var mine = new WorldMap(2, "Mine", 9002, 1, [new Ground(-500, -500, 500, 500, 0)], []);
        var graph = new InMemoryFlagGraph([], new FlagEvent(1, "npc_a", TriggerKind.Interact, [new FlagChange(Talked, true)]));

        var alone = new FakeFieldGame(new InMemoryWorldModel(Rest(), mine), graph, new Arrival(1, 0, 0, 0));
        alone.Frame([WalkKeys.Confirm], 20);
        Assert.Equal((2, 10f), (alone.Map.Id, alone.X));
        Assert.Equal(("rest menu", 1), (Assert.Single(alone.Crossed).Spot.Id, alone.Crossed[0].Map));

        var company = new FakeFieldGame(
            new InMemoryWorldModel(Rest(new PlacedThing("npc_a", ThingKind.Person, 0, 0, 100)), mine), graph, new Arrival(1, 0, 0, 0));
        company.Frame([WalkKeys.Confirm], 20);
        Assert.Equal(1, company.Map.Id);
        Assert.True(company.Has(Talked));
    }

    [Fact]
    public void ADoorWhoseSceneMovesThePlayerDoesSoOnceOnly()
    {
        var world = new InMemoryWorldModel(new WorldMap(1, "Mine", 9001, 1, [new Ground(-500, -500, 500, 3000, 0)],
            [new("door_0001", ThingKind.Door, 0, 0, 100, Lands: new Arrival(1, 0, 0, 120))]));
        var game = new FakeFieldGame(world, new InMemoryFlagGraph([]), new Arrival(1, 0, 0, 0));

        game.Frame([WalkKeys.Confirm], 20);
        Assert.Equal(120, game.Z);
        for (var i = 0; i < 500; i++)
        {
            game.Frame([], 20);
        }
        game.Frame([WalkKeys.Confirm], 20);

        Assert.Single(game.Crossed);
    }

    // The mine's camp: its bed is a volume the player confirms in, with someone standing near.
    [Fact]
    public void ConfirmInAPromptsBoxSetsItOffEvenWithSomeoneNear()
    {
        const int Slept = 0x1909;
        const int Talked = 0x907;
        var world = new InMemoryWorldModel(new WorldMap(1, "Camp", 9001, 1, [new Ground(-500, -500, 500, 500, 0)],
            [
                new("bed", ThingKind.Trigger, 0, 0, 0, Box: new Box(100, 100)),
                new("npc_000", ThingKind.Person, 0, 0, 250),
            ]));
        var graph = new InMemoryFlagGraph([],
            new FlagEvent(1, "bed", TriggerKind.Interact, [new FlagChange(Slept, true)]),
            new FlagEvent(1, "npc_000", TriggerKind.Interact, [new FlagChange(Talked, true)]));

        var inBox = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, 0));
        Assert.False(inBox.Has(Slept));
        inBox.Frame([WalkKeys.Confirm], 20);
        Assert.Equal((true, false), (inBox.Has(Slept), inBox.Has(Talked)));
        Assert.Equal("bed", Assert.Single(inBox.Crossed).Spot.Id);

        var outside = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, 150));
        outside.Frame([WalkKeys.Confirm], 20);
        Assert.Equal((false, true), (outside.Has(Slept), outside.Has(Talked)));
    }

    [Fact]
    public void AVolumeTakesThePlayerWhenTheirBodyOverlapsItsBox()
    {
        var volume = new PlacedThing("collision_001", ThingKind.Trigger, 0, 0, 0, Box: new Box(10, 10));

        Assert.True(volume.Holds(10 + FakeFieldGame.BodyRadius, 0, FakeFieldGame.BodyRadius));
        Assert.False(volume.Holds(11 + FakeFieldGame.BodyRadius, 0, FakeFieldGame.BodyRadius));
        Assert.False(volume.Holds(11, 0));
    }

    [Fact]
    public void ARowSetterSetsItsRowsTargetOnlyWhileItsFlagsAllow()
    {
        var walks = Committed.Value;
        var row = walks.Rows.Single(row => row.Row == 2);
        var setter = row.Setters.Single();
        var map = walks.World.MapsOf(setter.Field!).First();
        var volume = setter.Names[0];
        var graph = new StoryFlagGraph(walks.Rows, [], row, setter, walks.World.FieldOf, walks.World.FunctionOf);

        Assert.Contains(walks.Rows.Single(earlier => earlier.Row == 1).Starts, graph.Start);
        Assert.DoesNotContain(row.Target, graph.Start);
        Assert.Contains(new FlagChange(row.Target, true), graph.Effects(map, volume, TriggerKind.WalkIn, graph.Start.Contains));
        Assert.Empty(graph.Effects(map, volume, TriggerKind.WalkIn, _ => false));
        Assert.Empty(graph.Effects(map, volume, TriggerKind.Interact, graph.Start.Contains));
    }

    [Fact]
    public void ARowsWalkStartsWithEveryEarlierStepFlagAndTheFlagsEarlierTriggersSet()
    {
        var walks = Committed.Value;
        var row = walks.Rows.Single(row => row.Row == 20);
        var triggers = StoryData.Triggers(Path.Combine(DataFolder(), "objectives", "story-triggers.json"));
        var graph = new StoryFlagGraph(walks.Rows, triggers, row, row.Setters[0], walks.World.FieldOf, walks.World.FunctionOf);

        // 0x1179 is a step, not a row's flag: f_0001_003's Col_e04_008_001 sets it, and it closes that exit to the
        // dungeon (requires 0x1177, done 0x1179), so row 20's walk-in on the same square isn't cut off by it.
        Assert.Contains(0x1179, graph.Start);
        Assert.DoesNotContain(row.EndedBy, graph.Start);
        Assert.DoesNotContain(0x1190, graph.Start);
        // The dungeon rows' flags earlier triggers set: f_0153_004's door_0001 sets 0x3c19 before step 0x117d.
        Assert.Contains(0x3c19, graph.Start);
    }

    [Fact]
    public void AWalkStartLeavesOutTheSettersOwnEventAndLaterSteps()
    {
        StoryRow[] rows =
        [
            new(1, 0x1166, 0x1168, null, [new RowSetter("c001", "walk-in", "f_0150_004", "volume", "c001", [], [], [])]),
            new(2, 0x1168, 0x116a, null, []),
        ];
        StoryTriggerRecord[] triggers =
        [
            new("f_0150_004", "collision", "c001", [], [], [0x1167, 0x1168, 0x2928], Step: 0x1167),
            new("f_0150_001", "entry", "init", [], [], [0x3c0c, 0x1169], Step: 0x1167),
            new("f_0001_001", "collision", "c002", [], [], [0x2000], Step: 0x1169),
        ];

        var start = new StoryFlagGraph(rows, triggers, rows[0], rows[0].Setters[0], _ => null, (_, _) => null).Start;

        Assert.Equal([0x1166, 0x1167, 0x3c0c], start.Order());
    }

    [Fact]
    public void TheCampsCapturedWaypointLeadsOnIntoTheExitThatEndsRowOne()
    {
        // Row 1 ends when the player walks into one of f_0150_004's c001 volumes (#1870's row-setters.json). The
        // captured waypoint (2026-12-04) stands short of them, so its route goes on into collision_004.
        using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(DataFolder(), "objectives", "waypoints.json")));
        var route = file.RootElement.GetProperty("waypoints").EnumerateArray()
            .Where(point => point.GetProperty("field").GetString() == "f_0150_004" && point.GetProperty("row").GetInt32() == 1)
            .Select(point => (X: point.GetProperty("x").GetSingle(), Z: point.GetProperty("z").GetSingle()))
            .ToList();
        var world = Committed.Value.World;
        var map = world.Map(world.MapsOf("f_0150_004").First())!;
        var exits = map.Things.Where(thing => world.FunctionOf(map.Id, thing.Id) == "c001").ToList();

        Assert.True(route.Count > 1);
        Assert.DoesNotContain(exits, exit => exit.Holds(route[0].X, route[0].Z, FakeFieldGame.BodyRadius));
        Assert.Contains(exits, exit => exit.Holds(route[^1].X, route[^1].Z));
    }

    [Fact]
    public void AnEntryRowSetterAndAnEntryInitTriggerFireOnArrival()
    {
        var row = new StoryRow(17, 0x1183, 0x1184, null,
            [new RowSetter("entry", "entry", "f_0195_001", null, null, [], [], [])]);
        StoryTriggerRecord[] triggers =
        [
            new("f_0195_001", "entry", "post_fadein_init", [], [], [0x2000]),
            new("f_0195_001", "entry", "Col_e01", [], [], [0x2001]),
        ];
        var graph = new StoryFlagGraph([row], triggers, row, row.Setters[0], _ => "f_0195_001", (_, _) => null);

        var changes = graph.Effects(5, FakeFieldGame.EntryThing, TriggerKind.Entry, graph.Start.Contains);

        Assert.Equal([new FlagChange(0x1184, true), new FlagChange(0x2000, true)], changes);
    }

    [Fact]
    public void TheFakeGameGatesTriggersTalksToPeopleAndLandsArrivalsOnTheGround()
    {
        const int Gate = 0x1170;
        const int Talked = 0x1171;
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Yard", 9001, 1, [new Ground(-500, 0, 500, 1000, 0), new Ground(-500, 1000, 500, 1200, 40)],
                [
                    new PlacedThing("gate", ThingKind.Trigger, 0, 0, 300, Leads: new Arrival(2, 0, 100, 0), Radius: 50, Requires: Gate),
                    new PlacedThing("npc_guard", ThingKind.Person, 0, 0, 600),
                ]),
            new WorldMap(2, "Beyond", 9001, 2, [new Ground(-100, -100, 100, 100, 0)], []));
        var graph = new InMemoryFlagGraph([], new FlagEvent(1, "npc_guard", TriggerKind.Interact, [new FlagChange(Talked, true)]));
        var game = new FakeFieldGame(world, graph, new Arrival(1, 0, 150, 100));

        // Landed on the ground below the spot.
        Assert.Equal(0, game.Y);
        // The gate's flag isn't set: walking through it leads nowhere.
        Walk(game, 1500);
        Assert.Equal(1, game.Map.Id);
        // Confirm by the guard talks to him.
        game.Frame([0x0D], 20);
        Assert.True(game.Has(Talked));
    }

    // #1871 row 23: a clerk behind a counter stands past the ground's end; confirm reaches across to talk, not to a door
    // as far away.
    [Fact]
    public void ConfirmTalksToAPersonAcrossACounterButOpensNoDoorAsFar()
    {
        const int Talked = 0x1171;
        const int Opened = 0x1172;
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Barracks", 9001, 1, [new Ground(-500, -500, 500, 0, 0)],
                [
                    new PlacedThing("npc_clerk", ThingKind.Person, 0, 0, 260),
                    new PlacedThing("door-0", ThingKind.Door, 0, 0, -260),
                ]));
        var graph = new InMemoryFlagGraph([],
            new FlagEvent(1, "npc_clerk", TriggerKind.Interact, [new FlagChange(Talked, true)]),
            new FlagEvent(1, "door-0", TriggerKind.Interact, [new FlagChange(Opened, true)]));
        var game = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, 0));

        game.Frame([0x0D], 20);

        Assert.True(game.Has(Talked));
        Assert.False(game.Has(Opened));
        Assert.True(FakeFieldGame.TalkReach >= 260 && FakeFieldGame.DoorReach < 260);
    }

    // As on map 169 (f_0153_014), whose w_2 to map 171 lies 5,200 units over another path: the player below walks on.
    [Fact]
    public void AThingOnAnotherFloorIsNotSetOff()
    {
        const int Opened = 0x1172;
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Nave", 9001, 1, [new Ground(-500, 0, 500, 1000, 0)],
                [
                    new PlacedThing("above", ThingKind.Trigger, 0, 1000, 300, Leads: new Arrival(2, 0, 0, 0), Rise: 300),
                    new PlacedThing("door-0", ThingKind.Door, 0, 1000, 100, Rise: 300),
                ]),
            new WorldMap(2, "Roof", 9001, 2, [new Ground(-100, -100, 100, 100, 0)], []));
        var graph = new InMemoryFlagGraph([], new FlagEvent(1, "door-0", TriggerKind.Interact, [new FlagChange(Opened, true)]));
        var game = new FakeFieldGame(world, graph, new Arrival(1, 0, 0, 100));

        game.Frame([0x0D], 20);
        Walk(game, 1500);

        Assert.Equal(1, game.Map.Id);
        Assert.False(game.Has(Opened));
    }

    [Fact]
    public void AMapChangeTakesThePlayerOutOfFreeRoamForAWhile()
    {
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Hall", 9001, 1, [new Ground(-100, 0, 100, 1000, 0)],
                [new PlacedThing("exit-0", ThingKind.Trigger, 0, 0, 300, Leads: new Arrival(2, 0, 0, 0), Radius: 50)]),
            new WorldMap(2, "Yard", 9001, 2, [new Ground(-500, -500, 500, 5000, 0)], []));
        var game = new FakeFieldGame(world, InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 100));
        Assert.True(game.Reads.InFreeRoam());
        while (game.Map.Id == 1)
        {
            Walk(game, 20);
        }

        Walk(game, FakeFieldGame.MapChangeMilliseconds - 20);
        Assert.False(game.Reads.InFreeRoam());
        Assert.Equal(0, game.Z);
        Walk(game, 100);
        Assert.True(game.Reads.InFreeRoam());
        Assert.True(game.Z > 0);
    }

    // As on map 164 (f_0153_009), where door_0002 stands across the way and its event stops once it has run.
    [Fact]
    public void AClosedDoorInsideAMapStopsThePlayerUntilItIsOpened()
    {
        var game = Doorway([]);

        Walk(game, 3000);
        Assert.InRange(game.Z, 350, 400);
        Assert.Equal("door_0002", game.ClosedDoorInReach?.Id);

        game.Frame([0x0D], 20);
        Assert.Null(game.ClosedDoorInReach);
        Walk(game, 1500);
        Assert.True(game.Z > 600);
    }

    [Fact]
    public void ADoorWhoseEventHasAlreadyRunStandsOpen()
    {
        var game = Doorway([0x2b27]);

        Walk(game, 3000);

        Assert.True(game.Z > 600);
    }

    [Fact]
    public void TwoClosedDoorsInLineOpenOneAfterTheOther()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 1200, 0)],
                [new PlacedThing("first", ThingKind.Door, 0, 0, 500), new PlacedThing("second", ThingKind.Door, 0, 0, 560)])),
            InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 100));

        for (var door = 0; door < 2; door++)
        {
            Walk(game, 3000);
            Assert.InRange(game.Z, 350, 500);
            game.Frame([0x0D], 20);
            game.Frame([], 20);
        }
        Walk(game, 3000);

        Assert.True(game.Z > 700);
    }

    // #2098: the mod reads a door's state as the hook layer gives it: shut until opened, and one that leads away always.
    [Fact]
    public void ADoorsStateIsShutUntilItIsOpened()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 1200, 0)],
                [new PlacedThing("first", ThingKind.Door, 0, 0, 200),
                    new PlacedThing("away", ThingKind.Door, 0, 0, 900, Leads: new Arrival(1, 0, 0, 100)),
                    new PlacedThing("exit", ThingKind.Exit, 90, 0, 1100)])),
            InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 100));
        IEnumerable<bool?> Shut() => game.Reads.Read()!.Units.Select(unit => unit.Door?.Shut);

        Assert.Equal([true, true, null], Shut());
        game.Frame([0x0D], 20);

        Assert.Equal([false, true, null], Shut());
        Assert.True(game.Reads.Read()!.Units[0].Door!.Value.Opened);
    }

    [Fact]
    public void AClosedDoorOnAnotherFloorIsWalkedUnder()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 1200, 0)],
                [new PlacedThing("above", ThingKind.Door, 0, 1000, 500, Rise: 300)])),
            InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 100));

        Walk(game, 3000);

        Assert.True(game.Z > 700);
    }

    [Fact]
    public void APlayerWhoArrivesBesideAClosedDoorWalksAwayFromItButNotRoundIt()
    {
        FakeFieldGame Beside() => new(
            new InMemoryWorldModel(new WorldMap(1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 1000, 0)],
                [new PlacedThing("door_0001", ThingKind.Door, 0, 0, 500)])),
            InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 480));
        var back = Beside();
        var round = Beside();

        for (var frame = 0; frame < 100; frame++)
        {
            back.Frame([0x53], 20); // S
        }
        for (var turn = 0; turn < 40; turn++)
        {
            round.Frame([0x41], 100); // A, then W
            round.Frame([0x57], 100);
        }

        Assert.True(back.Z < 300);
        Assert.True(round.Z < 500);
    }

    // 0x3c10's door_0004 (f_0150_002) has no flag that stops its event, and a door of two events is used after both.
    [Fact]
    public void ADoorIsUsedOnceAllItsEventsFlagsAreSet()
    {
        StoryTriggerRecord[] events =
        [
            new("f_0001_001", "door", "plain", [], [], [0x3c10]),
            new("f_0001_001", "door", "twice", [], [0x2b02], [0x2b10]),
            new("f_0001_001", "door", "twice", [0x2b10], [0x2b02], [0x2b02]),
            new("f_0001_001", "door", "stopped", [], [0x2e03], [0x2e04]),
        ];
        var graph = new StoryFlagGraph([], events, [], _ => "f_0001_001", (_, _) => null);

        bool Used(string door, params int[] flags) => ((IFlagGraph)graph).Used(1, door, flags.Contains);

        Assert.True(Used("plain", 0x3c10));
        Assert.False(Used("plain"));
        Assert.False(Used("twice", 0x2b10));
        Assert.True(Used("twice", 0x2b10, 0x2b02));
        Assert.False(Used("stopped", 0x2e03));
        Assert.False(Used("unknown", 0x3c10));
    }

    // As on map 138 (f_0150_002), whose door_0001 leads further up the same map.
    [Fact]
    public void ADoorThatLeadsAwayIsNeverWalkedThrough()
    {
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 3000, 0)],
                [new PlacedThing("door_0001", ThingKind.Door, 0, 0, 500, Leads: new Arrival(1, 0, 0, 2000))])),
            InMemoryFlagGraph.Empty, new Arrival(1, 0, 0, 100));

        Walk(game, 3000);
        Assert.InRange(game.Z, 350, 400);

        game.Frame([0x0D], 20);
        Assert.Equal(2000, game.Z);
    }

    // A hall with a door across it, whose event runs while 0x2b27 is off.
    private static FakeFieldGame Doorway(IReadOnlyCollection<int> flags) => new(
        new InMemoryWorldModel(new WorldMap(
            1, "Nave", 9001, 1, [new Ground(-100, 0, 100, 1000, 0)], [new PlacedThing("door_0002", ThingKind.Door, 0, 0, 500)])),
        new StoryFlagGraph([], [new("f_0001_001", "door", "door_0002", [], [0x2b27], [0x2b27])], flags, _ => "f_0001_001", (_, _) => null),
        new Arrival(1, 0, 0, 100));

    // Holds W (ahead, +z on a test map) for the milliseconds given.
    private static void Walk(FakeFieldGame game, int milliseconds)
    {
        for (var left = milliseconds; left > 0; left -= 20)
        {
            game.Frame([0x57], 20);
        }
    }

    [Fact]
    public void RowsWithNoFieldEventHaveNoWalkAndSaySo()
    {
        var walks = Committed.Value;

        var plan = walks.Plan(walks.Rows.Single(row => row.Row == 3));

        Assert.Null(plan.Goal);
        Assert.Contains("calendar", plan.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheShippedLinksJoinChapterOnesFirstMapsToEachRowsTargetMap()
    {
        var walks = Committed.Value;
        // Golden links on real data, game-free: from the capital's first map (1), doors and exits reach the maps of rows
        // 2 and 9's targets.
        foreach (var number in new[] { 2, 9 })
        {
            var setter = walks.Rows.Single(row => row.Row == number).Setters.First(setter => setter.Walk is not null);
            var target = walks.World.MapsOf(setter.Field!).First();

            Assert.True(MapLinks.Hops(walks.World, target).ContainsKey(1), $"row {number}: map {target} unreachable from map 1");
        }
    }

    [Fact]
    public void TheRoutePlayerCrossesADoorAndAnExitToReachAGoalTwoMapsAway()
    {
        const int Goal = 0x1170;
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Hall", 9001, 1, [new Ground(-100, 0, 100, 2000, 0)],
                [new PlacedThing("door-0", ThingKind.Door, 0, 0, 1900, Leads: new Arrival(2, 0, 0, 100))]),
            new WorldMap(2, "Yard", 9001, 2, [new Ground(-500, 0, 500, 1000, 0)],
                [new PlacedThing("exit-0", ThingKind.Trigger, 400, 0, 900, Leads: new Arrival(3, 0, 0, 0), Radius: 60)]),
            new WorldMap(3, "Garden", 9001, 3, [new Ground(-500, -500, 500, 500, 0)],
                [new PlacedThing("spot", ThingKind.Trigger, -300, 0, 300, Radius: 60)]));
        var fixture = new FieldFixture(
            world, new InMemoryFlagGraph([], new FlagEvent(3, "spot", TriggerKind.WalkIn, [new FlagChange(Goal, true)])),
            new Arrival(1, 0, 0, 100), Goal: new WalkGoal(Goal, 3, -300, 300));
        using var field = VirtualField.Start(fixture);
        var session = new WalkSession(field, 60_000);

        new ScriptedRoutePlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Contains(session.Transcript, entry => entry.Text.StartsWith("heads for door door-0 to map 2", StringComparison.Ordinal));
        Assert.Contains(session.Transcript, entry => entry.Text.StartsWith("heads for trigger exit-0 to map 3", StringComparison.Ordinal));
    }

    [Fact]
    public void ARouteKeepsOffAnotherMapsExitOnTheWay()
    {
        const int Goal = 0x1170;
        // The exit to map 2 sits across the straight line to the goal.
        var world = new InMemoryWorldModel(
            new WorldMap(1, "Square", 9001, 1, [new Ground(-500, 0, 500, 1000, 0)],
                [
                    new PlacedThing("exit-0", ThingKind.Trigger, 0, 0, 500, Leads: new Arrival(2, 0, 0, 0), Box: new Box(150, 50)),
                    new PlacedThing("spot", ThingKind.Trigger, 0, 0, 900, Radius: 60),
                ]),
            new WorldMap(2, "Elsewhere", 9001, 2, [new Ground(-100, -100, 100, 100, 0)], []));
        var fixture = new FieldFixture(
            world, new InMemoryFlagGraph([], new FlagEvent(1, "spot", TriggerKind.WalkIn, [new FlagChange(Goal, true)])),
            new Arrival(1, 0, 0, 100), Goal: new WalkGoal(Goal, 1, 0, 900));
        using var field = VirtualField.Start(fixture);
        var session = new WalkSession(field, 30_000);

        new ScriptedRoutePlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.All(session.Transcript, entry => Assert.Equal(1, entry.Map));
    }

    // Two recorded sessions left map 151 through collision_004 here (docs/findings/field-hit-volume-scale.md, "The turn's
    // sign"): both spots are in its 100-wide strip, and the row's waypoint is one of them.
    [Theory]
    [InlineData(-17327.2f, -20572.1f)]
    [InlineData(-17294.4f, -20727.7f)]
    public void TheRecordedExitsFromMap151AreInItsTurnedStrip(float x, float z)
    {
        var world = FieldFilesWorld.Load(Path.Combine(DataFolder(), "fields", "maps"), (_, _) => null);

        Assert.True(world.Map(151)!.Things.Single(thing => thing.Id == "collision_004").Holds(x, z));
    }

    [GameArchiveFact]
    public void ThePlayerWhoFollowsTheModLeavesMap151WithoutABump()
    {
        var walks = RealWalks.Load(DataFolder(), GameArchive.Find(Environment.GetEnvironmentVariable));
        using var field = VirtualField.Start(walks.Fixture(walks.Plan(walks.Rows.Single(row => row.Row == 1))));
        var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

        new FollowTheModPlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
        Assert.Equal(0, WalkSummary.Of("row 1", "follow-the-mod", session).Bumps);
    }

    [GameArchiveFact]
    public void GoldenRouteWalksOfRealChapterOneRowsReachTheirTargets()
    {
        var walks = RealWalks.Load(DataFolder(), GameArchive.Find(Environment.GetEnvironmentVariable));
        // Rows 1, 20 and 26 (walk-ins on maps 151, 3 and 114), on the game's navmeshes (game build 548ddc95…).
        foreach (var number in new[] { 1, 20, 26 })
        {
            var plan = walks.Plan(walks.Rows.Single(row => row.Row == number));
            Assert.True(plan.Goal is not null, $"row {number}: {plan.Problem}");
            using var field = VirtualField.Start(walks.Fixture(plan));
            var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

            new ScriptedRoutePlayer().Play(session);

            Assert.True(session.Reached, $"row {number}: {session.GaveUp}");
        }
    }

    // The events' flags are the records of story-events.json made by docs/findings/story-events-from-scripts-static.md
    // steps 1 and 2 (game build 548ddc95, 2026-12-09): f_0153_004.cnut's e_2, e_3 and door_0004.cnut's door_0001.
    // #1871 rows 11-13: the walk starts at f_0153_004's top arrival (8), which no route over the ground joins to the
    // dungeon's e_2 and e_3 volumes below; their flags (0x3c17, 0x3c18, from #1870's story events) count as set. The
    // door_0001 the start reaches stays for the walk, and the setter's own door doesn't end the row before it starts.
    [GameArchiveFact]
    public void ARowsWalkStartsPastTheStoryVolumesItsArrivalCannotReach()
    {
        StoryTriggerRecord[] events =
        [
            new("f_0153_004", "collision", "e_2", [], [0x2b08], [0x2b08, 0x3c17]),
            new("f_0153_004", "collision", "e_3", [], [0x2b0a], [0x3c18, 0x2b0a]),
            new("f_0153_004", "door", "door_0001", [], [0x2b0b], [0x3c19, 0x2b0b]),
        ];
        var game = GameArchive.Find(Environment.GetEnvironmentVariable)!;
        var world = FieldFilesWorld.Load(Path.Combine(DataFolder(), "fields", "maps"), (a, b) => game.Nav(a, b));
        var walks = new RealWalks(DataFolder(), world, game.Open, events);
        var plan = walks.Plan(walks.Rows.Single(row => row.Row == 11));

        var passed = walks.Passed(plan);

        Assert.Equal(["e_2", "e_3"], passed.Select(record => record.Function));
        Assert.Contains(0x3c18, ((StoryFlagGraph)walks.Fixture(plan).Flags).Start);
        Assert.DoesNotContain(0x3c19, ((StoryFlagGraph)walks.Fixture(plan).Flags).Start);
    }

    // #2023 and #2022: the player who follows the mod's guidance, on two maps where the objective key had no target.
    // Map 157 (f_0153_002) in rows 15 and 16 with 0x3c1a on top: w_2, the way into map 158, whose script loads it
    // through another function. Map 159 (f_0153_004) in row 11 with 0x3c16 on top: e_2, which sets 0x3c17
    // (docs/findings/dungeon-stage-volumes-static.md), from arrival 3: the way up from the entrance crosses a break in
    // the ground at (1832, 8310) that the route steps over and the fake game has no ground in.
    [GameArchiveFact]
    public void TheObjectiveKeyLeadsOnFromTwoChapterOneMapsWithNoMarker()
    {
        const int There = 0x7ffe;
        var game = GameArchive.Find(Environment.GetEnvironmentVariable)!;
        var world = RealWalks.Load(DataFolder(), game).World;
        foreach (var (map, arrival, step, dungeon, volume) in new[]
        {
            (157, 0, 0x117d, 0x3c1a, "w_2"), (157, 0, 0x117e, 0x3c1a, "w_2"), (159, 3, 0x1177, 0x3c16, "e_2"),
        })
        {
            var target = world.Map(map)!.Things.First(thing => thing.Id == volume);
            var flags = new InMemoryFlagGraph(
                [.. Enumerable.Range(0x1166, step - 0x1166 + 1), .. Enumerable.Range(0x3c0c, dungeon - 0x3c0c + 1)],
                new FlagEvent(map, volume, TriggerKind.WalkIn, [new FlagChange(There, true)]));
            using var field = VirtualField.Start(new FieldFixture(
                world, flags, world.Arrivals(map)[arrival], Goal: new WalkGoal(There, map, target.X, target.Z, Y: target.Y),
                Archive: game.Open, ModData: DataFolder()));
            var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

            new FollowTheModPlayer().Play(session);

            Assert.True(session.Reached, $"map {map}, step 0x{step:x}: {session.GaveUp}");
        }
    }

    // #1871 row 23: the barracks' clerk stands in a nav area of its own (45 in data/fields/maps/f_0002_001.json, whose
    // gaps to areas 0, 20, 29 and 48 are all walls), behind the counter, 262 units past the ground's end. The plan aims
    // for that end, within the talk reach, and the player who follows the mod's guidance talks to him from there.
    [GameArchiveFact]
    public void ARowWhoseClerkStandsBehindACounterIsWalkedToTheGroundsEndAndReached()
    {
        var walks = RealWalks.Load(DataFolder(), GameArchive.Find(Environment.GetEnvironmentVariable));
        var plan = walks.Plan(walks.Rows.Single(row => row.Row == 23));

        Assert.True(plan.Goal is not null, plan.Problem);
        Assert.Equal(5, plan.Goal.Map);
        var away = MathF.Sqrt(MathF.Pow(plan.Goal.X - -3024.6f, 2) + MathF.Pow(plan.Goal.Z - 7980.8f, 2));
        Assert.InRange(away, 200, FakeFieldGame.TalkReach);
        using var field = VirtualField.Start(walks.Fixture(plan));
        var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);

        new FollowTheModPlayer().Play(session);

        Assert.True(session.Reached, session.GaveUp);
    }

    [Fact]
    public void PassedEventsJoinAWalksStartUnlessTheyEndTheRowOrTheirFlagsForbid()
    {
        StoryRow[] rows = [new(11, 0x1177, 0x117a, null, [new RowSetter("d4", "interact", "f_0153_004", "door", "door_0004", [], [], [])])];
        StoryTriggerRecord[] passed =
        [
            new("f_0153_004", "collision", "e_2", [], [0x2b08], [0x2b08, 0x3c17]),
            new("f_0153_004", "collision", "e_9", [0x9999], [], [0x3c30]),
            new("f_0153_004", "door", "door_0004", [], [], [0x117a, 0x117b]),
        ];

        var start = new StoryFlagGraph(rows, [], rows[0], rows[0].Setters[0], _ => null, (_, _) => null, passed).Start;

        // The step flags below the row's end, then e_2's; not e_9's (its need is unset) nor the row's own door's.
        Assert.Equal([0x1177, 0x1178, 0x1179, 0x2b08, 0x3c17], start.Order());
    }

    [Fact]
    public void StoryEventsReadAsVolumeDoorTalkAndEntryRecords()
    {
        using var folder = new TempFolder();
        var file = Path.Combine(folder.Path, "story-events.json");
        File.WriteAllText(file, """
            {"events": [
              {"trigger": "walk-in", "field": "f_0153_004", "object": "volume", "key": "e_2", "needs": [], "needsOff": ["0x2b08"], "sets": ["0x2b08", "0x3c17"]},
              {"trigger": "interact", "field": "f_0153_004", "object": "door", "key": "door_0001", "needs": ["0x1000"], "needsOff": [], "sets": ["0x3c19"]},
              {"trigger": "interact", "field": "f_0151_009", "object": "volume", "key": "GoingtoBed", "needs": [], "needsOff": [], "sets": ["0x1909"]},
              {"trigger": "talk", "field": "f_0002_001", "object": "npc", "key": "npc_BARRACK", "needs": [], "needsOff": [], "sets": ["0x118a"]},
              {"trigger": "entry", "id": "COMMON/field/source/script/init/fini_0153_001.cnut:init", "field": "f_0153_001", "key": null, "needs": [], "needsOff": [], "sets": ["0x3c16"]},
              {"trigger": "call", "id": "COMMON/field/source/script/init/fini_0153_021.cnut:post_fadein_init#2:+0x2b42", "field": "f_0153_021", "key": null, "needs": [], "needsOff": ["0x2b42"], "sets": ["0x3c25"]},
              {"trigger": "call", "id": "COMMON/field/source/script/init/fini_0153_021.cnut:helper", "field": "f_0153_021", "key": null, "needs": [], "needsOff": [], "sets": ["0x3c26"]},
              {"trigger": "calendar", "field": null, "key": null, "needs": [], "needsOff": [], "sets": ["0x1177"]}
            ]}
            """);

        var events = StoryData.Events(file);

        Assert.Equal(
            [
                ("f_0153_004", "collision", "e_2", "0x2b08", "0x2b08,0x3c17"),
                ("f_0153_004", "door", "door_0001", "", "0x3c19"),
                ("f_0151_009", "prompt", "GoingtoBed", "", "0x1909"),
                ("f_0002_001", "talk", "npc_BARRACK", "", "0x118a"),
                ("f_0153_001", "entry", "init", "", "0x3c16"),
                ("f_0153_021", "entry", "post_fadein_init", "0x2b42", "0x3c25"),
            ],
            events.Select(record => (record.Field, record.Kind, record.Function!, string.Join(",", record.NeedsOff.Select(Hex)),
                string.Join(",", record.Sets.Select(Hex)))));
        Assert.Equal([0x1000], events[1].Needs);
    }

    /// <summary>The walks over the repository's data and the game's archive.</summary>
    internal static RealWalks GameWalks() => RealWalks.Load(DataFolder(), GameArchive.Find(Environment.GetEnvironmentVariable));

    private static string Hex(int flag) => $"0x{flag:x4}";

    internal static string DataFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return Path.Combine(folder.FullName, "data");
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("metaphor-field-files-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}

/// <summary>A test that walks the game's own maps: skipped, not passed, without <c>base.cpk</c> beside
/// <c>METAPHOR_GAME_EXE</c> (CI never has game content, ADR 0001).</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class GameArchiveFactAttribute : FactAttribute
{
    public GameArchiveFactAttribute([CallerMemberName] string testName = "")
    {
        if (GameArchive.Find(Environment.GetEnvironmentVariable) is null)
        {
            Skip = $"{testName} needs the game's {GameArchive.FileName} beside METAPHOR_GAME_EXE";
        }
    }
}
