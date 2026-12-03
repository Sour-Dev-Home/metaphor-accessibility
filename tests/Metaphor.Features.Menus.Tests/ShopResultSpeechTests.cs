using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A shop purchase's or sale's result (#197): the money when the confirm box opens against the money at the
/// next shop input after it, said as "Total 360 money, 1140 money left". Cursor inputs and a purse in, announcements
/// out.</summary>
[Trait("Category", "Unit")]
public sealed class ShopResultSpeechTests
{
    private const string ConfirmClass = "ItemShopConfirmChoice@ope@ui@app";
    private readonly RecordingAnnouncer announcer = new();
    private int? money = 1500;

    private ShopResultSpeech Speech() => new(announcer, () => money);

    private static CursorInput Input(string screenClass) =>
        new(1, ClassRva: 0x100, Command: 1, Result: 1, Top: 0, Row: 0, Flags: 0x46, screenClass);

    [Fact]
    public void APurchaseSaysTheTotalAndTheMoneyLeft()
    {
        var speech = Speech();

        speech.Observe(Input(ConfirmClass));
        money = 1140;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Equal(["Total 360 money, 1140 money left"], announcer.Said.Select(said => said.Text));
        Assert.False(Assert.Single(announcer.Said).Interrupt);
    }

    [Fact]
    public void ASaleSaysWhatItGaveAndTheMoneyNow()
    {
        var speech = Speech();

        speech.Observe(Input(ConfirmClass));
        money = 1620;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Equal(["Total 120 money, 1620 money left"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheMoneyIsTakenAsTheConfirmBoxOpensNotOnLaterMovesInIt()
    {
        var speech = Speech();

        speech.Observe(Input(ConfirmClass));
        money = 1140;
        speech.Observe(Input(ConfirmClass));
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Equal(["Total 360 money, 1140 money left"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ACancelledConfirmSaysNothing()
    {
        var speech = Speech();

        speech.Observe(Input(ConfirmClass));
        speech.Observe(Input(ShopRows.QuantityClass));
        money = 900;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheShopsTopMenuEndsAConfirmSoALaterMoneyChangeSaysNothing()
    {
        var speech = Speech();

        speech.Observe(Input(ConfirmClass));
        speech.Observe(Input(ShopFocus.Top.ScreenClass));
        money = 900;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void WithoutAConfirmBoxAMoneyChangeSaysNothing()
    {
        var speech = Speech();

        money = 900;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnUnreadablePurseSaysNothing()
    {
        var speech = Speech();

        money = null;
        speech.Observe(Input(ConfirmClass));
        money = 900;
        speech.Observe(Input(ShopRows.ScreenClass));
        speech.Observe(Input(ConfirmClass));
        money = null;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void NothingIsSaidWhileTheShopMenuIsOff()
    {
        var speech = new ShopResultSpeech(announcer, () => money) { On = () => false };

        speech.Observe(Input(ConfirmClass));
        money = 1140;
        speech.Observe(Input(ShopRows.ScreenClass));

        Assert.Empty(announcer.Said);
    }
}
