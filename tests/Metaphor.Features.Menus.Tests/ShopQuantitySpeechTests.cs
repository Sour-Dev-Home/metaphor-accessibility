using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The shop's quantity step (#197): each up or down press the hook hears says the new count and the total,
/// interrupting the last; an unreadable step says nothing. Hook events in, announcements out.</summary>
[Trait("Category", "Unit")]
public sealed class ShopQuantitySpeechTests
{
    private readonly RecordingAnnouncer announcer = new();

    [Fact]
    public void EachStepSaysTheCountAndTheTotalInterrupting()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Stepped(2, 120);
        speech.Stepped(3, 120);

        Assert.Equal(["2, total 240 money", "3, total 360 money"], announcer.Said.Select(said => said.Text));
        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.Navigation, said.Kind)); // #1326
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void AStepSaysNothingWhileTheShopMenuIsOff()
    {
        new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System, On = () => false }.Stepped(2, 120);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnUnreadableStepSaysNothing()
    {
        new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System }.Stepped(-1, 120);

        Assert.Empty(announcer.Said);
    }

    private static CursorInput Opened(long manager, ShopQuantity? quantity, string screenClass = ShopRows.QuantityClass) =>
        new(manager, ClassRva: 0x100, Command: 1, Result: 1, Top: 0, Row: 0, Flags: 0x46, screenClass, Quantity: quantity);

    [Fact]
    public void ARepeatedStepAtTheSameCountAndPriceSaysNothingMore()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Stepped(1, 200);
        speech.Stepped(1, 200);
        speech.Stepped(1, 200);
        speech.Stepped(2, 200);
        speech.Stepped(2, 200);

        Assert.Equal(["1, total 200 money", "2, total 400 money"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void AChangedUnitPriceAtTheSameCountIsSaidAgain()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Stepped(2, 200);
        speech.Stepped(2, 250);

        Assert.Equal(["2, total 400 money", "2, total 500 money"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheBoxOpeningSaysTheStartingCountAndTotalBeforeAnyPress()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Observe(Opened(0xa0, new ShopQuantity(1, 1500)));

        Assert.Equal(["1, total 1500 money"], announcer.Said.Select(said => said.Text));
        Assert.True(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void TheStepHookFiringAfterTheOpeningAtTheSameCountSaysNothingMore()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Observe(Opened(0xa0, new ShopQuantity(1, 1500)));
        speech.Stepped(1, 1500);
        speech.Observe(Opened(0xa0, new ShopQuantity(1, 1500)));

        Assert.Equal(["1, total 1500 money"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ABoxOpenedAgainSaysItsStartingLineEvenAtTheSameCountAndPrice()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Observe(Opened(0xa0, new ShopQuantity(1, 1500)));
        speech.Observe(Opened(0xb0, new ShopQuantity(1, 1500)));

        Assert.Equal(["1, total 1500 money", "1, total 1500 money"], announcer.Said.Select(said => said.Text));
    }

    [Theory]
    [InlineData(ShopRows.ScreenClass)]
    [InlineData("ItemShopConfirmChoice@ope@ui@app")]
    public void ABoxOpenedAfterTheListOrConfirmTookFocusSaysItsLineAtTheSameObjectAndCount(string between)
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };

        speech.Stepped(1, 1500);
        speech.Observe(Opened(0x63f32050, new ShopQuantity(1, 1500), screenClass: between));
        speech.Stepped(1, 1500);
        speech.Stepped(1, 1500);

        Assert.Equal(["1, total 1500 money", "1, total 1500 money"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ABoxOpenedAfterAGapWithNoQuantityRecordSaysItsLineAtTheSameCount()
    {
        var clock = new StepClock();
        var speech = new ShopQuantitySpeech(announcer) { Clock = clock };

        speech.Stepped(1, 1500);
        clock.Advance(TimeSpan.FromMilliseconds(900));
        speech.Stepped(1, 1500);
        clock.Advance(TimeSpan.FromMilliseconds(1100));
        speech.Stepped(1, 1500);
        speech.Stepped(1, 1500);
        speech.Stepped(2, 1500);

        Assert.Equal(["1, total 1500 money", "1, total 1500 money", "2, total 3000 money"],
            announcer.Said.Select(said => said.Text));
    }

    private sealed class StepClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan by) => now += by;
    }

    [Fact]
    public void AnotherScreensInputAnUnreadQuantityOrTheMenuOffSaysNothingOnOpening()
    {
        var speech = new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System };
        speech.Observe(Opened(0xa0, new ShopQuantity(1, 1500), screenClass: ShopRows.ScreenClass));
        speech.Observe(Opened(0xa0, null));
        speech.Observe(Opened(0xa0, new ShopQuantity(-1, 1500)));
        new ShopQuantitySpeech(announcer) { Clock = TimeProvider.System, On = () => false }.Observe(Opened(0xa0, new ShopQuantity(1, 1500)));

        Assert.Empty(announcer.Said);
    }
}
