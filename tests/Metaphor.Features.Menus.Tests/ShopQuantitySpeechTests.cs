using Metaphor.Core.Announcements;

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
        var speech = new ShopQuantitySpeech(announcer);

        speech.Stepped(2, 120);
        speech.Stepped(3, 120);

        Assert.Equal(["2, total 240 money", "3, total 360 money"], announcer.Said.Select(said => said.Text));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void AStepSaysNothingWhileTheShopMenuIsOff()
    {
        new ShopQuantitySpeech(announcer) { On = () => false }.Stepped(2, 120);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnUnreadableStepSaysNothing()
    {
        new ShopQuantitySpeech(announcer).Stepped(-1, 120);

        Assert.Empty(announcer.Said);
    }
}
