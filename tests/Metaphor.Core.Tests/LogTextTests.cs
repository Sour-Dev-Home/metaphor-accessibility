namespace Metaphor.Core.Tests;

/// <summary>Game text kept on one log line, and a spoken line's text capped at a word boundary (#1462). Made-up text
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class LogTextTests
{
    [Fact]
    public void EscapesControlCharactersQuotesAndBackslashes() =>
        Assert.Equal("a\\x22b\\x5cc\\x0ad\\x09e", LogText.Escaped("a\"b\\c\nd\te"));

    [Fact]
    public void LeavesOrdinaryTextAlone() => Assert.Equal("The bridge is out.", LogText.Escaped("The bridge is out."));

    [Fact]
    public void TreatsNullAsEmpty() => Assert.Equal("", LogText.Escaped(null!));

    [Fact]
    public void AShortLineIsKeptWhole() => Assert.Equal("Attack, 3 of 5", LogText.Cap("Attack, 3 of 5"));

    [Fact]
    public void LineBreaksBecomeSpaces() => Assert.Equal("Line one Line two", LogText.Cap("Line one\nLine two"));

    [Fact]
    public void ALongLineIsCutAtTheLastSpaceThatFits()
    {
        var text = string.Join(' ', Enumerable.Repeat("word", 40));

        var capped = LogText.Cap(text);

        Assert.EndsWith(LogText.CutMark, capped, StringComparison.Ordinal);
        Assert.True(capped.Length <= LogText.MaxLength + LogText.CutMark.Length);
        Assert.Matches("^(word )*word…$", capped);
    }

    [Fact]
    public void AWordAcrossTheCapIsDroppedWholeSoNoHalfNameIsLeft()
    {
        var text = new string('a', 75) + " Leonhart and more";

        var capped = LogText.Cap(text);

        Assert.DoesNotContain("Leon", capped, StringComparison.Ordinal);
        Assert.Equal(new string('a', 75) + LogText.CutMark, capped);
    }

    [Fact]
    public void ASingleWordLongerThanTheCapIsDroppedWhole() =>
        Assert.Equal(LogText.CutMark, LogText.Cap(new string('x', LogText.MaxLength + 5)));
}
