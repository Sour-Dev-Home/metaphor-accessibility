using System.Globalization;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>What kind of shop a door leads to (#2526), over the shipped doors and people: the street of the session of
/// 2026-12-30, a town whose doors have no position, and a room with two shops.</summary>
[Trait("Category", "Unit")]
public sealed class ShopKindsTests
{
    private static readonly Lazy<PeoplePlacements> People =
        new(() => PeoplePlacements.Shipped(problem => Assert.Fail(problem)));

    // The interiors' field files by map id, as the shipped doors' "to" rows pair them.
    private static string? FieldOf(int map) => map switch
    {
        2 => "f_0001_002",
        20 => "f_0011_001",
        22 => "f_0011_003",
        23 => "f_0011_004",
        24 => "f_0011_005",
        25 => "f_0011_006",
        36 => "f_0013_003",
        45 => "f_0014_003",
        _ => null,
    };

    private static ShopKinds Kinds() =>
        new(FieldLinks.ForMap, FieldOf, field => People.Value.On(field));

    [Theory]
    [InlineData("-15021.8,-1544,14417.3", "weapon shop")]
    [InlineData("-17154.6,-1550,14042.9", "armour shop")]
    [InlineData("-17083.7,-1135,16631.2", "general store")]
    [InlineData("-19050,-1736,9824", "magic shop")]
    // The inn's.
    [InlineData("-26042.7,-2143,6250.8", null)]
    public void AStreetsDoorsSayTheirShop(string at, string? expected)
    {
        var place = at.Split(',').Select(part => float.Parse(part, CultureInfo.InvariantCulture)).ToArray();

        Assert.Equal(expected, Kinds().Of(2, new FieldUnit(FieldKind.Door, place[0], place[1], place[2])));
    }

    [Theory]
    [InlineData(9, 36, "weapon shop")]
    [InlineData(12, 45, "weapon and armour shop")]
    public void ADoorIsKnownByItsLabelWithoutAPosition(int town, int inside, string expected)
    {
        var label = FieldLinks.ForMap(town)!.MapByLabel.Single(door => door.Value == inside).Key;

        Assert.Equal(expected, Kinds().Of(town, new FieldUnit(FieldKind.Door, 0, 0, 0, NameKey: label)));
    }

    [Fact]
    public void AShopsDoorOutAndAPersonSayNoKind()
    {
        var label = FieldLinks.ForMap(22)!.MapByLabel.Single().Key;

        Assert.Null(Kinds().Of(22, new FieldUnit(FieldKind.Door, 0, 0, 0, NameKey: label)));
        Assert.Null(Kinds().Of(2, new FieldUnit(FieldKind.Person, -15021.8f, -1544, 14417.3f)));
        Assert.Null(Kinds().Of(9999, new FieldUnit(FieldKind.Door, 0, 0, 0)));
    }

    [Fact]
    public void TheKindFollowsTheDoorsName()
    {
        var view = new FieldView(0, 0, 0, 0, [new FieldUnit(FieldKind.Door, 0, 0, 1200, "Door to Old Anvil")]);

        Assert.Equal("Doors: Door to Old Anvil, weapon shop, 12 steps ahead, not visited.",
            AreaOverview.Details(view, _ => false, shop: _ => "weapon shop"));
    }
}
