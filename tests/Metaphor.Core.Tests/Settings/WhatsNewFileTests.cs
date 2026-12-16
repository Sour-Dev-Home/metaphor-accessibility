using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The what's-new file (#2078): its lines, its words, the id it is heard under and version order.</summary>
[Trait("Category", "Unit")]
public sealed class WhatsNewFileTests
{
    [Fact]
    public void ItReadsTheVersionTheApprovalAndTheTextAndSkipsComments()
    {
        var file = WhatsNewFile.Parse("# note\nversion: 0.2.0\napproved: yes\ntext: One. Two {help}.\n");

        Assert.Equal(new WhatsNewFile("0.2.0", true, "One. Two {help}."), file);
        Assert.Equal(3, file!.Words);
    }

    [Theory]
    [InlineData("version: 0.2.0\n")]
    [InlineData("text: Hi.\n")]
    [InlineData("")]
    public void AFileWithoutAVersionOrTextIsNone(string content) => Assert.Null(WhatsNewFile.Parse(content));

    [Fact]
    public void AnythingButYesIsNotApproved() =>
        Assert.False(WhatsNewFile.Parse("version: 1.0.0\napproved: no\ntext: Hi.")!.Approved);

    [Fact]
    public void TheShippedFileIsReadableAndForTheNextRelease()
    {
        var file = WhatsNewFile.Embedded();

        Assert.NotNull(file);
        Assert.True(file.Words is > 0 and <= WhatsNewFile.MaxWords);
    }

    [Fact]
    public void TheIdNamesTheVersionAndChangesWithTheWords()
    {
        var one = new WhatsNewFile("1.2.3-beta.1", false, "One.");
        var other = one with { Text = "Other." };

        Assert.NotEqual(one.Id, other.Id);
        Assert.Equal("1.2.3-beta.1", WhatsNewFile.VersionOf(one.Id));
        Assert.Null(WhatsNewFile.VersionOf("welcome"));
    }

    [Theory]
    [InlineData("0.2.0", "0.10.0", -1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.0.0-beta.1", "1.0.0", -1)]
    [InlineData("v1.0.1", "1.0.0", 1)]
    public void VersionsOrderByNumberThenReleaseOverPreRelease(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(WhatsNewFile.Compare(a, b)));
}
