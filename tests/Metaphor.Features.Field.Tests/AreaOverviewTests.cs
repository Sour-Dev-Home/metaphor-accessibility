namespace Metaphor.Features.Field.Tests;

/// <summary>The area overview's counts and wording (#2169): every thing of the map, whatever its distance, by kind, with
/// the doors gone through and the chests opened. Made-up maps and positions.</summary>
[Trait("Category", "Unit")]
public sealed class AreaOverviewTests
{
    private static readonly Func<FieldUnit, bool> NoneVisited = _ => false;

    [Fact]
    public void TheOverviewCountsEveryKindAcrossTheWholeMap()
    {
        var view = View(
            Door(100, 0), Door(90_000, 0),
            Chest(0, 200), Chest(50_000, 0, opened: true), Chest(-70_000, 0),
            Person(10, 10), Person(20_000, 0), Person(0, -40_000), Person(5, 5));

        var line = AreaOverview.Summary(view, unit => unit.X == 100, openedKnown: true);

        Assert.Equal("This area: 2 doors, 1 not visited; 3 chests, 1 opened; 4 people.", line);
    }

    [Fact]
    public void AKindWithNoneIsLeftOut()
    {
        var line = AreaOverview.Summary(View(Person(10, 0)), NoneVisited, openedKnown: true);

        Assert.Equal("This area: 1 person.", line);
    }

    [Fact]
    public void AnAreaWithNothingSaysSo()
    {
        Assert.Equal("This area: nothing found.", AreaOverview.Summary(View(), NoneVisited, openedKnown: true));
    }

    [Theory]
    [InlineData(0, "2 doors, none visited")]
    [InlineData(1, "2 doors, 1 not visited")]
    [InlineData(2, "2 doors, all visited")]
    public void TheDoorsSayHowManyAreLeft(int visitedCount, string expected)
    {
        var view = View(Door(100, 0), Door(200, 0));

        var line = AreaOverview.Summary(view, unit => unit.X <= 100 * visitedCount, openedKnown: true);

        Assert.Equal($"This area: {expected}.", line);
    }

    [Theory]
    [InlineData(false, "1 door, not visited")]
    [InlineData(true, "1 door, visited")]
    public void OneDoorSaysWhetherItWasVisited(bool visited, string expected)
    {
        Assert.Equal($"This area: {expected}.",
            AreaOverview.Summary(View(Door(100, 0)), _ => visited, openedKnown: true));
    }

    [Theory]
    [InlineData(0, "2 chests, none opened")]
    [InlineData(2, "2 chests, all opened")]
    public void TheChestsSayHowManyAreOpened(int opened, string expected)
    {
        var view = View(Chest(0, 100, opened: opened > 0), Chest(0, 200, opened: opened > 1));

        Assert.Equal($"This area: {expected}.", AreaOverview.Summary(view, NoneVisited, openedKnown: true));
    }

    [Fact]
    public void WithoutTheOpenedStateTheChestsAreOnlyCounted()
    {
        var line = AreaOverview.Summary(View(Chest(0, 100), Chest(0, 200)), NoneVisited, openedKnown: false);

        Assert.Equal("This area: 2 chests.", line);
    }

    [Fact]
    public void ItemsEnemiesAndThingsToExamineAreCountedAndTakenItemsAreNot()
    {
        var view = View(
            new FieldUnit(FieldKind.Pickup, 0, 0, 100), new FieldUnit(FieldKind.Pickup, 0, 0, 200, Taken: true),
            new FieldUnit(FieldKind.Enemy, 0, 0, 300), new FieldUnit(FieldKind.Enemy, 0, 0, 400),
            new FieldUnit(FieldKind.Examinable, 0, 0, 500));

        var line = AreaOverview.Summary(view, NoneVisited, openedKnown: true);

        Assert.Equal("This area: 1 item; 2 enemies; 1 thing to examine.", line);
    }

    [Fact]
    public void ExitsTheNamesTableNamesAreCountedAsExits()
    {
        var view = View(
            Door(100, 0) with { Called = NearbyKind.Exit, Name = "Town gate" },
            Door(150, 0) with { Called = NearbyKind.Exit, Name = "Town gate" },
            Door(300, 0) with { Called = NearbyKind.Exit, Name = "Harbour" });

        var line = AreaOverview.Summary(view, unit => unit.X == 150, openedKnown: true);

        Assert.Equal("This area: 2 exits, 1 not visited.", line);
    }

