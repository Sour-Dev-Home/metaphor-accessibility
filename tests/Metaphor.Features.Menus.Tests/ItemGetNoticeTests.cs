using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The item-get banner (#542), as the Debug session logs of 2026-11-22 to 2026-11-30 ran: a field pickup is
/// <c>ActionGuideLayout</c> animation 1810, then 9 to 17 ms later the item's name fetched with flags 8 and its
/// description with flags 7; the item window's open fetches its names in the same millisecond
/// (docs/findings/item-get-banner-two-routes.md). Made-up texts.</summary>
[Trait("Category", "Unit")]
public sealed class ItemGetNoticeTests
{
    private const int First = 5000;
    private const int Name = 8;
    private const int Description = 7;
    // One message per file except the equipment names, in serial order from First.
    private static readonly (string File, string Label, string Text)[] Messages =
    [
        (MessageSerials.ItemNames, "ItemName_Consumable_01", "Herb"),
        (MessageSerials.ItemDescriptions, "ItemText_Consumable_01", "A leaf."),
        (MessageSerials.EquipmentNames, "AccessoryName_MADOUKI_01", "Igniter"),
        (MessageSerials.EquipmentNames, "WeaponName_01", "Sword"),
        ("message/system/System_Message.msg", "System_General_16", "+Skill"),
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageSerials serials = new([
        new SerialRange(MessageSerials.ItemNames, First, 1),
        new SerialRange(MessageSerials.ItemDescriptions, First + 1, 1),
        new SerialRange(MessageSerials.EquipmentNames, First + 2, 2),
        new SerialRange("message/system/System_Message.msg", First + 4, 1),
    ]);
    private readonly ItemGetNotice notice;
    private long now = 10_000;

    public ItemGetNoticeTests()
    {
        foreach (var file in Messages.GroupBy(message => message.File))
        {
            serials.Observe(new MessageFileCompiled("EN/" + file.Key, 1, string.Join("\n\n",
                file.Select(message => $"//--------\n@{message.Label}\n{{\n{message.Text}\n}}"))));
        }
        notice = new ItemGetNotice(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Fetched(string label, int flags) =>
        notice.Observe(new SerialResolved(First + Array.FindIndex(Messages, message => message.Label == label), flags));

    private void Guide(int animation = ItemGetNotice.PickupAnimation) =>
        notice.Played(new LayoutAnimation(ItemGetNotice.Layout, animation));

    [Fact]
    public void AFieldPickupSaysTheItemsNameQueued()
    {
        Guide();
        now += 11;
        Fetched("ItemName_Consumable_01", Name);
        Fetched("ItemText_Consumable_01", Description);

        Assert.Equal(["Got Herb"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    // #1586: the Debug trail hears each item name and its route even with the notice off, which then says nothing.
    [Fact]
    public void TheTrailHearsEachNameAndItsRouteWithTheNoticeOff()
    {
        var got = new List<(string Name, bool Window)>();
        var quiet = new ItemGetNotice(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now)
        {
            On = () => false,
            Got = (name, window) => got.Add((name, window)),
        };

        quiet.Played(new LayoutAnimation(ItemGetNotice.Layout, ItemGetNotice.PickupAnimation));
        Assert.True(quiet.Listening);
        quiet.Observe(new SerialResolved(First, Name));
        quiet.Observe(new SerialResolved(First + 1, Description));
        now += 1000;
        quiet.ItemWindowOpened();
        quiet.Observe(new SerialResolved(First + 3, Name));

        Assert.Equal([("Herb", false), ("Sword", true)], got);
        Assert.Empty(Said());
    }

    [Fact]
    public void ANameFetchedOutsideTheWatchSaysNothing()
    {
        Fetched("ItemName_Consumable_01", Name);
        Guide();
        now += ItemGetNotice.WatchMilliseconds + 1;
        Fetched("ItemName_Consumable_01", Name);

        Assert.Empty(Said());
    }

    [Fact]
    public void OnlyAnItemOrEquipmentNameWithTheNameFlagsIsSaid()
    {
        Guide();
        Fetched("ItemName_Consumable_01", Description);
        Fetched("System_General_16", Name);
        Fetched("ItemText_Consumable_01", Name);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnotherGuideAnimationOpensNoWatch()
    {
        Guide(1811);
        Fetched("ItemName_Consumable_01", Name);

        Assert.Empty(Said());
    }

    [Fact]
    public void TheItemWindowSaysEachItemOnce()
    {
        notice.ItemWindowOpened();
        Fetched("AccessoryName_MADOUKI_01", Name);
        Fetched("System_General_16", Description);
        Fetched("WeaponName_01", Name);
        Fetched("AccessoryName_MADOUKI_01", Name);

        Assert.Equal(["Got Igniter", "Got Sword"], Said());
    }

    [Fact]
    public void ASecondPickupOfTheSameItemIsSaidAgain()
    {
        Guide();
        Fetched("ItemName_Consumable_01", Name);
        now += 5_000;
        Guide();
        Fetched("ItemName_Consumable_01", Name);

        Assert.Equal(["Got Herb", "Got Herb"], Said());
    }

    [Fact]
    public void AWindowOpeningInAPickupsWatchDoesNotRepeatItsName()
    {
        Guide();
        Fetched("ItemName_Consumable_01", Name);
        now += 10;
        notice.ItemWindowOpened();
        Fetched("ItemName_Consumable_01", Name);

        Assert.Equal(["Got Herb"], Said());
    }

    [Fact]
    public void TheItemWindowSaysAnItemsDescriptionAfterItsNameQueued()
    {
        notice.ItemWindowOpened();
        Fetched("ItemName_Consumable_01", Name);
        Fetched("ItemText_Consumable_01", Description);

        Assert.Equal(["Got Herb", "A leaf."], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    // #1305: the description said by the loot window can be repeated, for a while.
    [Fact]
    public void TheLootWindowsDescriptionIsOnScreenForRepeatUntilItGoesStale()
    {
        Assert.Null(notice.OnScreen);
        notice.ItemWindowOpened();
        Fetched("ItemName_Consumable_01", Name);
        Assert.Null(notice.OnScreen);
        Fetched("ItemText_Consumable_01", Description);

        Assert.Equal("A leaf.", notice.OnScreen);
        now += ItemGetNotice.RepeatMilliseconds;
        Assert.Equal("A leaf.", notice.OnScreen);
        now += 1;
        Assert.Null(notice.OnScreen);
    }

    // #1760: the loot repeat ends when the window closes, not 30 s later.
    [Fact]
    public void ForgetEndsTheLootDescriptionAtOnce()
    {
        notice.ItemWindowOpened();
        Fetched("ItemText_Consumable_01", Description);
        Assert.Equal("A leaf.", notice.OnScreen);

        notice.Forget();

        Assert.Null(notice.OnScreen);
    }

    [Fact]
    public void ANewLootWindowForgetsTheLastDescriptionAndAFieldPickupHasNone()
    {
        notice.ItemWindowOpened();
        Fetched("ItemText_Consumable_01", Description);
        now += 1_000;

        notice.ItemWindowOpened();

        Assert.Null(notice.OnScreen);
        now += 1_000;
        Guide();
        Fetched("ItemText_Consumable_01", Description);
        Assert.Null(notice.OnScreen);
    }

    [Fact]
    public void AFieldPickupDoesNotSayTheDescription()
    {
        Guide();
        Fetched("ItemName_Consumable_01", Name);
        Fetched("ItemText_Consumable_01", Description);

        Assert.Equal(["Got Herb"], Said());
    }

    [Fact]
    public void AWindowWatchEndedSaysNoDescription()
    {
        notice.ItemWindowOpened();
        now += ItemGetNotice.WatchMilliseconds + 1;
        Fetched("ItemText_Consumable_01", Description);

        Assert.Empty(Said());
    }

    [Fact]
    public void ItListensOnlyDuringTheWatchAndWhileOn()
    {
        var on = true;
        var gated = new ItemGetNotice(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now)
        {
            On = () => on,
        };
        Assert.False(gated.Listening);

        gated.Played(new LayoutAnimation(ItemGetNotice.Layout, ItemGetNotice.PickupAnimation));
        Assert.True(gated.Listening);
        on = false;
        Assert.False(gated.Listening);
        gated.Observe(new SerialResolved(First, Name));
        Assert.Empty(Said());

        on = true;
        now += ItemGetNotice.WatchMilliseconds + 1;
        Assert.False(gated.Listening);
    }

    [Fact]
    public void ItHearsOnlyTheActionGuideLayout() =>
        Assert.Equal(["ActionGuideLayout@ui@app"], notice.Layouts);

    [Fact]
    public void TheItemWindowsHandTheOpenOn()
    {
        var windows = new ItemGetWindows();
        windows.Observe(notice);

        windows.Opened();
        Fetched("ItemName_Consumable_01", Name);

        Assert.Equal(["Got Herb"], Said());
    }
}
