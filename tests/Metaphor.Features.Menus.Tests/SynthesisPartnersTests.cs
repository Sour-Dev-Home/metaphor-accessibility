using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A Synthesis's partner needs (#1104) said by archetype line name, each line's name from its
/// <c>ATCategoryName_&lt;line&gt;</c> label. Made-up line names and needs only.</summary>
[Trait("Category", "Unit")]
public sealed class SynthesisPartnersTests
{
    private const int LinesFirst = 9441;
    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.ArchetypeNames, LinesFirst, 4)]);
    private readonly TextCleaner cleaner = new(TextCleanerRules.None);

    public SynthesisPartnersTests()
    {
        // Lines 1, 2, 4 and 6, out of label order, to show the label's number, not the position, picks the name.
        var file = string.Join("\n\n", new[] { (1, "Seeker"), (4, "Knight"), (2, "Mage"), (6, "Warrior") }.Select(
            line => $"//--------\n@ATCategoryName_{line.Item1:00}\n{{\n{line.Item2}\n<WAIT>\n}}"));
        var messages = new MessageEvents();
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 21, file));
    }

    private static SynthesisNeed Need(params int[][] partners) => new(partners);

    [Fact]
    public void OnePartnerIsSaidByItsLines()
    {
        Assert.Equal("Needs a partner from Seeker, Mage or Warrior",
            SynthesisPartners.Says([Need([1, 2, 6])], serials, cleaner));
        Assert.Equal("Needs a partner from Knight", SynthesisPartners.Says([Need([4])], serials, cleaner));
    }

    [Fact]
    public void TwoPartnersAndAnotherWayAreEachSaid()
    {
        Assert.Equal("Needs a partner from Seeker or Mage, and one from Knight. Or a partner from Warrior",
            SynthesisPartners.Says([Need([1, 2], [4]), Need([6])], serials, cleaner));
    }

    [Fact]
    public void ALineWithNoNameIsLeftOutAndAPartnerWithNoneSaysNothing()
    {
        Assert.Equal("Needs a partner from Knight", SynthesisPartners.Says([Need([4, 9])], serials, cleaner));
        Assert.Null(SynthesisPartners.Says([Need([1], [9])], serials, cleaner));
        Assert.Null(SynthesisPartners.Says([], serials, cleaner));
    }
}
