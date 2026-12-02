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
    public void OnlyAFullReadingFamilyReadsTheWholeLine(string message, bool whole)
    {
        Assert.Equal(whole, VoiceClips.ReadsTheWholeLine(message));
    }
}
