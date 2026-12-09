using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>An <c>&lt;ITEM&gt;</c> or <c>&lt;ATTRIBUTE&gt;</c> tag numbered 65535 or 65534 (#108) takes its value from
/// message variable slot 0 or 1 as the line shows: an item ID or an attribute's position in its file
/// (docs/findings/item-and-attribute-tags-read-message-variables-static.md), while "more term names" is tested. The names
/// are made up.</summary>
[Trait("Category", "Unit")]
public sealed class GameTermsRuntimeValueTests
{
    private const string Attributes = """
        @AttributeName_01
        {
        Cut
        <WAIT>
        }

        @AttributeName_02
        {
        Blaze<COLOR -1>
        <WAIT>
        }
        """;

    private static readonly Dictionary<int, string> Items = new() { [0x509C] = "Parchwater\n<WAIT>" };

    private static (TextCleaner Cleaner, List<string> Missing, List<int> Read) Cleaner(
        bool moreTerms, Dictionary<int, int> slots, bool compiled = true)
    {
        var files = new MessageFilePositions([new("message/system/Attribute_Message.msg", 2)]);
        if (compiled)
        {
            files.Observe(new MessageFileCompiled("EN/message/system/Attribute_Message.msg", 9, Attributes));
        }
        var missing = new List<string>();
        var read = new List<int>();
        var terms = new GameTerms(
            files, (tag, args) => missing.Add($"{tag} {args}"), moreTerms: () => moreTerms,
            items: Items.GetValueOrDefault,
            variables: slot =>
            {
                read.Add(slot);
                return slots.TryGetValue(slot, out var value) ? value : null;
            });
        return (new TextCleaner(GameTerms.Rules, terms.Placeholder), missing, read);
    }

    [Theory]
    [InlineData("Obtained <COLOR 3><ITEM 65535 2><COLOR -1>!", 0, "Obtained Parchwater!")]
    [InlineData("Obtained <COLOR 3><ITEM 65534 2><COLOR -1>!", 1, "Obtained Parchwater!")]
    [InlineData("you got the <ITEM 65535 0>!", 0, "you got the Parchwater!")]
    public void AnItemTagNumbered65535Or65534SaysTheItemInSlot0Or1(string text, int slot, string spoken)
    {
        var (cleaner, missing, _) = Cleaner(moreTerms: true, new() { [slot] = 0x509C });

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("Now weak to <COLOR 0><ATTRIBUTE 65534 2><COLOR -1>!", 1, 1, "Now weak to Blaze!")]
    [InlineData("Resistance to <ATTRIBUTE 65535 2> returned to normal!", 0, 0, "Resistance to Cut returned to normal!")]
    public void AnAttributeTagSaysTheAttributeAtTheSlotsPositionOfItsFile(
        string text, int slot, int value, string spoken)
    {
        var (cleaner, missing, _) = Cleaner(moreTerms: true, new() { [slot] = value });

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("Obtained <ITEM 65535 2>!", "Obtained item!", "ITEM 65535 2")]
    [InlineData("Now weak to <ATTRIBUTE 65534 2>!", "Now weak to attribute!", "ATTRIBUTE 65534 2")]
    public void AnUnreadSlotSaysTheStandInAndIsReported(string text, string spoken, string reported)
    {
        var (cleaner, missing, _) = Cleaner(moreTerms: true, []);

        Assert.Equal(spoken, cleaner.Clean(text));
        Assert.Equal([reported], missing);
    }

    [Theory]
    [InlineData("Obtained <ITEM 65535 2>!", 0x1234, "Obtained item!")]
    [InlineData("Now weak to <ATTRIBUTE 65535 2>!", 2, "Now weak to attribute!")]
    [InlineData("Now weak to <ATTRIBUTE 65535 2>!", -1, "Now weak to attribute!")]
    public void AValueNothingNamesSaysTheStandIn(string text, int value, string spoken)
    {
        var (cleaner, _, _) = Cleaner(moreTerms: true, new() { [0] = value });

        Assert.Equal(spoken, cleaner.Clean(text));
    }

    [Fact]
    public void AnAttributeBeforeItsFileIsCompiledSaysTheStandIn()
    {
        var (cleaner, _, _) = Cleaner(moreTerms: true, new() { [0] = 0 }, compiled: false);

        Assert.Equal("weak to attribute", cleaner.Clean("weak to <ATTRIBUTE 65535 2>"));
    }

    [Fact]
    public void WithMoreTermNamesOffNoSlotIsReadAndTheStandInsStay()
    {
        var (cleaner, _, read) = Cleaner(moreTerms: false, new() { [0] = 0x509C, [1] = 1 });

        Assert.Equal("Obtained item!", cleaner.Clean("Obtained <ITEM 65535 2>!"));
        Assert.Equal("weak to attribute", cleaner.Clean("weak to <ATTRIBUTE 65534 2>"));
        Assert.Empty(read);
    }

    [Fact]
    public void AnAttributesIconFormSaysNothing()
    {
        var (cleaner, missing, read) = Cleaner(moreTerms: true, new() { [0] = 1 });

        Assert.Equal("Parchwater", cleaner.Clean("<ATTRIBUTE 65535 1>Parchwater"));
        Assert.Empty(missing);
        Assert.Empty(read);
    }

    [Fact]
    public void AnItemWithAFixedNumberReadsNoSlot()
    {
        var (cleaner, _, read) = Cleaner(moreTerms: true, new() { [0] = 1 });

        Assert.Equal("the Parchwater", cleaner.Clean("the <ITEM 20636 2>"));
        Assert.Empty(read);
    }

    [Fact]
    public void TheAttributeFileIsKeptAtItsCountOnThisBuild() =>
        Assert.Contains(new MessageFileShape("message/system/Attribute_Message.msg", 22), GameTerms.Steam18330018);
}
