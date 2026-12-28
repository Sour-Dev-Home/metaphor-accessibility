using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>How loud the enemy pulse is where it reaches the device (#2487): the marimba left the mixer 15 dB under the
/// sonar and could not be heard on 2026-12-28, though every volume constant looked right. The levels here are those of
/// the louder marimba the maintainer approved by ear that day, at a sound cue volume of 60.</summary>
[Trait("Category", "Unit")]
public sealed class EnemyPulseLevelTests
{
    private const int Master = 60;
    private const int Slots = 75;
    private static readonly NavSamples Samples = new(NavSamplesTests.Shipped, () => true, () => SampledSounds.Set);

    public static TheoryData<SightZoneSound> Sounds => [.. Enum.GetValues<SightZoneSound>()];

    // What the field holds for these enemies, through the feature itself.
    private static (ToneChannel, HeldTone)[] Field(
        SightZoneSound sound, bool hrtf, IReadOnlyList<FieldUnit> enemies, NavSamples? samples = null)
    {
        var cues = new ChannelCues();
        new SightZoneWarning(
            new NavField { Units = enemies }, cues, () => 0, () => true, samples: samples ?? Samples, sound: () => sound,
            hrtf: () => hrtf).Check();
        return [.. cues.Calls.Select(call => (call.Channel, call.Tone!.Value))];
    }

    private static FieldUnit Enemy(float distance, bool sees = false, float x = 0) =>
        new(FieldKind.Enemy, x, 0, distance, AiState: sees ? SightZoneWarning.NoticedState : 8, Hp: 130);

    private static short[] Rendered(SightZoneSound sound, bool hrtf, FieldUnit enemy, NavSamples? samples = null) =>
        SoundLevels.Render(Slots, Master, Field(sound, hrtf, [enemy], samples));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheMarimbaHasTheApprovedLevelsFarNearAndSeen(bool hrtf)
    {
        double Level(FieldUnit enemy) => SoundLevels.Loudest(Rendered(SightZoneSound.Marimba, hrtf, enemy)).Decibels;

        // The approved file's loudest 50 ms, both ears averaged.
        Assert.Equal(-41.4, Level(Enemy(3000)), 1.0);
        Assert.Equal(-30.4, Level(Enemy(0)), 1.0);
        Assert.Equal(-24.4, Level(Enemy(1500, sees: true)), 1.0);
    }

    [Theory]
    [MemberData(nameof(Sounds))]
    public void EveryChoiceIsAsAudibleAsTheMarimba(SightZoneSound sound)
    {
        foreach (var hrtf in new[] { false, true })
        {
            var marimba = SoundLevels.Weighted(Rendered(SightZoneSound.Marimba, hrtf, Enemy(0)));
            Assert.InRange(SoundLevels.Weighted(Rendered(sound, hrtf, Enemy(0))) - marimba, -0.5, 6);
        }
    }

    [Fact]
    public void TheToneWithTheSoundFilesOffIsAsAudibleToo() =>
        Assert.InRange(
            SoundLevels.Weighted(Rendered(SightZoneSound.Marimba, true, Enemy(0), NavSamples.None)) -
                SoundLevels.Weighted(Rendered(SightZoneSound.Marimba, true, Enemy(0))),
            -0.5, 6);

    // The approved file keeps the struck note's own attack: a fade over the first 100 ms, as before, took it off.
    [Fact]
    public void TheMarimbaKeepsItsAttack()
    {
        var pulse = EnemyPulse.Shaped(Samples.SightZone(SightZoneSound.Marimba)).Samples.ToArray();
        var peak = pulse.Take(CueWave.SampleRate / 20).Max(Math.Abs);

        Assert.True(Array.FindIndex(pulse, value => Math.Abs(value) >= 0.8 * peak) < CueWave.SampleRate * 5 / 1000);
        Assert.Equal(0, pulse[0]);
        Assert.Equal(0, pulse[^1], 3);
    }

    [Theory]
    [MemberData(nameof(Sounds))]
    public void ThreeThatSeeYouWithTwoWallsStayUnderTheLimiter(SightZoneSound sound)
    {
        foreach (var hrtf in new[] { false, true })
        {
            var frames = SoundLevels.Render(200, Master,
            [
                .. Field(sound, hrtf, [Enemy(500, true, -300), Enemy(600, true), Enemy(700, true, 300)]),
                (ToneChannel.Wall, new HeldTone(100, 0, 100, WallNoise.Loop(WallDirection.Ahead), Loops: true)),
                (ToneChannel.WallLeft, new HeldTone(100, -1, 100, WallNoise.Loop(WallDirection.Left), Loops: true)),
            ]);

            // Below the knee nothing is squeezed, let alone clipped; speech is mixed in by Windows after this.
            Assert.True(frames.Max(sample => Math.Abs((int)sample)) < CueMixer.LimiterKnee, $"{sound}, hrtf {hrtf}");
        }
    }
}
