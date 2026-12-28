using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Cues;

/// <summary>Playing cues off the caller's thread (#636, #637): the settings decide whether and how loud, the caller
/// never waits, a backlog is dropped rather than played late, and held tones follow their latest request.</summary>
[Trait("Category", "Unit")]
public sealed class CuePlayerTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly List<string> logged = [];

    [Fact]
    public void ACueIsPlayedAtTheSetVolumeAndPlace()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCueVolume = 30 };
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.EnemyHit, 0.5);
        }

        Assert.Equal(Expected(Cue.EnemyHit, 30, 0.5), device.Opened.Single().Frames);
    }

    [Fact]
    public void APlainCueIsPlayedInTheCentre()
    {
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add))
        {
            player.Play(Cue.AllyHit);
        }

        Assert.Equal(
            Expected(Cue.AllyHit, ModSettings.Defaults.SoundCueVolume, 0), device.Opened.Single().Frames);
    }

    [Fact]
    public void CuesOffPlaysNothing()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCues = false };
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.AllyHit);
            player.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100));
        }

        Assert.Empty(device.Opened);
    }

    // Each cue has its own setting (#661): one turned off is silent while the other still plays.
    [Fact]
    public void ACueTurnedOffAloneIsSilentAndTheOtherPlays()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Parse(
            """{ "sounds": { "allyHit": { "on": false } } }""", SettingCatalogue.Empty, logged.Add);
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.AllyHit);
            player.Play(Cue.EnemyHit);
        }

        Assert.Equal(
            Expected(Cue.EnemyHit, ModSettings.Defaults.SoundCueVolume, 0), device.Opened.Single().Frames);
    }

    // A cue's own volume is a share of the sound cue volume: 50 of 60 plays at 30.
    [Fact]
    public void ACuesOwnVolumeScalesTheSoundCueVolume()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Parse(
            """{ "soundCueVolume": 60, "sounds": { "enemyHit": { "volume": 50 } } }""", SettingCatalogue.Empty,
            logged.Add);
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.EnemyHit);
        }

        Assert.Equal(Expected(Cue.EnemyHit, 30, 0), device.Opened.Single().Frames);
    }

    // #852: one volume per kind of sound under the master; the one-shot cues' is limits.cues.otherVolume.
    [Fact]
    public void TheOtherCuesVolumeScalesTheOneShotCuesUnderTheMaster()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Parse(
            """{ "soundCueVolume": 60, "limits": { "cues": { "otherVolume": 50 } } }""", SettingCatalogue.Empty,
            logged.Add);
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.EnemyHit);
        }

        Assert.Equal(Expected(Cue.EnemyHit, 30, 0), device.Opened.Single().Frames);
    }

    [Theory]
    [InlineData("""{ "sounds": { "enemyNoticed": { "on": false, "volume": 50 } } }""", 30)]
    [InlineData("""{ "sounds": { "enemyNoticed": { "on": true, "volume": 50 } } }""", 30)]
    [InlineData("{}", 60)]
    public void APreviewPlaysACueThatIsOffAtItsOwnVolume(string file, int volume)
    {
        // #2487: "Enemy noticed", off by default, played nothing in "Hear the sounds".
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Parse(file, SettingCatalogue.Empty, logged.Add);
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Preview(Cue.EnemyNoticed, null);
        }

        Assert.Equal(Expected(Cue.EnemyNoticed, volume, 0), device.Opened.Single().Frames);
    }

    [Fact]
    public void APreviewIsSilentWithTheMasterSwitchOff()
    {
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults with { SoundCues = false }, logged.Add))
        {
            player.Preview(Cue.EnemyNoticed, null);
        }

        Assert.Empty(device.Opened);
    }

    [Fact]
    public void ASonarVolumeOfZeroSilencesOnlyTheSonar()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Parse(
            """{ "limits": { "cues": { "sonarVolume": 0 } } }""", SettingCatalogue.Empty, logged.Add);
        using var player = new CuePlayer(device, () => settings, logged.Add);

        player.Hold(ToneChannel.Sonar, new HeldTone(440, 0, 100));
        player.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100));

        Assert.True(device.Writes.Wait(Wait));
        Assert.Single(device.Opened);
    }

    [Theory]
    [InlineData(ToneChannel.Sonar, 70)]
    [InlineData(ToneChannel.SonarSecond, 70)]
    [InlineData(ToneChannel.SonarThird, 70)]
    [InlineData(ToneChannel.Landmark, 70)]
    [InlineData(ToneChannel.SightZone, 70)]
    [InlineData(ToneChannel.SightZoneSecond, 70)]
    [InlineData(ToneChannel.SightZoneThird, 70)]
    [InlineData(ToneChannel.ScanPulse, 70)]
    [InlineData(ToneChannel.ScanPulseSecond, 70)]
    [InlineData(ToneChannel.Guidance, 40)]
    [InlineData(ToneChannel.Bump, 10)]
    [InlineData(ToneChannel.Wall, 100)]
    [InlineData(ToneChannel.Route, 100)]
    public void EachKindsVolumeComesFromItsOwnLimit(ToneChannel channel, int expected)
    {
        var settings = ModSettings.Parse(
            """{ "limits": { "cues": { "sonarVolume": 70, "guidanceVolume": 40, "otherVolume": 10 } } }""",
            SettingCatalogue.Empty, logged.Add);

        Assert.Equal(expected, CueVolumes.For(channel, settings));
        Assert.Equal(10, CueVolumes.Other.From(settings));
    }

    [Fact]
    public void EveryKindDefaultsToTheMasterVolumeSoNothingChanges() =>
        Assert.All(
            [CueVolumes.Sonar, CueVolumes.Guidance, CueVolumes.Other],
            limit => Assert.Equal(100, limit.From(ModSettings.Defaults)));

    [Fact]
    public void VolumeZeroPlaysNothing()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCueVolume = 0 };
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.AllyHit);
        }

        Assert.Empty(device.Opened);
    }

    [Fact]
    public void TheSettingIsReadAtEachCue()
    {
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCues = false };
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.AllyHit);
            settings = ModSettings.Defaults;
            player.Play(Cue.EnemyHit);
        }

        Assert.Equal(
            Expected(Cue.EnemyHit, ModSettings.Defaults.SoundCueVolume, 0), device.Opened.Single().Frames);
    }

    [Fact]
    public void TheCallerNeverWaitsAndABacklogIsDropped()
    {
        using var entered = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        var device = new FakeWaveDevice
        {
            Instant = true,
            BeforeWrite = () =>
            {
                entered.Set();
                if (!gate.Wait(Wait))
                {
                    throw new TimeoutException("the test never opened the gate");
                }
            },
        };
        var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);

        player.Play(Cue.AllyHit);
        Assert.True(entered.Wait(Wait), "the first cue never reached the device");
        // The player's thread is stuck writing the first cue: these return at once, and only the backlog is kept.
        for (var i = 0; i < 10; i++)
        {
            player.Play(Cue.EnemyHit);
        }
        gate.Set();
        player.Dispose();

        // The first Pump fills all Slots with AllyHit; of the backlog, one EnemyHit then joins on the second cue voice
        // and sums into the one stream, while the rest are dropped.
        var output = Assert.Single(device.Opened);
        var ally = Expected(Cue.AllyHit, ModSettings.Defaults.SoundCueVolume, 0);
        var enemy = Expected(Cue.EnemyHit, ModSettings.Defaults.SoundCueVolume, 0);
        var join = CueMixer.Slots * CueMixer.FramesPerSlot * 2;
        var expected = new short[join + enemy.Length];
        ally.CopyTo(expected, 0);
        for (var i = 0; i < enemy.Length; i++)
        {
            expected[join + i] = (short)Math.Clamp(expected[join + i] + enemy[i], short.MinValue, short.MaxValue);
        }
        Assert.Equal(expected, output.Frames);
    }

    [Fact]
    public void AHeldToneSoundsUntilStoppedAndFollowsItsLatestChange()
    {
        var device = new FakeWaveDevice { Instant = true };
        using var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);

        player.Hold(ToneChannel.Guidance, new HeldTone(440, -1, 100));
        Assert.True(device.Writes.Wait(Wait));
        player.Hold(ToneChannel.Guidance, new HeldTone(440, 1, 100));
        var output = device.Opened.Single();
        // Wait for a buffer that is fully right: the change reached the stream.
        Assert.True(SpinWait.SpinUntil(() => output.Buffers.ToArray().Any(FullyRight), Wait));
        player.Silence(ToneChannel.Guidance);
        player.Dispose();

        Assert.Single(device.Opened);
        Assert.True(output.Closed);
        Assert.InRange(Math.Abs((int)output.Frames[^1]), 0, 1);
    }

    [Theory]
    [InlineData(ToneChannel.Wall)]
    [InlineData(ToneChannel.WallBehind)]
    [InlineData(ToneChannel.WallLeft)]
    [InlineData(ToneChannel.WallRight)]
    public void AWallToneHeldOnceThroughSoundsAtTheLibrarysVolume(ToneChannel channel)
    {
        var device = new FakeWaveDevice { Instant = true };
        using var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);
        var sample = TestWav.Sample([.. Enumerable.Repeat(short.MaxValue, CueMixer.FramesPerSlot * 3)]);

        player.Hold(channel, new HeldTone(262, 0, 50, sample, Loops: false, Broadband: true));

        Assert.True(device.Writes.Wait(Wait));
        var output = device.Opened.Single();
        Assert.True(SpinWait.SpinUntil(() => output.Buffers.ToArray().Any(b => b.Any(s => s != 0)), Wait));
    }

    [Fact]
    public void ASampleThatDoesntLoopPlaysOnceForEachHold()
    {
        var device = new FakeWaveDevice { Instant = true };
        var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);
        // One buffer's worth, so each play is one write.
        var sample = TestWav.Sample([.. Enumerable.Repeat(short.MaxValue, CueMixer.FramesPerSlot)]);

        player.Hold(ToneChannel.Sonar, new HeldTone(440, 0, 100, sample));
        Assert.True(device.Writes.Wait(Wait));
        // Another channel's tone makes the player go over the sonar's held sound again: it doesn't start over.
        player.Hold(ToneChannel.Guidance, new HeldTone(440, 1, 100));
        Assert.True(device.Writes.Wait(Wait));
        player.Silence(ToneChannel.Guidance);
        var output = device.Opened.Single();
        // Guidance was hard-right, so once sonar finished after buffer 0, the left ear stayed silent on buffer 1.
        Assert.All(output.Buffers[1].Where((_, i) => i % 2 == 0), s => Assert.Equal(0, s));
        player.Hold(ToneChannel.Sonar, new HeldTone(440, 0, 100, sample));
        Assert.True(SpinWait.SpinUntil(() => output.Buffers.Skip(2).Any(b => b.Where((_, i) => i % 2 == 0).Any(s => s != 0)), Wait));
        player.Dispose();
    }

    [Fact]
    public void ACueGivenItsDesignedSoundPlaysThatSoundAtTheVolumesSquare()
    {
        // #1085: a designed cue's WAV stands in for its notes, scaled like CueWave.Peak but without MaxPeak, since the
        // generator gave the file its own peak.
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCueVolume = 50 };
        var sample = TestWav.Sample(TestWav.Sine(441, peak: 20000));
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.SquadBattleInReach, -0.5, headShadow: false, sample);
        }

        short[] scaled = [.. sample.Samples.ToArray().Select(s => (short)Math.Round(s * (short.MaxValue * 0.25)))];
        Assert.Equal(CueWave.Stereo(scaled, -0.5), device.Opened.Single().Frames);
    }

    [Fact]
    public void AOneShotCueWithHeadShadowKeepsItsFarEarShaded()
    {
        // #1035: a positional one-shot asked for with head shadow plays CueWave's shaded stereo, far ear audible.
        var device = new FakeWaveDevice { Instant = true };
        var settings = ModSettings.Defaults with { SoundCueVolume = 30 };
        using (var player = new CuePlayer(device, () => settings, logged.Add))
        {
            player.Play(Cue.EnemyHit, -1, headShadow: true);
        }

        var samples = CueWave.Samples(CueCatalogue.For(Cue.EnemyHit), 30);
        var frames = device.Opened.Single().Frames;
        Assert.Equal(CueWave.Stereo(samples, -1, headShadow: true), frames);
        Assert.Contains(frames.Where((_, i) => i % 2 == 1), s => s != 0);
    }

    [Fact]
    public void DisposingFadesOutAHeldToneAndClosesItsChannel()
    {
        var device = new FakeWaveDevice { Instant = true };
        var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);
        player.Hold(ToneChannel.Wall, new HeldTone(220, 0, 100));
        Assert.True(device.Writes.Wait(Wait));

        player.Dispose();

        var output = device.Opened.Single();
        Assert.True(output.Closed);
        Assert.InRange(Math.Abs((int)output.Frames[^1]), 0, 1);
        Assert.Empty(output.Violations);
    }

    [Fact]
    public void ACueWithNoSoundIsLoggedAndLaterCuesStillPlay()
    {
        var device = new FakeWaveDevice { Instant = true };
        using (var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add))
        {
            player.Play((Cue)99);
            player.Play(Cue.AllyHit);
        }

        Assert.Equal(
            Expected(Cue.AllyHit, ModSettings.Defaults.SoundCueVolume, 0), device.Opened.Single().Frames);
        Assert.Single(logged);
    }

    [Fact]
    public void PlayingAfterDisposeIsIgnored()
    {
        var device = new FakeWaveDevice { Instant = true };
        var player = new CuePlayer(device, () => ModSettings.Defaults, logged.Add);
        player.Dispose();

        player.Play(Cue.AllyHit);
        player.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100));

        Assert.Empty(device.Opened);
    }

    private static short[] Expected(Cue cue, int volume, double pan) =>
        CueWave.Stereo(CueWave.Samples(CueCatalogue.For(cue), volume), pan);

    private static bool FullyRight(short[] buffer) =>
        buffer.Where((_, i) => i % 2 == 0).All(sample => sample == 0) &&
        buffer.Where((_, i) => i % 2 == 1).Any(sample => sample != 0);
}
