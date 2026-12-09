namespace Metaphor.Core.Tests;

/// <summary>Where the field reward grant hook keeps each grant's items until the Result line takes them (#696).
/// Made-up items and times.</summary>
[Trait("Category", "Unit")]
public sealed class FieldRewardGrantsTests
{
    private static readonly FieldRewardItem Herb = new(0x4001, 1);
    private static readonly FieldRewardItem Ore = new(0x4002, 2);

    private long now = 1000;
    private readonly FieldRewardGrants grants;

    public FieldRewardGrantsTests() => grants = new FieldRewardGrants(() => now);

    [Fact]
    public void TakeReturnsTheItemsGrantedSinceInOrder()
    {
        grants.Granted(new FieldRewardGrant([Herb]));
        now += 100;
        grants.Granted(new FieldRewardGrant([Ore]));

        Assert.Equal([Herb, Ore], grants.Take(1000));
    }

    [Fact]
    public void AGrantBeforeSinceIsDropped()
    {
        grants.Granted(new FieldRewardGrant([Herb]));
        now += 100;
        grants.Granted(new FieldRewardGrant([Ore]));

        Assert.Equal([Ore], grants.Take(1001));
        Assert.Empty(grants.Take(0));
    }

    [Fact]
    public void TakenItemsAreNotTakenAgain()
    {
        grants.Granted(new FieldRewardGrant([Herb]));

        Assert.Single(grants.Take(0));
        Assert.Empty(grants.Take(0));
    }

    [Fact]
    public void AGrantWithNoItemsIsNotKept()
    {
        for (var n = 0; n < FieldRewardGrants.Kept; n++)
        {
            grants.Granted(new FieldRewardGrant([Herb]));
        }
        grants.Granted(new FieldRewardGrant([]));

        Assert.Equal(FieldRewardGrants.Kept, grants.Take(0).Count);
    }

    [Fact]
    public void OnlyTheLatestGrantsAreKept()
    {
        for (var n = 0; n <= FieldRewardGrants.Kept; n++)
        {
            grants.Granted(new FieldRewardGrant([new FieldRewardItem(0x4000 + n, 1)]));
        }

        var kept = grants.Take(0);

        Assert.Equal(FieldRewardGrants.Kept, kept.Count);
        Assert.Equal(0x4001, kept[0].ItemId);
    }
}
