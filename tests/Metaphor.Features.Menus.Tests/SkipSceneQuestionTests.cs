using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The cutscene's "Skip?" menu's question and buttons (#809). Its layout's animation 4768 is the close (by ear,
/// 2026-11-23 evening) and so is its component's show request (by ear, 2026-11-24), so the question is said on a Start
/// press while a movie plays (the maintainer's decision of 2026-11-24); <c>FeatureModulesTests</c> checks the wiring.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SkipSceneQuestionTests
{
    private readonly RecordingAnnouncer announcer = new();
    private int? glyphDevice;

    private SkipSceneQuestion Question() => new(announcer, new LastInputDevice(() => glyphDevice));

    [Fact]
    public void TheOpenSaysTheQuestionWithPadButtons()
    {
        glyphDevice = 0;

        Question().Opened();

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Skip scene? A to skip, B to keep watching.", said.Text);
        Assert.True(said.Interrupt);
    }

    [Fact]
    public void AStartPressWhileAMoviePlaysSaysTheQuestion()
    {
        glyphDevice = 0;

        Question().StartPressed(moviePlaying: true);

        Assert.Equal("Skip scene? A to skip, B to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void AStartPressOutsideAMovieSaysNothing()
    {
        glyphDevice = 0;

        Question().StartPressed(moviePlaying: false);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheKeyboardsGlyphsNameItsKeys()
    {
        glyphDevice = 2;

        Question().Opened();

        Assert.Equal("Skip scene? Space to skip, Escape to keep watching.", Assert.Single(announcer.Said).Text);
    }
}
