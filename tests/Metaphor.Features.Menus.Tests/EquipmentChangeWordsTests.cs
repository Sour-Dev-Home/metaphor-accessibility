using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>What equipping an item changes against the one worn (#157), in words, as the Equipment item list says it:
/// the screen shows these only as arrows. Made-up stats.</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentChangeWordsTests
{
    private static EquipmentItem Weapon(int attack, int hit, params int[] bonuses) =>
        new(0x0001, "hash", [new(EquipmentStat.Attack, attack), new(EquipmentStat.Hit, hit)]) { Bonuses = bonuses };

    [Fact]
    public void EachStatThatDiffersSaysUpOrDownAndBy()
    {
        Assert.Equal("Attack up 20, Hit down 5", EquipmentStatWords.Changes(Weapon(120, 90), Weapon(100, 95)));
    }

    [Fact]
    public void AStatThatStaysTheSameIsLeftOut()
    {
        Assert.Equal("Attack up 3", EquipmentStatWords.Changes(Weapon(103, 95), Weapon(100, 95)));
    }

    [Fact]
    public void NoDifferenceSaysNoChange()
    {
        Assert.Equal("no change", EquipmentStatWords.Changes(Weapon(100, 95), Weapon(100, 95)));
    }

    // #156's bonuses to St, Ma, En, Ag and Lk change too when both are read.
    [Fact]
    public void BonusesToTheFiveStatsAreSaidAfterTheItemsStats()
    {
        Assert.Equal("Attack up 1, Strength up 2, Luck down 1",
            EquipmentStatWords.Changes(Weapon(101, 95, 2, 0, 0, 0, 0), Weapon(100, 95, 0, 0, 0, 0, 1)));
    }

    [Fact]
    public void UnreadBonusesAreLeftOut()
    {
        Assert.Equal("no change", EquipmentStatWords.Changes(Weapon(100, 95, 2, 0, 0, 0, 0), Weapon(100, 95)));
    }

    // An accessory has no stats; with no bonuses read either there is nothing to compare, so nothing is said.
    [Fact]
    public void ItemsWithNothingToCompareSayNothing()
    {
        var ring = new EquipmentItem(0x3002, "hash", []);
        Assert.Null(EquipmentStatWords.Changes(ring, ring));
    }
}
