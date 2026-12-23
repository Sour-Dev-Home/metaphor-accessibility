using System.Text;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>#2464: an entry of the game's display-mode list, as the game formats it ("%dx%d" then NUL), read back as a
/// width and height. Made-up modes only.</summary>
[Trait("Category", "Unit")]
public sealed class DisplayModeTests
{
    private static byte[] Entry(string text)
    {
        var entry = new byte[DisplayMode.EntryLength];
        Encoding.ASCII.GetBytes(text).CopyTo(entry, 0);
        return entry;
    }

    [Theory]
    [InlineData("1234x567", 1234, 567)]
    [InlineData("8x9", 8, 9)]
    [InlineData("10240x4320", 10240, 4320)]
    public void AnEntryGivesItsWidthAndHeight(string text, int width, int height)
    {
        Assert.Equal(new DisplayMode(width, height), DisplayMode.Of(Entry(text)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("x567")]
    [InlineData("1234x")]
    [InlineData("0x567")]
    [InlineData("1234x0")]
    [InlineData("12a4x567")]
    [InlineData("1234 x 567")]
    [InlineData("1234x567x8")]
    [InlineData("-1234x567")]
    [InlineData("123456x567")]
    public void AnythingElseIsNoMode(string text)
    {
        Assert.Null(DisplayMode.Of(Entry(text)));
    }

    // An entry filling all 64 bytes has no NUL: the formatter would have cut it, so it isn't a mode.
    [Fact]
    public void AnEntryWithNoEndIsNoMode()
    {
        var entry = Enumerable.Repeat((byte)'1', DisplayMode.EntryLength).ToArray();
        entry[4] = (byte)'x';

        Assert.Null(DisplayMode.Of(entry));
    }

    [Fact]
    public void TheEntriesAreTheGamesSize()
    {
        Assert.Equal(0x40, DisplayMode.EntryLength);
        Assert.Equal(128, DisplayMode.MostEntries);
    }
}
