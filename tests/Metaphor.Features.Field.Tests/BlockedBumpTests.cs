using Metaphor.Core.Cues;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field.Tests;

/// <summary>The blocked-bump cue (#929): plays the generated thud after 0.4 s of held move input with no movement in
/// free roam, repeats at most once per 1.0 s, resets on movement, and stays silent outside free roam.</summary>
[Trait("Category", "Unit")]
public sealed class BlockedBumpTests
{
    private const int KeyW = 0x57;

    // The decided timings (#929, maintainer decision 2026-11-24), as literals so changing the constants fails here.
    private const int Threshold = 400;
    private const int Repeat = 1000;

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly List<string> logged = [];
    private readonly bool on = true;
    private long now = 1000;
    private readonly BlockedBump bump;

    public BlockedBumpTests()
    {
        var samples = new NavSamples(NavSamplesTests.Shipped, () => false);
        bump = new BlockedBump(field, cues, () => now, () => on, samples, logged.Add);
    }

    [Fact]
    public void PlaysGeneratedThudAfterZeroPointFourSecondsAndRepeatsAtMostOncePerSecond()
    {
        bump.Keys([KeyW]);
        now += Threshold - 10;
        bump.Keys([KeyW]);
        Assert.Empty(cues.Held(ToneChannel.Bump));

        now += 10;
        bump.Keys([KeyW]);
        var first = Assert.Single(cues.Held(ToneChannel.Bump));
        Assert.Same(NavSamplesTests.Shipped.Find("bump.wav"), first.Sample);
        Assert.False(first.Loops);

        // Still held: silent at +990 ms, repeats at +1000 ms.
        now += Repeat - 10;
        bump.Keys([KeyW]);
        Assert.Single(cues.Held(ToneChannel.Bump));

        now += 10;
        bump.Keys([KeyW]);
        Assert.Equal(2, cues.Held(ToneChannel.Bump).Count());

        // Releasing and re-pressing without moving still obeys the 1 s repeat cap.
        bump.Keys([]);
        now += 200;
        bump.Keys([KeyW]);
        now += Threshold;
        bump.Keys([KeyW]);
        Assert.Equal(2, cues.Held(ToneChannel.Bump).Count());
    }

    [Fact]
    public void EachThudAlsoPulsesTheLowMotorOnce()
    {
        var rumble = new RecordingRumble();
        var withRumble = new BlockedBump(field, cues, () => now, () => on, rumble: rumble);

        withRumble.Keys([KeyW]);
        now += Threshold - 10;
        withRumble.Keys([KeyW]);
        Assert.Empty(rumble.Pulses);

        now += 10;
        withRumble.Keys([KeyW]);
        now += 10;
        withRumble.Keys([KeyW]);

        // #915's chosen values, as literals so changing the constants fails here: the low motor at 0x6000 of 0xFFFF for 120 ms, the high motor off.
        Assert.Equal([(0x6000, 0, TimeSpan.FromMilliseconds(120))], rumble.Pulses);
    }

    private sealed class RecordingRumble : IPadRumble
    {
        public List<(int Low, int High, TimeSpan Length)> Pulses { get; } = [];

        public void Play(RumblePattern pattern) =>
            Pulses.AddRange(pattern.Steps.Select(step => ((int)step.Low, (int)step.High, step.Length)));
    }

    [Fact]
    public void MovementResetsBothTheThresholdAndTheRepeatCap()
    {
        bump.Keys([KeyW]);
        now += 300;
        // Player walks forward 50 units before reaching the 400 ms threshold.
        field.Pose = new FieldPose(0, 0, 50, 0);
        bump.Keys([KeyW]);

        now += 200;
        bump.Keys([KeyW]);
        Assert.Empty(cues.Held(ToneChannel.Bump));

        // Stopped at z=50 for 400 ms -> fires once.
        now += 200;
        bump.Keys([KeyW]);
        Assert.Single(cues.Held(ToneChannel.Bump));

        // Moves again to z=150, then stops at a new obstacle: fires right after 400 ms without waiting 1000 ms.
        now += 100;
        field.Pose = new FieldPose(0, 0, 150, 0);
        bump.Keys([KeyW]);
        now += Threshold;
        bump.Keys([KeyW]);
        Assert.Equal(2, cues.Held(ToneChannel.Bump).Count());
    }

    [Fact]
    public void LeftStickInputTriggersBumpAndPassesThroughUnchanged()
    {
        var pushed = PadSticks.Rest.WithLeft(0, 1);

        // One made read a frame, as the game polls the pad.
        for (var elapsed = 0; elapsed < Threshold; elapsed += 20)
        {
            Assert.Equal(pushed, bump.Sticks(0, 0, pushed));
            now += 20;
        }
        Assert.Empty(cues.Held(ToneChannel.Bump));
        Assert.Equal(pushed, bump.Sticks(0, 0, pushed));

        Assert.Single(cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void APadUnpluggedWithItsStickPushedStopsCountingAsMoving()
    {
        // The stick was pushed, then the pad's reads stopped: InputFrame hands no not-made read on to Sticks.
        bump.Sticks(0, 0, PadSticks.Rest.WithLeft(0, 1));
        for (var i = 0; i < 30; i++)
        {
            now += 100;
            bump.Keys([]);
        }

        Assert.Empty(cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void AReadNotMadeEndsThePadsHeldStickAtOnce()
    {
        // Pushed for 300 ms, then a read not made: 100 ms later the stick is still fresh, so only the removal stops it.
        for (var i = 0; i < 4; i++)
        {
            bump.Sticks(0, 0, PadSticks.Rest.WithLeft(0, 1));
            now += 100;
        }
        now -= 100;
        bump.Pad(0, 0, made: false);
        now += 100;
        bump.Keys([]);

        Assert.Empty(cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void SilentInMenusCutscenesAndDialogueAndWaitsFullThresholdOnReturn()
    {
        field.Roaming = false;
        bump.Keys([KeyW]);
        now += 2000;
        bump.Keys([KeyW]);
        Assert.Empty(cues.Held(ToneChannel.Bump));

        // Free roam begins while W is still held: starts fresh and waits 400 ms.
        field.Roaming = true;
        bump.Keys([KeyW]);
        now += Threshold - 10;
        bump.Keys([KeyW]);
        Assert.Empty(cues.Held(ToneChannel.Bump));

        now += 10;
        bump.Keys([KeyW]);
        Assert.Single(cues.Held(ToneChannel.Bump));
    }

    [Fact]
    public void EachBumpIsHandedOnWithItsMapAndPosition()
    {
        var handed = new List<(int? Map, FieldPose Pose)>();
        var watched = new BlockedBump(
            field, cues, () => now, () => on, new NavSamples(NavSamplesTests.Shipped, () => false),
            bumped: (map, pose) => handed.Add((map, pose)));
        field.Pose = new(3, 4, 5, 1.5);

        watched.Keys([KeyW]);
        now += Threshold;
        watched.Keys([KeyW]);
        now += 100;
        watched.Keys([KeyW]);

        Assert.Equal([(field.Map, new FieldPose(3, 4, 5, 1.5))], handed);
    }
}
