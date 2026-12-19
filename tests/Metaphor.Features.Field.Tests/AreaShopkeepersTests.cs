namespace Metaphor.Features.Field.Tests;

/// <summary>The area overview's shopkeepers (#2169): a person loaded at a people-table spot whose name or script names a
/// shop, the nearest one to each spot within reach, each counted once. Made-up fields, names and positions only.</summary>
[Trait("Category", "Unit")]
public sealed class AreaShopkeepersTests
{
    [Fact]
    public void ASpotIsAShopWhenItsScriptOrItsNameNamesOne()
    {
        var placements = PeoplePlacements.Parse(Json(
            Row(0, "npc_test_SHOP_01", "-", 0), Row(1, "npc_test_07", "npc_test_SHOP_02", 1000), Row(2, "npc_test_08", "-", 2000)));

        Assert.Equal([true, true, false], placements.On("f_9999_001").Select(spot => spot.Shop));
    }

    [Fact]
    public void ThePersonAtAShopSpotIsItsShopkeeper()
    {
        var keeper = Person(10, 0);
        var other = Person(5000, 0);

        var shopkeeper = AreaShopkeepers.Of([Spot(0, 0)], [keeper, other]);

        Assert.True(shopkeeper(keeper));
        Assert.False(shopkeeper(other));
    }

    [Fact]
    public void OnlyTheNearestPersonToASpotCounts()
    {
        var keeper = Person(20, 0);
        var customer = Person(150, 0);

        var shopkeeper = AreaShopkeepers.Of([Spot(0, 0)], [customer, keeper]);

        Assert.Equal([keeper], new[] { customer, keeper }.Where(shopkeeper));
    }

    [Fact]
    public void NoOneBeyondReachOfASpotIsAShopkeeper()
    {
        var far = Person(AreaShopkeepers.Reach + 1, 0);

        Assert.False(AreaShopkeepers.Of([Spot(0, 0)], [far])(far));
    }

    [Fact]
    public void SpotsThatAreNoShopAndThingsThatAreNoPersonAreLeftOut()
    {
        var person = Person(0, 0);
        var door = new FieldUnit(FieldKind.Door, 0, 0, 0);

        var shopkeeper = AreaShopkeepers.Of([Spot(0, 0, shop: false), Spot(0, 0)], [door, person]);

        Assert.False(shopkeeper(door));
        Assert.True(shopkeeper(person));
        Assert.False(AreaShopkeepers.Of([Spot(0, 0, shop: false)], [person])(person));
    }

    [Fact]
    public void APersonSaidAsSomethingToExamineIsNoShopkeeperAndTakesNoSpot()
    {
        var igniter = Person(5, 0) with { CheckPrompt = true };
        var keeper = Person(50, 0);

        var shopkeeper = AreaShopkeepers.Of([Spot(0, 0)], [igniter, keeper]);

        Assert.False(shopkeeper(igniter));
        Assert.True(shopkeeper(keeper));
    }

    private static PersonPlacement Spot(float x, float z, bool shop = true) =>
        new("f_9999_001", 0, null, new(x, 0, z), Gates, Shop: shop);

    private static readonly PlacementGates Gates =
        new(PlacementGates.AllSlots, PlacementGates.AllWeekdays, PlacementGates.AllWeather, [], [], [], null, [], 0);

    private static FieldUnit Person(float x, float z) => new(FieldKind.Person, x, 0, z);

    private static string Json(params string[] rows) =>
        $$"""{"format": 1, "people": [{{string.Join(", ", rows)}}], "followers": []}""";

    private static string Row(int row, string name, string script, float x) => $$"""
        {"field": "f_9999_001", "row": {{row}}, "name": "{{name}}", "script": "{{script}}", "function": "-",
         "at": [{{x}}, 0.0, 0.0], "area": 0, "from": null, "until": null, "chapters": null, "slots": ["asa"],
         "weekdays": "11111", "weather": "1111", "hidden": [], "days": null, "hiddenDays": [], "holiday": 0}
        """;
}
