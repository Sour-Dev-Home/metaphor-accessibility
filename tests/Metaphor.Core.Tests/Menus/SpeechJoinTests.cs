using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>#2019: a part that ends a sentence is followed by a space, not a comma, so the voice never hears two marks
/// in a row ("Yes., 1 of 2"); every other part keeps its comma.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechJoinTests
{
    [Theory]
    [InlineData("Yes.")]
    [InlineData("Really!")]
    [InlineData("Why?")]
    [InlineData("Wait…")]
    [InlineData("Wait...")]
    public void APartThatEndsASentenceGetsASpaceAndNoComma(string part) =>
        Assert.Equal($"{part} 1 of 2", SpeechJoin.Parts([part, "1 of 2"]));

    [Fact]
    public void AnyOtherPartKeepsItsComma() =>
        Assert.Equal("Tonic, 3 of 37", SpeechJoin.Parts(["Tonic", "3 of 37"]));

    [Fact]
    public void AnAbbreviationOrANameEndingInAFullStopIsASentenceEndToo() =>
        Assert.Equal("Mr. 1 of 2", SpeechJoin.Parts(["Mr.", "1 of 2"]));

    [Fact]
    public void EmptyAndNullPartsAreSkippedWithoutSeparators() =>
        Assert.Equal("A, B", SpeechJoin.Parts(["A", null, "", "B"]));

    [Fact]
    public void ThePartsOfALongLineAreEachJoinedByTheirOwnEnd() =>
        Assert.Equal(
            "Weak points. Study Requirements, 500 MAG", SpeechJoin.Parts(["Weak points.", "Study Requirements", "500 MAG"]));
}
