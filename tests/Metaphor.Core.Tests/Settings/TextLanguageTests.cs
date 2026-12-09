using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The game's text-language value (#1178): 1 to 12 in the order of its folder table, 2 English
/// (docs/findings/text-language-global-static.md, game build 548ddc95…, Steam build 18330018); anything else, or a failed
/// read, is unknown, which counts as English.</summary>
[Trait("Category", "Unit")]
public sealed class TextLanguageTests
{
    [Theory]
    [InlineData(1, TextLanguage.Japanese)]
    [InlineData(2, TextLanguage.English)]
    [InlineData(3, TextLanguage.French)]
    [InlineData(4, TextLanguage.Italian)]
    [InlineData(5, TextLanguage.German)]
    [InlineData(6, TextLanguage.Spanish)]
    [InlineData(7, TextLanguage.BrazilianPortuguese)]
    [InlineData(8, TextLanguage.Russian)]
    [InlineData(9, TextLanguage.Korean)]
    [InlineData(10, TextLanguage.SimplifiedChinese)]
    [InlineData(11, TextLanguage.TraditionalChinese)]
    [InlineData(12, TextLanguage.LatinAmericanSpanish)]
    [InlineData(0, TextLanguage.Unknown)]
    [InlineData(13, TextLanguage.Unknown)]
    [InlineData(-1, TextLanguage.Unknown)]
    [InlineData(null, TextLanguage.Unknown)]
    public void TheGameValueNamesTheLanguage(int? value, TextLanguage expected) =>
        Assert.Equal(expected, GameTextLanguage.FromGameValue(value));

    [Fact]
    public void AnUnknownLanguageFallsBackToEnglish()
    {
        Assert.Equal(TextLanguage.English, TextLanguage.Unknown.OrEnglish());
        Assert.Equal(TextLanguage.French, TextLanguage.French.OrEnglish());
    }

    [Theory]
    [InlineData(VoiceLanguage.English, TextLanguage.English, true)]
    [InlineData(VoiceLanguage.English, TextLanguage.Unknown, true)]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.Japanese, true)]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.English, false)]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.Unknown, false)]
    [InlineData(VoiceLanguage.English, TextLanguage.Japanese, false)]
    [InlineData(VoiceLanguage.English, TextLanguage.French, false)]
    [InlineData(VoiceLanguage.Unknown, TextLanguage.English, false)]
    [InlineData(VoiceLanguage.Unknown, TextLanguage.Japanese, false)]
    public void TheVoiceSpeaksTheTextOnlyInItsOwnLanguage(VoiceLanguage voice, TextLanguage text, bool expected) =>
        Assert.Equal(expected, voice.Speaks(text));
}
