using Metaphor.Core.Cues;

namespace Metaphor.Core.Tests;

/// <summary>Which files a navigation sound looks for, in order (#2067).</summary>
[Trait("Category", "Unit")]
public sealed class NavSoundFilesTests
{
    [Theory]
    [InlineData(1, false, "sonar-people.wav")]
    [InlineData(2, false, "sonar-people-b.wav,sonar-people.wav")]
    [InlineData(3, false, "sonar-people-c.wav,sonar-people.wav")]
    [InlineData(3, true, "sampled-sonar-people.wav,sonar-people-c.wav,sonar-people.wav")]
    [InlineData(1, true, "sonar-people.wav")]
    [InlineData(2, true, "sonar-people-b.wav,sonar-people.wav")]
    public void TheFilesComeSampledThenTheSetsThenSetOne(int set, bool sampled, string expected) =>
        Assert.Equal(expected.Split(','), NavSoundFiles.Candidates("sonar-people.wav", set, sampled));

    [Fact]
    public void ASoundWithOneFileForEverySetListsItOnce() =>
        Assert.Equal(["landmark.wav"], NavSoundFiles.Candidates(_ => "landmark.wav", 3, sampled: false));

    [Fact]
    public void PickTakesTheFirstFileThatIsThereAndNullForNone()
    {
        var candidates = NavSoundFiles.Candidates("sonar-exits.wav", 3, sampled: true);

        Assert.Equal("sonar-exits-c.wav", NavSoundFiles.Pick(candidates, f => f != "sampled-sonar-exits.wav"));
        Assert.Equal("sonar-exits.wav", NavSoundFiles.Pick(candidates, f => f == "sonar-exits.wav"));
        Assert.Null(NavSoundFiles.Pick(candidates, _ => false));
    }

    [Fact]
    public void EveryNameIsAShortPhrase()
    {
        Assert.Equal("gliding drop", NavSoundFiles.SoundName("sonar-pickups-c.wav"));
        Assert.Equal("marimba note", NavSoundFiles.SoundName("sampled-sonar-people.wav"));
        Assert.Null(NavSoundFiles.SoundName("unknown.wav"));
    }
}
