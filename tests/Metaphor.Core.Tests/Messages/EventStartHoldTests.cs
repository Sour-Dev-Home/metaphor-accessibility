using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The event-hold probe (#1424): an in-engine scene's .msg compiling arms it, and the first timeline step after
/// that is held for a fixed time, once per scene, then released on the timeout, the scene's end or the Skip? menu.
/// </summary>
[Trait("Category", "Unit")]
public sealed class EventStartHoldTests
{
    private const string Scene = "EN/message/event/e01_004_001.msg";
    private const long Timeline = 0x1000;
    private long now = 1000;
    private readonly List<string> lines = [];

    private EventStartHold NewHold() => new(holdMilliseconds: 5000, () => now, lines.Add);

    [Theory]
    [InlineData("EN/message/event/e01_004_001.msg", "e01_004_001")]
    [InlineData(@"EN\message\event\e01_007_001.msg", "e01_007_001")]
    [InlineData("EN/MESSAGE/EVENT/E01_007_001.MSG", "E01_007_001")]
    [InlineData("EN/message/field/f001.msg", null)]
    [InlineData("EN/message/event/e01_004_001.bmd", null)]
    [InlineData("", null)]
    public void OnlyAnEventMessageNamesAScene(string path, string? scene) =>
        Assert.Equal(scene, EventStartHold.SceneOf(path));

    [Theory]
    [InlineData(null, 5)]
    [InlineData("", 5)]
    [InlineData("8\r\n", 8)]
    [InlineData("0", 5)]
    [InlineData("61", 5)]
    [InlineData("x", 5)]
    public void TheFileGivesTheSecondsOrFive(string? text, int seconds) =>
        Assert.Equal(seconds, EventStartHold.Seconds(text));

    [Fact]
    public void WithNoEventMessageCompiledNoStepIsHeld()
    {
        var hold = NewHold();
        hold.Compiled("EN/message/field/f001.msg");

        Assert.False(hold.Step(Timeline, frame: 0));
        Assert.DoesNotContain(lines, l => l.Contains("hold-start", StringComparison.Ordinal));
    }

    [Fact]
    public void TheFirstStepAfterTheCompileIsHeldUntilTheTimeout()
    {
        var hold = NewHold();
        hold.Compiled(Scene);

        Assert.True(hold.Step(Timeline, frame: 0));
        now += 4999;
        Assert.True(hold.Step(Timeline, frame: 0));
        now += 1;
        Assert.False(hold.Step(Timeline, frame: 0));
        Assert.Contains("event arm scene=e01_004_001", lines);
        Assert.Contains("event hold-start scene=e01_004_001 timeline=0x1000 frame=0", lines);
        Assert.Contains("event hold-release scene=e01_004_001 reason=timeout after=5000ms", lines);
    }

    [Fact]
    public void AScenesStepsAreHeldOnlyOnce()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);
        now += 5000;
        hold.Step(Timeline, frame: 0);

        Assert.False(hold.Step(Timeline, frame: 1));
        now += 60_000;
        Assert.False(hold.Step(Timeline, frame: 2));
        Assert.False(hold.Step(0x2000, frame: 0));
    }

    [Fact]
    public void AnotherTimelineDuringTheHoldIsNotHeld()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);

        Assert.False(hold.Step(0x2000, frame: 0));
        Assert.True(hold.Step(Timeline, frame: 0));
    }

    [Fact]
    public void TheSkipMenuReleasesTheHold()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);
        now += 1200;

        hold.SkipMenu();

        Assert.False(hold.Step(Timeline, frame: 0));
        Assert.Contains("event hold-release scene=e01_004_001 reason=skip after=1200ms", lines);
    }

    [Fact]
    public void TheSkipMenuWithNoHoldDoesNothing()
    {
        var hold = NewHold();
        hold.Compiled(Scene);

        hold.SkipMenu();

        Assert.True(hold.Step(Timeline, frame: 0));
        Assert.DoesNotContain(lines, l => l.Contains("hold-release", StringComparison.Ordinal));
    }

    [Fact]
    public void TheNextScenesCompileEndsTheHeldSceneAndArmsAgain()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);
        now += 300;

        hold.Compiled("EN/message/event/e01_007_001.msg");

        Assert.Contains("event hold-release scene=e01_004_001 reason=scene-end after=300ms", lines);
        Assert.True(hold.Step(0x2000, frame: 0));
        Assert.Contains("event hold-start scene=e01_007_001 timeline=0x2000 frame=0", lines);
    }

    [Fact]
    public void ATimelinePastItsStartIsNotHeldAndLeavesTheArmForOneAtItsStart()
    {
        var hold = NewHold();
        hold.Compiled(Scene);

        // A timeline already running when the scene's .msg compiled: another's, or the scene's own compiled late.
        Assert.False(hold.Step(Timeline, frame: 41));
        Assert.True(hold.Step(0x2000, frame: 0));
        Assert.DoesNotContain(lines, l => l.Contains("timeline=0x1000 frame=41", StringComparison.Ordinal) &&
            l.Contains("hold-start", StringComparison.Ordinal));
    }

    [Fact]
    public void AFailedHoldEndsTheHold()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);

        hold.Failed();

        Assert.False(hold.Step(Timeline, frame: 0));
        Assert.Contains("event hold-release scene=e01_004_001 reason=write-failed after=0ms", lines);
    }

    [Fact]
    public void AnArmWithNoStepSoonLapses()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        now += EventStartHold.ArmMilliseconds + 1;

        Assert.False(hold.Step(Timeline, frame: 0));
        Assert.Contains("event arm dropped scene=e01_004_001 reason=no-step", lines);
        now += 10;
        Assert.False(hold.Step(Timeline, frame: 0));
    }

    [Fact]
    public void AReloadedSceneOnTheSameTimelineIsHeldAgain()
    {
        var hold = NewHold();
        hold.Compiled(Scene);
        hold.Step(Timeline, frame: 0);
        now += 5000;
        hold.Step(Timeline, frame: 0);
        hold.Step(Timeline, frame: 40);

        hold.Compiled(Scene);

        Assert.True(hold.Step(Timeline, frame: 0));
    }

    [Fact]
    public void EachTimelinesFirstStepIsLoggedOnce()
    {
        var hold = NewHold();

        hold.Step(Timeline, frame: 3);
        hold.Step(Timeline, frame: 4);
        hold.Step(0x2000, frame: 0);

        Assert.Equal(["event step timeline=0x1000 frame=3", "event step timeline=0x2000 frame=0"], lines);
    }
}
