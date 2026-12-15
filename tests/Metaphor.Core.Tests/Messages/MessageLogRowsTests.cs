using System.Text;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The message log's rows (#685): where they are and how their UTF-32LE text decodes, in the layout of
/// docs/findings/message-log-rows-utf32.md. The texts are made up.</summary>
[Trait("Category", "Unit")]
public sealed class MessageLogRowsTests
{
    private static byte[] Units(string text, bool zero = true) =>
        Encoding.UTF32.GetBytes(zero ? text + '\0' : text);

    [Fact]
    public void AStringIsItsUtf32UnitsUpToTheZero()
    {
        Assert.Equal("Ada: Off we go!", MessageLogRows.Decode([.. Units("Ada: Off we go!"), .. Units("left over")]));
    }

    [Fact]
    public void AStringWithoutAZeroEndsWithItsUnits()
    {
        Assert.Equal("Off we go", MessageLogRows.Decode(Units("Off we go", zero: false)));
    }

    [Fact]
    public void LineBreaksAndRunsOfSpacesAreOneSpace()
    {
        Assert.Equal("Off we go, now.", MessageLogRows.Decode(Units("\n Off we go,\r\n\tnow. \n")));
    }

    [Fact]
    public void ControlsPrivateUseGlyphsAndInvalidUnitsAreLeftOut()
    {
        byte[] invalid = [0x00, 0xD8, 0x00, 0x00, 0x00, 0x00, 0x11, 0x00];
        Assert.Equal(
            "Press to go",
            MessageLogRows.Decode([.. Units("Press \u0007", zero: false), .. invalid, .. Units("to go")]));
    }

    [Fact]
    public void LettersOutsideTheBasicPlaneAndAccentsAreKept()
    {
        Assert.Equal("Café 𝄞", MessageLogRows.Decode(Units("Café 𝄞")));
    }

    [Fact]
    public void NothingLeftIsNoText()
    {
        Assert.Null(MessageLogRows.Decode(Units(" \n")));
        Assert.Null(MessageLogRows.Decode([]));
    }

    [Fact]
    public void ATextsLengthIsItsWholeUnitsUpToTheLimit()
    {
        Assert.Equal(0x90, MessageLogRows.TextLength(0x11000, 0x11090));
        Assert.Equal(0x8c, MessageLogRows.TextLength(0x11000, 0x1108f));
        Assert.Equal(MessageLogRows.MaxTextBytes, MessageLogRows.TextLength(0x11000, 0x1100000));
        Assert.Null(MessageLogRows.TextLength(0x11000, 0x11000));
        Assert.Null(MessageLogRows.TextLength(0x11000, 0x10ff0));
        Assert.Null(MessageLogRows.TextLength(0, 0x90));
    }

    // end - begin overflows to a negative long here, and its cast to int could give a huge positive length.
    [Theory]
    [InlineData(-0x4000_0000_0000_0000L, 0x4000_0000_0000_1000L)]
    [InlineData(long.MinValue, long.MaxValue)]
    [InlineData(-0x7fff_ffff_ffff_0000L, 0x7fff_ffff_ffff_0000L)]
    [InlineData(-0x8000_0000_0000L, 0x1000L)]
    [InlineData(0x1000L, long.MaxValue)]
    [InlineData(0x1000L, long.MinValue)]
    public void PointersOutsideUserSpaceGiveNoLength(long begin, long end) =>
        Assert.Null(MessageLogRows.TextLength(begin, end));

    // The 2026-12-03 session's rows 28 and 27 were 0x120 apart, at the layout's +0x28e30 on (index 0).
    [Fact]
    public void ARowIsAtItsIndexInTheLayout()
    {
        Assert.Equal(0x5000L + 0x28e30, MessageLogRows.RowAddress(0x5000, 0));
        Assert.Equal(0x5000L + 0x28e30 + (28 * 0x120), MessageLogRows.RowAddress(0x5000, 28));
        Assert.Null(MessageLogRows.RowAddress(0x5000, 30));
        Assert.Null(MessageLogRows.RowAddress(0x5000, -1));
        Assert.Null(MessageLogRows.RowAddress(0, 1));
    }

    [Fact]
    public void ARowJoinsItsStringsAndKeepsItsSpeaker()
    {
        Assert.Equal(new MessageLogRow("Ada", "Off we go. Now."), MessageLogRows.Row("Ada", ["Off we go.", null, "Now."]));
        Assert.Equal(new MessageLogRow(null, "Off we go."), MessageLogRows.Row("", ["Off we go."]));
        Assert.Null(MessageLogRows.Row("Ada", [null, ""]));
    }

    [Fact]
    public void AChoiceWhoseOptionIsEmptyHasNoRowSoTheLineSaysItsPositionOnly()
    {
        Assert.Null(MessageLogRows.Row(null, ["North", ""], chosen: 1));
        Assert.Null(MessageLogRows.Row(null, ["North", null], chosen: 1));
    }

    [Fact]
    public void AChoiceOfDotsAndControlCodesDecodesToJustTheDots()
    {
        var units = new byte[] { 0x2E, 0, 0, 0, 0x01, 0, 0, 0, 0x2E, 0, 0, 0, 0x00, 0xE0, 0, 0, 0x2E, 0, 0, 0, 0, 0, 0, 0 };

        Assert.Equal("...", MessageLogRows.Decode(units));
    }

    [Fact]
    public void AChoicesRowIsTheOptionPicked()
    {
        Assert.Equal(new MessageLogRow(null, "South", IsChoice: true), MessageLogRows.Row(null, ["North", "South"], chosen: 1));
        Assert.Equal(new MessageLogRow(null, "North South"), MessageLogRows.Row(null, ["North", "South"], chosen: 2));
    }
}