    [Fact]
    public void DoorsAndExitsTogetherSayBoth()
    {
        var view = View(Door(100, 0), Door(300, 0) with { Called = NearbyKind.Exit, Name = "Harbour" });

        var line = AreaOverview.Summary(view, NoneVisited, openedKnown: true);

        Assert.Equal("This area: 2 doors and exits, none visited.", line);
    }

    [Theory]
    [InlineData(1, 1, "1 person, a shopkeeper")]
    [InlineData(4, 1, "4 people, 1 of them a shopkeeper")]
    [InlineData(4, 2, "4 people, 2 of them shopkeepers")]
    [InlineData(2, 2, "2 people, both shopkeepers")]
    [InlineData(3, 3, "3 people, all shopkeepers")]
    [InlineData(3, 0, "3 people")]
    public void ThePeopleSayHowManyOfThemAreShopkeepers(int people, int keepers, string expected)
    {
        var view = View([.. Enumerable.Range(0, people).Select(i => Person(i * 100, 0))]);

        var line = AreaOverview.Summary(view, NoneVisited, openedKnown: true, shopkeeper: unit => unit.X < keepers * 100);

        Assert.Equal($"This area: {expected}.", line);
    }

    // #2429: the people who give or take a quest now, after the shopkeepers.
    [Theory]
    [InlineData(1, 1, 0, "1 person, a quest giver")]
    [InlineData(1, 0, 1, "1 person, takes a quest")]
    [InlineData(4, 1, 0, "4 people, 1 quest giver")]
    [InlineData(4, 2, 0, "4 people, 2 quest givers")]
    [InlineData(4, 0, 1, "4 people, 1 takes a quest")]
    [InlineData(4, 0, 2, "4 people, 2 take quests")]
    [InlineData(4, 1, 1, "4 people, 1 quest giver, 1 takes a quest")]
    [InlineData(3, 0, 0, "3 people")]
    public void ThePeopleSayHowManyGiveOrTakeAQuest(int people, int givers, int takers, string expected)
    {
        var view = View([.. Enumerable.Range(0, people).Select(i => Person(i * 100, 0))]);

        var line = AreaOverview.Summary(view, NoneVisited, openedKnown: true, quest: unit =>
            (unit.X < givers * 100 ? QuestRole.Gives : QuestRole.None) |
            (unit.X >= (people - takers) * 100 ? QuestRole.Takes : QuestRole.None));

        Assert.Equal($"This area: {expected}.", line);
    }

    [Fact]
    public void QuestPeopleFollowTheShopkeepers()
    {
        var view = View(Person(0, 0), Person(100, 0));

        var line = AreaOverview.Summary(
            view, NoneVisited, openedKnown: true, shopkeeper: unit => unit.X == 0, quest: unit =>
                unit.X == 100 ? QuestRole.Gives : QuestRole.None);

        Assert.Equal("This area: 2 people, 1 of them a shopkeeper, 1 quest giver.", line);
    }

    [Fact]
    public void TheDetailsSayEachDoorNearestFirstWithWhereItLeadsAndWhetherItWasVisited()
    {
        var view = View(Door(0, 1000), Door(0, 300) with { Name = "Door to Inn" }, Person(0, 50));

        var line = AreaOverview.Details(view, unit => unit.Name is not null);

        Assert.Equal("Doors: Door to Inn, 3 steps ahead, visited. Door, 10 steps ahead, not visited.", line);
    }

    [Fact]
    public void WithClockHoursTheDetailsSayEachDoorsHour()
    {
        var view = View(Door(0, 300) with { Name = "Door to Inn" });

        Assert.Equal(
            "Doors: Door to Inn, 12 o'clock, 3 steps, not visited.", AreaOverview.Details(view, _ => false, clock: true));
    }

    [Fact]
    public void TheDetailsOfAnAreaWithNoDoorsSaySo()
    {
        Assert.Equal("No doors or exits found in this area.", AreaOverview.Details(View(Person(0, 50)), NoneVisited));
    }

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: 7);

    private static FieldUnit Door(float x, float z) => new(FieldKind.Door, x, 0, z);

    private static FieldUnit Chest(float x, float z, bool opened = false) =>
        new(FieldKind.Chest, x, 0, z, Opened: opened);

    private static FieldUnit Person(float x, float z) => new(FieldKind.Person, x, 0, z);
}
