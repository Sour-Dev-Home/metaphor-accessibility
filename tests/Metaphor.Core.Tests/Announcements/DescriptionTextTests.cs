using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>Description text (#1563): <c>&lt;HERO_NAME&gt;</c> says the typed name, or "the protagonist" when there is
/// none, and is never dropped; the dialogue's shared cleaner still drops it. Invented sentences only.</summary>
[Trait("Category", "Unit")]
public sealed class DescriptionTextTests
{
    // The dialogue's rules: the tag is a placeholder whose value, here, can't be read, so it drops.
    private static readonly TextCleaner Dialogue = new(GameNames.Rules, _ => null);

    private static DescriptionText Named(string? name) => new(Dialogue, () => name);

    [Fact]
    public void TheTagAtTheStartSaysTheName() =>
        Assert.Equal("Aster opens the gate.", Named("Aster").Clean("<HERO_NAME> opens the gate."));

    [Fact]
    public void TheTagMidSentenceSaysTheName() =>
        Assert.Equal("A crow lands beside Aster.", Named("Aster").Clean("A crow lands beside <HERO_NAME>."));

    [Fact]
    public void TheTagTwiceSaysTheNameTwice() =>
        Assert.Equal(
            "Aster waves; the guard waves back at Aster.",
            Named("Aster").Clean("<HERO_NAME> waves; the guard waves back at <HERO_NAME>."));

    [Fact]
    public void TheTagBeforeAPossessiveKeepsIt() =>
        Assert.Equal("Aster's cloak flutters.", Named("Aster").Clean("<HERO_NAME>'s cloak flutters."));

    [Fact]
    public void WithNoNameTheStartSaysTheProtagonistCapitalised() =>
        Assert.Equal("The protagonist opens the gate.", Named(null).Clean("<HERO_NAME> opens the gate."));

    [Theory]
    [InlineData("Rain falls. <HERO_NAME> waits.", "Rain falls. The protagonist waits.")]
    [InlineData("Look out! <HERO_NAME> ducks.", "Look out! The protagonist ducks.")]
    [InlineData("Who knocks? <HERO_NAME>'s friend.", "Who knocks? The protagonist's friend.")]
    public void WithNoNameAfterASentenceEndTheProtagonistIsCapitalised(string text, string said) =>
        Assert.Equal(said, Named(null).Clean(text));

    [Fact]
    public void WithNoNameMidSentenceTheProtagonistIsLowerCase() =>
        Assert.Equal("A crow lands beside the protagonist.", Named(null).Clean("A crow lands beside <HERO_NAME>."));

    [Fact]
    public void AnEmptyNameCountsAsNone() =>
        Assert.Equal("The protagonist sits.", Named("  ").Clean("<HERO_NAME> sits."));

    [Fact]
    public void AFailedReadFallsBack()
    {
        var text = new DescriptionText(Dialogue, () => throw new InvalidOperationException("read failed"));
        Assert.Equal("The protagonist sits.", text.Clean("<HERO_NAME> sits."));
    }

    [Fact]
    public void OtherTagsStillGoThroughTheCleaner() =>
        Assert.Equal("Aster nods.", Named("Aster").Clean("<NS><HERO_NAME> nods."));

    [Fact]
    public void ANameThatLooksLikeATagIsSaidAsTyped() =>
        Assert.Equal("<NS> nods.", Named("<NS>").Clean("<HERO_NAME> nods."));

    [Fact]
    public void TheNameIsReadOnceForATextThatHasTheTag()
    {
        var reads = 0;
        var text = new DescriptionText(Dialogue, () =>
        {
            reads++;
            return "Aster";
        });
        text.Clean("<HERO_NAME> and <HERO_NAME>.");
        text.Clean("No tag here.");
        Assert.Equal(1, reads);
    }

    [Fact]
    public void DialogueStillDropsTheTag() =>
        Assert.Equal("opens the gate.", Dialogue.Clean("<HERO_NAME> opens the gate."));
}
