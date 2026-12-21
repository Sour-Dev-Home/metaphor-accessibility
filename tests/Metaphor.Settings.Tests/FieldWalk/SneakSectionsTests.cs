namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Stealth sections that end once every enemy their start registers is stunned (#2397): the enemies are things
/// at their spawns, a confirm near one stuns it, and the stun that completes the count sets the section's end flags; a
/// stage that ends there walks to each enemy in turn. Made-up fields, spawns and flags.</summary>
[Trait("Category", "Unit")]
public sealed class SneakSectionsTests
{
    private const int UnderWay = 0x2e62;

    [Fact]
    public void ASectionListsEachEnemyAtItsSpawnWithItsFlag()
    {
        using var folder = new Folder();
        WriteData(folder.Path, count: 2);

        var section = Assert.Single(SneakSections.Load(folder.Path));

        Assert.Equal("f_0009_001", section.Field);
        Assert.Equal([UnderWay], section.On);
        Assert.Equal([0x2e15, 0x3c30], section.Off);
        Assert.Equal([new SneakEnemy("enemy_000", 0, 0, 0, 0x2e3f), new SneakEnemy("enemy_002", 600, 0, 0, 0x2e41)], section.Enemies);
    }

    [Fact]
    public void ASectionWhoseCountIsNotItsEnemiesIsLeftOut()
    {
        using var folder = new Folder();
        WriteData(folder.Path, count: 3);

        Assert.Empty(SneakSections.Load(folder.Path));
    }

    [Fact]
    public void StunningEveryEnemyEndsTheSectionAndOneLessDoesNot()
    {
        using var folder = new Folder();
        WriteData(folder.Path, count: 2);
        var sections = SneakSections.Load(folder.Path);
        var graph = new StoryFlagGraph([], [.. SneakSections.Records(sections)], [UnderWay], _ => "f_0009_001", (_, _) => null);
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Deck", 9001, 1, [new Ground(-1000, -1000, 1000, 1000, 0)],
                [.. SneakSections.Things(sections).Select(pair => pair.Thing)])),
            graph, new Arrival(1, 0, 0, 0));

        game.Frame([WalkKeys.Confirm], 20);

        // The first stun sets its enemy's flag; the second, with the first's flag set, ends the section.
        Assert.True(game.Has(0x2e3f));
        Assert.False(game.Has(0x3c30));
        Assert.Contains(new FlagChange(0x3c30, true),
            graph.Effects(1, "enemy_002", TriggerKind.Interact, flag => flag is UnderWay or 0x2e3f));
    }

    [Fact]
    public void AStageASectionEndsWalksToEachOtherEnemyThenTheLast()
    {
        using var folder = new Folder();
        WriteData(folder.Path, count: 2);
        var sections = SneakSections.Load(folder.Path);
        var maps = Path.Combine(folder.Path, "maps");
        Directory.CreateDirectory(maps);
        File.WriteAllText(Path.Combine(maps, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(maps, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7], "doors": [],
              "volumes": [{"name": "c_1", "function": "c_1", "at": [0, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null},
                          {"name": "c_end", "function": "c_end", "at": [5000, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null}],
              "objects": [], "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}]}]}
            """);
        var world = FieldFilesWorld.Load(maps, (_, _) => null);
        world.Add(SneakSections.Things(sections));
        StoryTriggerRecord[] events =
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f, UnderWay]),
            new("f_0009_001", "collision", "c_end", [], [], [0x2f00]),
            .. SneakSections.Records(sections),
        ];
        var dungeon = new Dungeon("made up", 0x3c2e, 0x3c30, [41, 41, 41], "f_0009_001", "c_end", "made_up_clear");

        var plan = new StageWalks(new RealWalks(RealMapsTests.DataFolder(), world, null, events), dungeon).Plans
            .Single(plan => plan.Flag == 0x3c2f);

        Assert.Equal(["enemy_002"], plan.Legs!.Select(leg => leg.Thing));
        Assert.Equal(("interact", 0x3c30, 0f, true), (plan.Trigger, plan.Goal!.Flag, plan.Goal.X, plan.Goal.Confirm));
    }

    // f_0009_001's section: under way while 0x2e62 is set, ended by 0x2e15 and 0x3c30; enemies at spawns 0 and 2.
    private static void WriteData(string folder, int count)
    {
        File.WriteAllText(Path.Combine(folder, "stealth-sections.json"), $$"""
            {"format": 1, "sections": [
              {"field": "f_0009_001", "maps": [7], "starts": "init/fini_0009_001 pre_fadein_init", "ends": ["END"],
               "on": ["0x2e62"], "off": ["0x2e15", "0x3c30"], "count": {{count}}, "enemies": [
                 {"table": 10, "spawn": 0, "stun": "Break1", "flag": "0x2e3f"},
                 {"table": 12, "spawn": 2, "stun": "Break3", "flag": "0x2e41"}]},
              {"field": "f_0009_002", "maps": [8], "starts": "e_1", "ends": ["e_2"], "on": ["0x2a16"], "off": ["0x2a04"]}]}
            """);
        File.WriteAllText(Path.Combine(folder, "field-enemies.json"), """
            {"format": 1, "fields": [{"field": "f_0009_001", "spawns": [
              {"id": 0, "name": "enemy_000", "at": [0, 0, 0], "facing": 0, "variants": []},
              {"id": 2, "name": "enemy_002", "at": [600, 0, 0], "facing": 0, "variants": []}]}]}
            """);
    }

    [Fact]
    public void TheCommittedSectionsArePlacedWithTheStoryEventsOnly()
    {
        // f_0156_002 (map 212) has a section of three enemies in data/fields/stealth-sections.json.
        using var folder = new Folder();
        var events = Path.Combine(folder.Path, "story-events.json");
        File.WriteAllText(events, """{"events": []}""");

        var walks = RealWalks.Load(RealMapsTests.DataFolder(), game: null, events);
        var without = RealWalks.Load(RealMapsTests.DataFolder(), game: null);

        var map = walks.World.Map(walks.World.MapsOf("f_0156_002").Single())!;
        Assert.Equal(3, map.Things.Count(thing => thing.Kind == ThingKind.Enemy));
        Assert.Equal(3, walks.Events!.Count(record => record.Field == "f_0156_002" && record.Kind == SneakSections.Stun && !record.After));
        Assert.DoesNotContain(without.World.Map(map.Id)!.Things, thing => thing.Kind == ThingKind.Enemy);
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("metaphor-sneak-sections-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
