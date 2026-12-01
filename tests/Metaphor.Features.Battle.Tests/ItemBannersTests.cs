using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The item banner said by name (#1272): a kind 1 banner's id is an item ID, said as the name the item list
/// learned for it, once per use. Made-up ids and names only.</summary>
[Trait("Category", "Unit")]
public sealed class ItemBannersTests
{
    private const int Stinger = 0x4010;

    private readonly RecordingAnnouncer announcer = new();
    private readonly BattleItemNames names = new();
    private long now = 5_000;
    private readonly ItemBanners items;

    public ItemBannersTests()
    {
        names.Learn(Stinger, "Test Stinger");
        items = new ItemBanners(names.NameOf, announcer, () => now);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void AnItemBannerSaysTheNameTheListLearnedQueued()
    {
        items.Used(Stinger);

        Assert.Equal(["Test Stinger"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void AnItemTheListNeverShowedSaysNothing()
    {
        items.Used(0x4011);

        Assert.Empty(Said());
    }

    [Fact]
    public void TheSameBannerShownTwiceForOneUseIsSaidOnce()
    {
        items.Used(Stinger);
        now += 300;
        items.Used(Stinger);
        now += ItemBanners.RepeatMilliseconds;
        items.Used(Stinger);

        Assert.Equal(["Test Stinger", "Test Stinger"], Said());
    }

    [Fact]
    public void AKindOneBannerReachesTheItemSpeechThroughTheBanners()
    {
        var heard = new List<int>();
        var banners = new BattleBanners(
            new MessageFilePositions([]), announcer, new TextCleaner(TextCleanerRules.None), () => now)
        {
            Item = heard.Add,
        };

        Assert.Null(banners.Shown(ItemBanners.ItemKind, Stinger));
        banners.Shown(BattleBanners.MoveKind, 7);

        Assert.Equal([Stinger], heard);
    }

    [Fact]
    public void LearnedNamesAreFoundByIdAndTheLatestWins()
    {
        names.Learn(Stinger, "Renamed");

        Assert.Equal("Renamed", names.NameOf(Stinger));
        Assert.Null(names.NameOf(1));
    }
}
