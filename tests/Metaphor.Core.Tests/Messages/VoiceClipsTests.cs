using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The voice clips a message's <c>VOICE</c> tags name (#1015) and whether one reads the whole line (#551).
/// Clip names are made up in the families' shapes.</summary>
[Trait("Category", "Unit")]
public sealed class VoiceClipsTests
{
    [Fact]
    public void ClipsAreTheTagsClipNamesInOrder()
    {
        Assert.Equal(
            ["v_e99_001_001_c001", "v_co_00001_c001"],
            VoiceClips.Clips("""<VOICE "v_e99_001_001_c001">Hello.<VOICE  "v_co_00001_c001" > Bye."""));
    }

    [Fact]
    public void AMessageWithNoTagHasNoClips()
    {
        Assert.Empty(VoiceClips.Clips("Hello <NS>.<WAIT>"));
    }

    [Theory]
    [InlineData("""<VOICE "v_e99_001_001_c001">Line""", true)]
    [InlineData("""<VOICE "v_co_00001_c001">Line""", false)]
    [InlineData("Line", false)]
    [InlineData("""<VOICE "v_co_51220_c051">Line""", true)] // The narrator's cards and game-over lines (#2528).
    [InlineData("""<VOICE "v_co_51300_c051">Line""", true)]
    [InlineData("""<VOICE "v_co_68022_c068">Line""", true)]
    [InlineData("""<VOICE "v_co_51004_c051">Line""", false)] // The same speaker's bark.
    [InlineData("""<VOICE "v_co_68023_c068">Line""", false)]
    [InlineData("""<VOICE "v_co_51309_c051">It comes closer...""", true)]
    [InlineData("""<VOICE "v_co_51309_c051">It comes closer... 5 days left.""", false)]
    [InlineData("""<VOICE "v_co_51309_c051">Only 5 days left.""", false)]
    public void OnlyAFullReadingFamilyReadsTheWholeLine(string message, bool whole)
    {
        Assert.Equal(whole, VoiceClips.ReadsTheWholeLine(message));
    }

    // #2528: several counts share one clip, so the voice can't say the number. The tag's own digits don't count.
    [Theory]
    [InlineData("""<BUSTUP 0 0 0><VOICE "v_co_51309_c051">It comes closer... 5 days left.<WAIT>""", "5 days left.")]
    [InlineData("""<VOICE "v_co_51307_c051">It comes closer…５日""", "５日")]
    [InlineData("""<BUSTUP 0 0 0><VOICE "v_co_51309_c051">It comes closer...""", null)]
    [InlineData("""<VOICE "v_co_51309_c051">Only 5 days left.""", null)]
    [InlineData("""<VOICE "v_co_51309_c051">5 days left...""", null)]
    [InlineData("""<VOICE "v_co_51220_c051">It comes... 5 days left.""", null)]
    [InlineData("It comes closer... 5 days left.", null)]
    public void ADayCardsCountIsWhatFollowsItsLastEllipsis(string message, string? count)
    {
        Assert.Equal(count, VoiceClips.UnvoicedCount(message));
    }
}
