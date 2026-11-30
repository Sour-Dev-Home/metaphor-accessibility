using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The capture build's name entry keyboard reads (#1106): what the game got after the mod's write, how many
/// reads a frame holds and from where, and the reads after an injected Enter beside those of a real one. Made-up
/// values; the letters stand for a typed name and never appear.</summary>
[Trait("Category", "Unit")]
public sealed class KeyboardReadCaptureTests
{
    private const int Frame = 16_667;

    private static KeyboardReadSample Plain(string caller = "0x100") => new([], false, 0, [], caller);

    private static KeyboardReadSample Injected() => new([0x41], true, 0x400, [0x41, 0x0D], "0x100");

    private static KeyboardReadSample RealEnter() => new([0x0D], false, 0x400, [0x0D], "0x100");

    [Fact]
    public void TheListAfterTheWriteShowsEnterAndHidesEveryOtherKey()
    {
        Assert.Equal("-", KeyboardReadCapture.After([]));
        Assert.Equal("xx,0d,xx", KeyboardReadCapture.After([0x41, 0x0D, 0x42]));
    }

    [Fact]
    public void AnInjectedEnterIsLoggedWithTheMaskAndTheListTheGameGot()
    {
        var capture = new KeyboardReadCapture();

        var lines = capture.Read(0, Injected());

        Assert.Contains("kbd-read inject n=1 dt=0us mask=0x00000400 after=xx,0d caller=0x100", lines);
    }

    [Fact]
    public void TheFiveReadsAfterAnInjectedEnterAreLoggedAndNoMore()
    {
        var capture = new KeyboardReadCapture();
        capture.Read(0, Injected());

        var lines = Enumerable.Range(1, 6).Select(i => capture.Read(i * Frame, Plain())).ToList();

        for (var i = 0; i < 5; i++)
        {
            Assert.Contains($"kbd-read after-inject{i + 1} n=1 dt={Frame}us mask=0x00000000 after=- caller=0x100", lines[i]);
        }
        Assert.DoesNotContain(lines[5], line => line.StartsWith("kbd-read", StringComparison.Ordinal));
    }

    [Fact]
    public void ARealEnterIsLoggedOnEveryReadItIsHeldAndOnTheReadAfterItsRelease()
    {
        var capture = new KeyboardReadCapture();

        var held = capture.Read(0, RealEnter());
        var stillHeld = capture.Read(Frame, RealEnter());
        var released = capture.Read(2 * Frame, Plain());
        var later = capture.Read(3 * Frame, Plain());

        Assert.Contains("kbd-read real n=1 dt=0us mask=0x00000400 after=0d caller=0x100", held);
        Assert.Contains($"kbd-read real n=1 dt={Frame}us mask=0x00000400 after=0d caller=0x100", stillHeld);
        Assert.Contains($"kbd-read real-release n=1 dt={Frame}us mask=0x00000000 after=- caller=0x100", released);
        Assert.DoesNotContain(later, line => line.StartsWith("kbd-read", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondReadInTheSameFrameIsCountedWithItsOwnCaller()
    {
        var capture = new KeyboardReadCapture();
        capture.Read(0, Injected());

        var second = capture.Read(500, Plain("0x200"));
        var nextFrame = capture.Read(Frame, Plain());

        Assert.Contains("kbd-read after-inject1 n=2 dt=500us mask=0x00000000 after=- caller=0x200", second);
        Assert.Contains("kbd-caller n=2 caller=0x200", second);
        Assert.Contains("kbd-frame reads=2", nextFrame);
    }

    [Fact]
    public void ReadsCloserThanTheGapStartANewFrameAfterTheMostOneFrameCounts()
    {
        var capture = new KeyboardReadCapture();

        var lines = Enumerable.Range(0, 3 * KeyboardReadCapture.MaxReadsInFrame)
            .SelectMany(i => capture.Read(i * 1_000, Plain())).ToList();

        Assert.Equal(KeyboardReadCapture.MaxReadsInFrame, lines.Count(line => line.StartsWith("kbd-caller", StringComparison.Ordinal)));
        Assert.Contains($"kbd-frame reads={KeyboardReadCapture.MaxReadsInFrame}", lines);
    }

    [Fact]
    public void AResetForgetsAnInjectedEnterAndThePreviousRead()
    {
        var capture = new KeyboardReadCapture();
        capture.Read(0, Injected());

        capture.Reset();
        var lines = capture.Read(100 * Frame, Plain());

        Assert.Equal(["kbd-caller n=1 caller=0x100"], lines);
    }

    [Fact]
    public void AFrameCountAndACallerAreLoggedOnlyWhenTheyChange()
    {
        var capture = new KeyboardReadCapture();

        var first = capture.Read(0, Plain());
        var second = capture.Read(Frame, Plain());
        var third = capture.Read(2 * Frame, Plain());

        Assert.Contains("kbd-caller n=1 caller=0x100", first);
        Assert.Equal(["kbd-frame reads=1"], second);
        Assert.Empty(third);
    }
}
