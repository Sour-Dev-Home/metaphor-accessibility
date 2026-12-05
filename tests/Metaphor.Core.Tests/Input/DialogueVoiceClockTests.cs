using Metaphor.Core.Input;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Input;

/// <summary>The dialogue hold probe's voice clock (#1512): a box's voice plays from the lip-sync controller's start
/// (its length word changing or its playing byte rising) for the length it names, and only a voice started for the
/// shown line counts.</summary>
[Trait("Category", "Unit")]
public sealed class DialogueVoiceClockTests
{
    private long now = 10_000;
    private VoiceSample? sample = new(false, 0f);
    private readonly DialogueVoiceClock clock;

    public DialogueVoiceClockTests()
    {
        clock = new DialogueVoiceClock(() => now, () => sample);
        clock.Playing();
    }

    [Fact]
    public void AVoiceStartedForTheLinePlaysForItsLength()
    {
        clock.Observe(new LineShown(0, "abcd"));
        now += 200;
        sample = new(true, 4.0f);

        Assert.True(clock.Playing());
        now += 3999;
        Assert.True(clock.Playing());
        now += 1;
        Assert.False(clock.Playing());
    }

    [Fact]
    public void AnUnvoicedLineHasNoVoice()
    {
        clock.Observe(new LineShown(0, "abcd"));
        now += 200;

        Assert.False(clock.Playing());
    }

    [Fact]
    public void ALastLinesVoiceCutShortDoesNotCountForTheNextLine()
    {
        sample = new(true, 10f);
        clock.Playing();
        now += 1000;
        clock.Observe(new LineShown(0, "ef01"));

        Assert.False(clock.Playing());
    }

    [Fact]
    public void TheSameClipAgainCountsByThePlayingByteRising()
    {
        sample = new(true, 4f);
        clock.Playing();
        now += 5000;
        sample = new(false, 4f);
        clock.Playing();
        clock.Observe(new LineShown(0, "abcd"));
        now += 100;
        sample = new(true, 4f);

        Assert.True(clock.Playing());
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(61f)]
    [InlineData(float.NaN)]
    public void ALengthOutOfRangeIsNoVoice(float seconds)
    {
        clock.Observe(new LineShown(0, "abcd"));
        sample = new(true, seconds);

        Assert.False(clock.Playing());
    }

    [Fact]
    public void ASampleReadsThePlayingByteAndTheLengthWord()
    {
        // 2026-12-04b's capture line: playing=1 flag51=1 value54=1092846879, the word read as a float.
        byte[] controller = [1, 1, 0, 0, .. BitConverter.GetBytes(1092846879)];

        Assert.Equal(new VoiceSample(true, BitConverter.Int32BitsToSingle(1092846879)), VoiceSample.From(controller));
        Assert.Null(VoiceSample.From(controller.AsSpan(0, 7)));
    }

    [Fact]
    public void AnUnreadControllerIsNoVoice()
    {
        clock.Observe(new LineShown(0, "abcd"));
        sample = null;

        Assert.False(clock.Playing());
    }

    [Fact]
    public void AVoicedBarkPlaysForItsClipNotTheTextTimedWord()
    {
        // lip-sync-length-word.md: cue 1121's clip is 456 ms, and the word read 6.23 s on its line.
        var barks = Clocked(new LineClip(Voiced: true, Milliseconds: 456));
        barks.Observe(new LineShown(0, "bark"));
        now += 100;
        sample = new(true, 6.23f);

        Assert.True(barks.Playing());
        now += 455;
        Assert.True(barks.Playing());
        now += 1;
        Assert.False(barks.Playing());
    }

    [Fact]
    public void ALineWithNoClipHoldsNothingWhateverTheWordSays()
    {
        var unvoiced = Clocked(new LineClip(Voiced: false, Milliseconds: null));
        unvoiced.Observe(new LineShown(0, "plain"));
        now += 100;
        sample = new(true, 4.0f);

        Assert.False(unvoiced.Playing());
    }

    [Fact]
    public void AnEventClipOrAnUnknownLineKeepsTheWord()
    {
        foreach (var clip in new LineClip?[] { new LineClip(Voiced: true, Milliseconds: null), null })
        {
            sample = new(false, 0f);
            var voiced = Clocked(clip);
            voiced.Observe(new LineShown(0, "event"));
            now += 100;
            sample = new(true, 4.0f);

            Assert.True(voiced.Playing());
            now += 3999;
            Assert.True(voiced.Playing());
            now += 1;
            Assert.False(voiced.Playing());
        }
    }

    [Fact]
    public void ALongerClipThanTheWordKeepsTheWord()
    {
        var odd = Clocked(new LineClip(Voiced: true, Milliseconds: 9_000));
        odd.Observe(new LineShown(0, "bark"));
        now += 100;
        sample = new(true, 2.0f);

        Assert.True(odd.Playing());
        now += 2000;
        Assert.False(odd.Playing());
    }

    private DialogueVoiceClock Clocked(LineClip? clip)
    {
        var voice = new DialogueVoiceClock(() => now, () => sample) { Clip = _ => clip };
        voice.Playing();
        return voice;
    }
}
