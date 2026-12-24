namespace Metaphor.Features.Dialogue.Tests;

/// <summary>When the details key is a described scene's (#2495): from its start to the player being elsewhere, and
/// never in free roam, a battle or a menu, whatever was missed.</summary>
[Trait("Category", "Unit")]
public sealed class DescribedSceneSpanTests
{
    private DescribedScene? scene;
    private bool elsewhere;
    private bool menu;
    private long now;
    private int reads;
    private readonly DescribedSceneSpan span;

    public DescribedSceneSpanTests() => span = new(
        () => scene,
        () =>
        {
            reads++;
            return elsewhere;
        },
        () => menu, () => now);

    private bool After(long milliseconds, bool lineUp = false)
    {
        var playing = false;
        for (var end = now + milliseconds; now < end;)
        {
            now += 50;
            playing = span.Playing(lineUp);
        }
        return playing;
    }

    [Fact]
    public void WithNoDescribedSceneTheGameIsNotEvenRead()
    {
        Assert.False(After(1_000));
        Assert.Equal(0, reads);
    }

    // #709: free roam read true for a moment between the lines of one scene.
    [Fact]
    public void AMomentOfFreeRoamGivesTheKeyBackButDoesNotEndTheScene()
    {
        scene = new(1, 0);
        Assert.True(After(500));
        elsewhere = true;
        Assert.False(After(500));
        elsewhere = false;
        Assert.True(After(150));
        elsewhere = true;
        Assert.False(After(1_200));
        elsewhere = false;
        Assert.False(After(5_000));

        scene = new(2, 0);
        Assert.True(After(50));
    }

    [Fact]
    public void AMenuHasTheKeyWhileItIsOpen()
    {
        scene = new(1, 0);
        menu = true;
        Assert.False(After(DescribedSceneSpan.QuietLimitMilliseconds * 2));
        menu = false;
        Assert.True(After(150));
    }

    [Fact]
    public void TheQuietLimitStartsAgainAtEachLineAndDoesNotCountALineLeftUp()
    {
        scene = new(1, 0);
        Assert.True(After(DescribedSceneSpan.QuietLimitMilliseconds - 1_000));
        scene = new(1, 1);
        Assert.True(After(DescribedSceneSpan.QuietLimitMilliseconds - 1_000));
        Assert.True(After(DescribedSceneSpan.QuietLimitMilliseconds * 2, lineUp: true));
        Assert.True(After(DescribedSceneSpan.QuietLimitMilliseconds - 1_000));
        Assert.False(After(2_000));
        scene = new(1, 2);
        Assert.True(After(150));
    }

    // A paused game reads no input, so the time away isn't the scene's.
    [Fact]
    public void TimeWithNoInputReadsDoesNotUseUpTheLimit()
    {
        scene = new(1, 0);
        Assert.True(After(200));
        now += DescribedSceneSpan.QuietLimitMilliseconds * 3;
        Assert.True(After(200));
    }

    [Fact]
    public void ItReadsTheGameAtMostOnceAPoll()
    {
        scene = new(1, 0);
        for (var read = 0; read < 100; read++)
        {
            now++;
            span.Playing(lineUp: false);
        }
        Assert.Equal(1, reads);
    }
}
