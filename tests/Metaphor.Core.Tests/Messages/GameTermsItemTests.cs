using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>An <c>&lt;ITEM n form&gt;</c> tag (#83, #108): its number is an item ID, named through the item tables
/// (docs/findings/item-tag-numbers-are-item-ids.md) while "more term names" is tested. The names are made up.</summary>
[Trait("Category", "Unit")]
public sealed class GameTermsItemTests
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [0x509C] = "Parchwater\n<WAIT>",
        [0x5005] = "Pigeon <COLOR 3>Parcel<COLOR -1>",
    };

    private static (TextCleaner Cleaner, List<string> Missing, List<int> Asked) Cleaner(bool moreTerms)
    {
        var missing = new List<string>();
        var asked = new List<int>();
        var terms = new GameTerms(
            new MessageFilePositions(GameTerms.Steam18330018), (tag, args) => missing.Add($"{tag} {args}"),
            moreTerms: () => moreTerms,
            items: id =>
            {
                asked.Add(id);
                return Names.GetValueOrDefault(id);
            });
        return (new TextCleaner(GameTerms.Rules, terms.Placeholder), missing, asked);
    }

    [Theory]
    [InlineData("I handed the flask of <ITEM 20636 2> to Edeni.", "I handed the flask of Parchwater to Edeni.")]
    [InlineData("buy a <ITEM 20485 2> in Komero", "buy a Pigeon Parcel in Komero")]
    [InlineData("I used the <ITEM 20636 0>.", "I used the Parchwater.")]
    public void WithMoreTermNamesOnAnItemTagSaysTheItemsName(string text, string spoken)
    {
        var (cleaner, missing, _) = Cleaner(moreTerms: true);

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    [Fact]
    public void WithMoreTermNamesOffAnItemTagSaysItsStandInAndAsksNoTable()
    {
        var (cleaner, missing, asked) = Cleaner(moreTerms: false);

        Assert.Equal("a flask of item", cleaner.Clean("a flask of <ITEM 20636 2>"));
        Assert.Equal(["ITEM 20636 2"], missing);
        Assert.Empty(asked);
    }

    [Theory]
    [InlineData("<ITEM 65535 2>", "ITEM 65535 2")]
    [InlineData("<ITEM 16384 2>", "ITEM 16384 2")]
    public void AnItemNoTableNamesSaysItsStandIn(string text, string reported)
    {
        var (cleaner, missing, _) = Cleaner(moreTerms: true);

        Assert.Equal("item", cleaner.Clean(text));
        Assert.Equal([reported], missing);
    }

    [Fact]
    public void AnItemsIconFormStillSaysNothingAndAsksNoTable()
    {
        var (cleaner, _, asked) = Cleaner(moreTerms: true);

        Assert.Equal("Lip Rouge", cleaner.Clean("<ITEM 20636 1>Lip Rouge"));
        Assert.Empty(asked);
    }
}
